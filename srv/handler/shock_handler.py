import asyncio
import json
import math
import time
from fnmatch import fnmatchcase
from loguru import logger
from srv import WAVEFORM_NAMES_BY_DEVICE
from ..config_manager import default_trigger_switches
from ..depth_curve import LINEAR_DEPTH_CURVE, map_depth_to_strength, validate_depth_curve
from ..strength_response import MotionTracker, validate_response
from ..channel_modulation import DepthSpeed
from ..soundpad import SoundPadInput, PANEL_PATHS, PREFIX as PANEL_PREFIX, is_panel_visibility_parameter, default_panel_button
from ..source_mixer import DIRECT_RESPONSE
from ..waveform_playback import WaveformPlayer
from .base_handler import BaseHandler
from ..connector.coyotev3ws import DGConnection
from ..sps_depth import LMS_PROXIMITY_ADDRESS, PCS_PROXIMITY_ADDRESS, SPSDepthCalculator, SPS_PLUG, SPS_SOCKET, has_socket_depth_parameters, has_plug_depth_parameters, sps_osc_bindings, OGBZoneCalculator
from ..ogb_parameters import EYE_HEIGHT_ADDRESS, contact_strength_limit, custom_parameter_patterns, extra_ogb_bindings, has_native_ogb_parameters, is_ogb_address, parse_ogb_parameter, source_selected, split_selection, zone_address
from ..waveform import frame_amplitudes, load_waveform_frames, scale_coyote_frame
SOURCE_EXTRA = 'extra'
SOURCE_CONTACT = 'ogb_contact'
SOURCE_MAP = 'map'
SOURCE_PANEL = 'panel'
SOURCE_LMS = 'lms'
SOURCE_PCS = 'pcs'
SOURCE_SCALE = 'avatar_scale'
EXTRA_PARAMETER_TIMEOUT = 0.5

class ShockHandler(BaseHandler):
    """Drive one channel from depth, explicit contacts, parameters and map events."""
    ''

    def __init__(self, SETTINGS: dict, DG_CONN: DGConnection, channel_name: str, device_kind: str='coyote', event_callback=None) -> None:
        self.SETTINGS = SETTINGS
        self.DG_CONN = DG_CONN
        self.channel = channel_name.upper()
        if device_kind not in ('coyote', 'opossum'):
            raise ValueError(f'Unsupported device kind: {device_kind}')
        self.device_kind = device_kind
        self.event_callback = event_callback
        self.chatbox_manager = None
        self._background_tasks = set()
        self.calculators = {}
        self.calculator_inputs = {}
        self.extra_values = {}
        self.extra_ogb_calculators = {}
        self.lms_value = None
        self.pcs_value = None
        self.avatar_parameter_paths = None
        self.has_native_ogb = False
        self.query_input_expiries = {}
        self.udp_input_times = {}
        self.input_reset_time = 0.0
        self.eye_height = None
        self.map_event_until = 0.0
        self.raw_map_input = None
        self.world_input = None
        self.panel = SoundPadInput(self.channel, device_kind=device_kind)
        self.playback = WaveformPlayer()
        self._playback_time = None
        self._playback_output = False
        self._playback_token = None
        self._output_lock = asyncio.Lock()
        self._last_output_at = float('-inf')
        self._last_interaction_type = SPS_SOCKET
        self._last_attachment = False
        self._panel_host_ids = None
        self._panel_frames = None
        self._panel_waveform = None
        self._panel_frame_index = 0
        self.world_exclusive = False
        self.current_mode = 'none'
        self.active_source = ''
        self.active_zone = ''
        self.last_parameter = ''
        self.last_raw_value = 0.0
        self.is_active = False
        self.current_strength_percentage = 0.0
        self.input_depth = 0.0
        self.depth_update_time_window = 0.1
        self.depth_current_strength = 0.0
        self.motion = MotionTracker()
        self.speeds = DepthSpeed()
        self.to_clear_time = 0.0
        self.is_cleared = True
        self.last_sent_frame = ''
        self.last_sent_strengths = (0, 0, 0, 0)
        self._load_settings(SETTINGS['dglab3'][device_kind][f'channel_{channel_name.lower()}'])

    def _load_settings(self, channel_settings):
        self.shock_settings = channel_settings
        self.socket_zone = channel_settings['socket_zone']
        self.plug_zone = channel_settings['plug_zone']
        self.extra_config = channel_settings['extra_parameters']
        self.contacts_enabled = self.extra_config.get('contacts', {}).get('enabled', False)
        self.contact_limit = contact_strength_limit(self.extra_config, channel_settings['strength_limit'])
        self.extra_patterns = custom_parameter_patterns(self.extra_config)
        for (field, default) in default_trigger_switches(self.device_kind).items():
            setattr(self, field, channel_settings.get(field, default))
        self.enabled = channel_settings.get('enabled', True)
        self.map_enabled = channel_settings.get('map_enabled', self.extra_config['enabled'])
        self.panel_enabled = channel_settings.get('panel_enabled', False)
        self.panel.mapping = channel_settings.get('panel_buttons', {})
        self.panel.sync_channels = channel_settings.get('panel_sync', False)
        self.socket_depth_split = self.device_kind == 'opossum' and channel_settings.get('socket_depth_split', False)
        self.self_enabled = channel_settings.get('self_enabled', True)
        self.depth_weight = channel_settings.get('depth_weight', 100) / 100
        self.depth_config = channel_settings['depth']
        self.depth_curve = validate_depth_curve(channel_settings.get('depth_curve', LINEAR_DEPTH_CURVE))
        self.response_settings = validate_response(channel_settings.get('response', {}))
        default_waveform = WAVEFORM_NAMES_BY_DEVICE[self.device_kind][0]
        self.waveform = self.depth_config.get('waveform', default_waveform)
        fixed_frames = load_waveform_frames(self.waveform, self.device_kind, self.SETTINGS)
        if self._playback_token is None or self._playback_token[0] == self.waveform:
            self.wave_frames = fixed_frames
        self.playback.configure(channel_settings.get('waveform_playback', {}), self.waveform)
        self.wave_frame_index = 0

    def osc_bindings(self):
        bindings = [(path, (SOURCE_PANEL, 'value')) for path in PANEL_PATHS]
        if not self.enabled:
            return tuple(bindings)
        if self.socket_enabled or self.plug_enabled:
            bindings.append((EYE_HEIGHT_ADDRESS, (SOURCE_SCALE, 'value')))
        for (trigger_type, zone, needed) in ((SPS_SOCKET, self.socket_zone, self.socket_enabled), (SPS_PLUG, self.plug_zone, self.plug_enabled)):
            if not needed:
                continue
            else:
                bindings.extend(((address, (trigger_type, signal)) for (address, signal) in sps_osc_bindings(trigger_type, zone)))
        if self.extra_config['enabled'] or self.contacts_enabled:
            bindings.extend(((path, (SOURCE_EXTRA, 'value')) for path in self.extra_patterns if path not in (LMS_PROXIMITY_ADDRESS, PCS_PROXIMITY_ADDRESS)))
            bindings.extend(((path, (SOURCE_EXTRA, 'value')) for path in extra_ogb_bindings(self.extra_patterns) if not any((fnmatchcase(path, pattern) for pattern in self.extra_patterns))))
        if self.pcs_enabled:
            bindings.append((PCS_PROXIMITY_ADDRESS, (SOURCE_PCS, 'value')))
        if self.lms_enabled:
            bindings.append((LMS_PROXIMITY_ADDRESS, (SOURCE_LMS, 'value')))
        return tuple(dict.fromkeys(bindings))

    def set_chatbox_manager(self, chatbox_manager):
        self.chatbox_manager = chatbox_manager

    def get_mode_info(self):
        calculator = self.calculators.get((self.active_source, self.active_zone))
        (frequency, stroke, gain) = self.motion.state(time.monotonic(), self.response_settings)
        return {'device_kind': self.device_kind, 'channel': self.channel, 'mode': self.current_mode, 'trigger_type': self.active_source, 'socket_zone': self.socket_zone, 'plug_zone': self.plug_zone, 'active_zone': self.active_zone, 'waveform': self.waveform, 'waveform_playback': self.playback.snapshot(), 'is_active': self.is_active, 'strength_percentage': self.current_strength_percentage, 'source_strength_limit': self.contact_limit if self.active_source == SOURCE_CONTACT else None, 'panel_input_channel': self.panel.input_channel, 'panel_sync': self.panel.sync_channels, 'socket_depth_split': self.socket_depth_split, 'panel_display': {'visible': self.panel.avatar_visible, 'channel': self.panel.input_channel, 'sync': self.panel.sync_channels, 'enabled': self.enabled and self.panel_enabled, 'bindings': [dict(self.panel.mapping.get(str(number), default_panel_button(number, self.device_kind))) for number in range(1, 16)]} if self.SETTINGS.get('chatbox', {}).get('show_panel_buttons', False) else None, 'uncapped_strength_percentage': self.input_depth if self.active_source == SOURCE_CONTACT else self.current_strength_percentage, 'input_depth': self.input_depth, 'motion_frequency': frequency, 'motion_stroke': stroke, 'motion_gain': gain if self.active_source in (SPS_SOCKET, SPS_PLUG) else 1.0, 'parameter': self.last_parameter, 'raw_value': self.last_raw_value, 'input_signals': dict(calculator.values) if calculator else {}, 'sent_frame': self.last_sent_frame, 'sent_strengths': self.last_sent_strengths, 'socket_depth_available': self.socket_depth_available, 'parameter_hint': self.parameter_hint, 'parameter_availability': self.parameter_availability, 'enabled_sources': {'channel': self.enabled, 'map': self.map_enabled, 'panel': self.panel_enabled, 'socket': self.socket_enabled, 'plug': self.plug_enabled, 'extra_map': self.extra_config['enabled'], 'contacts': self.contacts_enabled, 'pcs': self.pcs_enabled, 'lms': self.lms_enabled}}

    @property
    def _native_ogb_present(self):
        return self.has_native_ogb or has_native_ogb_parameters([zone_address(kind, zone, signal) for ((kind, zone), calculator) in self.calculators.items() for signal in calculator.values] + [calculator.parameter.address(signal) for calculator in self.extra_ogb_calculators.values() for signal in calculator.values])

    @property
    def socket_depth_available(self):
        paths = set()
        native = self._native_ogb_present
        for ((trigger_type, zone), calculator) in tuple(self.calculators.items()):
            if trigger_type == SPS_SOCKET and (not native or not calculator.is_tps):
                paths.update((zone_address(SPS_SOCKET, zone, signal) for signal in tuple(calculator.values)))
        return has_socket_depth_parameters(paths, self.socket_zone)

    @property
    def parameter_availability(self):
        paths = self.avatar_parameter_paths or ()
        return {'known': self.avatar_parameter_paths is not None, 'socket': has_socket_depth_parameters(paths, self.socket_zone), 'plug': has_plug_depth_parameters(paths, self.plug_zone), 'pcs': PCS_PROXIMITY_ADDRESS in paths, 'lms': LMS_PROXIMITY_ADDRESS in paths}

    @property
    def parameter_hint(self):
        available = self.parameter_availability
        if not available['known']:
            return '等待读取模型 OSC 参数'
        if not any((available[name] for name in ('socket', 'plug', 'pcs', 'lms'))):
            return '无可用的 Socket、Plug、PCS、LMS 参数'
        missing = []
        if self.socket_enabled and (not available['socket']):
            missing.append('Socket')
        if self.plug_enabled and (not available['plug']):
            missing.append('Plug')
        if not missing:
            return ''
        fallbacks = []
        for (name, enabled) in (('pcs', self.pcs_enabled), ('lms', self.lms_enabled)):
            if available[name]:
                fallbacks.append(f'{name.upper()} 触发已启用' if enabled else f'可启用 {name.upper()} 触发')
        return '无 ' + '/'.join(missing) + ' 深度；' + ('，'.join(fallbacks) or '无 PCS/LMS 触发参数')

    def set_avatar_parameters(self, parameter_paths):
        paths = None if parameter_paths is None else frozenset(parameter_paths)
        if paths == self.avatar_parameter_paths:
            return None
        self.avatar_parameter_paths = paths
        self.panel.set_avatar_parameters(paths)
        self.has_native_ogb = has_native_ogb_parameters(paths or ())
        self.pcs_value = None
        self.lms_value = None
        if paths is not None:
            self.query_input_expiries = {path: expiry for (path, expiry) in self.query_input_expiries.items() if path in paths}
            self.udp_input_times = {path: timestamp for (path, timestamp) in self.udp_input_times.items() if path in paths}
            for (key, calculator) in tuple(self.calculators.items()):
                (trigger_type, zone) = key
                for signal in tuple(calculator.values):
                    if zone_address(trigger_type, zone, signal) not in paths:
                        calculator.forget(signal)
                if trigger_type == SPS_SOCKET:
                    calculator.has_close_gate = zone_address(trigger_type, zone, 'PenOthersClose') in paths
                if not calculator.values:
                    self.calculators.pop(key)
                    self.calculator_inputs.pop(key, None)
                elif self.calculator_inputs.get(key, ('', 0))[0] not in paths:
                    signal = next(reversed(calculator.values))
                    self.calculator_inputs[key] = (zone_address(trigger_type, zone, signal), calculator.values[signal])
            self.extra_values = {path: value for (path, value) in self.extra_values.items() if path in paths}
            for (key, calculator) in tuple(self.extra_ogb_calculators.items()):
                for signal in tuple(calculator.values):
                    if calculator.parameter.address(signal) not in paths:
                        calculator.forget(signal)
                if calculator.depth_calculator:
                    calculator.depth_calculator.has_close_gate = calculator.parameter.address('PenOthersClose') in paths
                if not calculator.values:
                    self.extra_ogb_calculators.pop(key)
        winner = self._winner()
        self._set_winner(winner)
        if winner[0] > 0:
            self._track_task(self._apply_current_winner())
            return None
        self._track_task(self._clear_output())
        return None

    def start_background_jobs(self):
        self._track_task(self.clear_check())
        self._track_task(self.depth_background_wave_feeder())

    def _track_task(self, coroutine):
        task = asyncio.create_task(coroutine)
        self._background_tasks.add(task)
        task.add_done_callback(self._task_finished)
        return task

    def _task_finished(self, task):
        self._background_tasks.discard(task)
        if not task.cancelled():
            if task.exception() is not None:
                logger.error(f'Channel {self.channel} background task failed: {task.exception()}')

    async def stop_background_jobs(self):
        tasks = tuple(self._background_tasks)
        for task in tasks:
            task.cancel()
        if tasks:
            await asyncio.gather(*tasks, return_exceptions=True)

    @staticmethod
    def _unwrap_binding(binding):
        if isinstance(binding, list) and len(binding) == 1:
            binding = binding[0]
        if not isinstance(binding, (list, tuple)) or len(binding) != 2:
            raise ValueError('Invalid OSC binding metadata')
        return binding

    def osc_handler(self, address, binding, *args):
        return self._receive_value(address, binding, args)

    def receive_query_value(self, address, binding, value, observed_at, *, metadata_only=False):
        now = time.perf_counter()
        if (not math.isfinite(observed_at) or observed_at < self.input_reset_time
                or not 0 <= now - observed_at < EXTRA_PARAMETER_TIMEOUT
                or self.udp_input_times.get(address, -1) >= observed_at):
            return
        if metadata_only:
            if address == PANEL_PREFIX + 'Page' or is_panel_visibility_parameter(address):
                self.panel.receive(address, value, self.shock_settings['strength_limit'], time.monotonic(), query=True, active=False)
            return
        self._receive_value(address, binding, (value,), observed_at)

    def _receive_value(self, address, binding, args, query_observed_at=None):
        if not self.enabled and (not address.startswith(PANEL_PREFIX)) and (not is_panel_visibility_parameter(address)):
            return
        started = time.perf_counter()
        parameter = None
        try:
            (source, signal) = self._unwrap_binding(binding)
            if source == SOURCE_SCALE or address == EYE_HEIGHT_ADDRESS:
                if address != EYE_HEIGHT_ADDRESS:
                    return
                self.eye_height = None
                height = self.param_sanitizer(args, clamp=False)
                self.eye_height = float(height) if height > 0 else None
                if query_observed_at is None:
                    self.udp_input_times[address] = time.perf_counter()
                    self.query_input_expiries.pop(address, None)
                else:
                    self.query_input_expiries[address] = time.monotonic() + EXTRA_PARAMETER_TIMEOUT - (time.perf_counter() - query_observed_at)
                return
            if source == SOURCE_PANEL or address.startswith(PANEL_PREFIX):
                if len(args) != 1:
                    return
                active = self.enabled and self.panel_enabled
                changed = self.panel.receive(address, args[0], self.shock_settings['strength_limit'], time.monotonic(), query=query_observed_at is not None, active=active)
                if query_observed_at is None:
                    self.udp_input_times[address] = time.perf_counter()
                if changed and active:
                    self.is_cleared = False
                    self._track_task(self._apply_current_winner())
                return
            parameter = parse_ogb_parameter(address)
            if source in (SPS_SOCKET, SPS_PLUG) and parameter is not None and (not fnmatchcase(parameter.signal, signal)):
                return
            value = self.param_sanitizer(args, clamp=not (parameter and parameter.physical_value))
        except ValueError as exc:
            logger.warning(f'通道 {self.channel} 忽略无效 OSC 参数 {address}: {exc}')
            if not parameter or not parameter.advanced_depth or parameter.signal not in ('DepthSelf_SenderVelocityMagnitude', 'DepthOthers_SenderVelocityMagnitude'):
                return
            value = 0.0
        raw_value = float(value)
        if not math.isfinite(raw_value):
            return
        now = time.monotonic()
        expiry = now + EXTRA_PARAMETER_TIMEOUT
        if query_observed_at is not None:
            expiry -= time.perf_counter() - query_observed_at
        if address == PCS_PROXIMITY_ADDRESS:
            if not self.pcs_enabled:
                return
            self.pcs_value = (self._distance_depth(raw_value), expiry, raw_value)
        elif address == LMS_PROXIMITY_ADDRESS:
            if not self.lms_enabled:
                return
            self.lms_value = (self._distance_depth(raw_value), expiry, raw_value)
        else:
            if source in (SOURCE_LMS, SOURCE_PCS):
                return
            if source == SOURCE_EXTRA:
                parameter = parse_ogb_parameter(address)
                if not self.extra_config['enabled'] and (not parameter or parameter.is_depth or (not self.contacts_enabled)):
                    return
                if parameter is None:
                    if is_ogb_address(address):
                        return
                    self.extra_values[address] = (self._distance_depth(raw_value), expiry, raw_value)
                else:
                    if parameter.is_depth and (parameter.canonical_kind == 'Orf' and (not self.socket_enabled) or (parameter.canonical_kind == 'Pen' and (not self.plug_enabled))):
                        return
                    key = (parameter.namespace, parameter.kind, parameter.zone)
                    calculator = self.extra_ogb_calculators.get(key)
                    if calculator is None:
                        self.extra_ogb_calculators[key] = (calculator := OGBZoneCalculator(parameter))
                    if calculator.depth_calculator and self.avatar_parameter_paths is not None:
                        calculator.depth_calculator.has_close_gate = parameter.address('PenOthersClose') in self.avatar_parameter_paths
                    calculator.update(parameter.signal, raw_value)
            else:
                if not source == SPS_SOCKET or self.socket_enabled:
                    if source == SPS_PLUG and (not self.plug_enabled):
                        return
                parameter = parse_ogb_parameter(address)
                if parameter is not None:
                    if parameter.is_depth:
                        if source != (SPS_SOCKET if parameter.canonical_kind == 'Orf' else SPS_PLUG):
                            logger.warning(f'Channel {self.channel} ignored malformed SPS address: {address}')
                            return
                signal = parameter.signal
                zone = parameter.zone_id
                key = (source, zone)
                calculator = self.calculators.get(key)
                if calculator is None:
                    self.calculators[key] = (calculator := SPSDepthCalculator(source, is_tps=parameter.namespace == 'TPS_Internal', advanced_depth=parameter.advanced_depth))
                if source == SPS_SOCKET and self.avatar_parameter_paths is not None:
                    calculator.has_close_gate = parameter.address('PenOthersClose') in self.avatar_parameter_paths
                calculator.update(signal, raw_value)
                self.calculator_inputs[source, zone] = (address, raw_value)
        if query_observed_at is None:
            self.udp_input_times[address] = time.perf_counter()
            self.query_input_expiries.pop(address, None)
        else:
            self.query_input_expiries[address] = expiry
        interaction = self._winner(now, external=False, depth_only=True)
        if interaction[1] in (SPS_SOCKET, SPS_PLUG):
            self.motion.observe((interaction[1], interaction[2]), interaction[0], now, self.response_settings)
        winner = self._winner()
        self._set_winner(winner)
        self._track_task(self._apply_current_winner())
        from srv.diagnostics import record_latency
        record_latency('osc.compute_winner', started)

    def _distance_depth(self, raw_value):
        bottom = float(self.extra_config['bottom'])
        top = float(self.extra_config['top'])
        return min(max((raw_value - bottom) / (top - bottom), 0.0), 1.0)

    def _channel_depth(self, depth, source, parameter=''):
        if not self.socket_depth_split:
            return depth
        parsed = parse_ogb_parameter(parameter)
        if source == SPS_SOCKET or (parsed and parsed.is_depth and (parsed.canonical_kind == 'Orf')):
            if self.channel == 'B':
                return min(1.0, max(0.0, depth * 2 - 1))
            return min(1.0, max(0.0, depth * 2 - 0))
        return depth

    def _winner(self, now=None, *, external=True, depth_only=None, contact_only=None):
        if not self.enabled:
            return (0.0, '', '', '', 0.0)
        now = time.monotonic() if now is None else now
        candidates = []
        native = self._native_ogb_present
        if external and self.panel_enabled:
            limit = self.shock_settings['strength_limit']
            level = self.panel.strength(limit, now) / limit if limit else 0
            if level > 0:
                candidates.append((level, SOURCE_PANEL, '', self.panel.parameter, level))
        if external and self.map_enabled and (self.raw_map_input is not None) and (self.raw_map_input[1] > now):
            candidates.append((1.0, SOURCE_MAP, '', '地图波形', 1.0))
        if external and self.map_enabled and (self.world_input is not None) and (self.world_input[1] > now):
            candidates.append((self.world_input[0], SOURCE_MAP, '', '麻将世界事件', self.world_input[0]))
        if external and self.map_enabled and (self.map_event_until > now):
            candidates.append((1.0, SOURCE_MAP, '', '地图事件', 1.0))
        for ((trigger_type, zone), calculator) in self.calculators.items():
            calculator.allow_self = self.self_enabled
            if native and calculator.is_tps:
                continue
            if trigger_type == SPS_SOCKET and (not self.socket_enabled) or (trigger_type == SPS_PLUG and (not self.plug_enabled)):
                continue
            sources = calculator.depth_sources if calculator.advanced_depth else (calculator.depth_source,)
            for (depth, signal) in sources:
                address = zone_address(trigger_type, zone, signal)
                candidates.append((depth, trigger_type, zone, address, calculator.values.get(signal, 0.0)))
        candidates.extend(((depth, SOURCE_EXTRA, '', address, raw_value) for (address, (depth, expiry, raw_value)) in self.extra_values.items() if self.extra_config['enabled'] if expiry > now))
        if self.extra_config['enabled'] or self.contacts_enabled:
            for calculator in self.extra_ogb_calculators.values():
                parameter = calculator.parameter
                if calculator.depth_calculator:
                    calculator.depth_calculator.allow_self = self.self_enabled
                if native and parameter.namespace == 'TPS_Internal':
                    continue
                for (level, signal) in calculator.sources:
                    if not self.self_enabled and 'Self' in signal:
                        continue
                    depth_source = parameter.address(signal)
                    parsed_source = parse_ogb_parameter(depth_source)
                    if parsed_source.is_depth and (parameter.canonical_kind == 'Orf' and (not self.socket_enabled) or (parameter.canonical_kind == 'Pen' and (not self.plug_enabled))):
                        continue
                    is_contact = not parsed_source.is_depth
                    if is_contact and (not self.contacts_enabled):
                        continue
                    if level > 0 and source_selected(self.extra_patterns, parameter, signal):
                        candidates.append((self._distance_depth(level), SOURCE_CONTACT if is_contact else SOURCE_EXTRA, '', depth_source, calculator.values.get(signal, 0.0)))
        if self.lms_enabled and self.lms_value is not None:
            (depth, expiry, raw_value) = self.lms_value
            if expiry > now:
                candidates.append((depth, SOURCE_LMS, '', LMS_PROXIMITY_ADDRESS, raw_value))
        if self.pcs_enabled and self.pcs_value is not None:
            (depth, expiry, raw_value) = self.pcs_value
            if expiry > now:
                candidates.append((depth, SOURCE_PCS, '', PCS_PROXIMITY_ADDRESS, raw_value))
        candidates = [(self._channel_depth(depth, source, parameter), source, zone, parameter, raw) for (depth, source, zone, parameter, raw) in candidates]
        if depth_only is not None:

            def actual_depth(item):
                parameter = parse_ogb_parameter(item[3])
                return item[1] in (SPS_SOCKET, SPS_PLUG) or bool(parameter and parameter.is_depth)
            candidates = [item for item in candidates if actual_depth(item) == depth_only]
        if contact_only is not None:
            candidates = [item for item in candidates if (item[1] == SOURCE_CONTACT) == contact_only]
        normal = [item for item in candidates if item[1] != SOURCE_CONTACT]
        winner = max(normal, key=(lambda item: item[0]) if self.depth_weight == 1 else lambda item: self._mapped_strength(item[0], item[1], item[2], item[3])) if normal else (0.0, '', '', '', 0.0)
        for candidate in candidates:
            if candidate[1] == SOURCE_CONTACT and self._mapped_strength(candidate[0], candidate[1], candidate[2], candidate[3]) > self._mapped_strength(winner[0], winner[1], winner[2], winner[3]):
                winner = candidate
        return winner

    def _mapped_strength(self, depth, source, zone=None, parameter=None):
        if depth <= 0 and (not source or source in (SPS_SOCKET, SPS_PLUG)):
            return 0.0
        parsed = parse_ogb_parameter(parameter if parameter is not None else self.last_parameter)
        attachment = source in (SPS_SOCKET, SPS_PLUG) or bool(parsed and parsed.is_depth)
        strength = map_depth_to_strength(depth, self.depth_curve) if attachment else depth
        if source in (SPS_SOCKET, SPS_PLUG):
            selected_zone = self.active_zone if zone is None else zone
            key = (source, selected_zone)
            calculator = self.calculators.get(key)
            speed = calculator.native_speed(parsed.signal, self.eye_height) if calculator and parsed else None
            if speed is None:
                if calculator and calculator.advanced_depth and parsed:
                    key = (*key, parsed.signal)
                speed = self.speeds.level(key, time.monotonic())
            strength = self.depth_weight * strength + (1 - self.depth_weight) * speed
        if source == SOURCE_CONTACT:
            base = self.shock_settings['strength_limit']
            strength *= self.contact_limit / base if base else 0.0
        return strength

    def _sample_depth_speeds(self, now):
        live = set()
        for (key, calculator) in self.calculators.items():
            calculator.allow_self = self.self_enabled
            sources = calculator.depth_sources if calculator.advanced_depth else ((calculator.depth, None),)
            for (depth, signal) in sources:
                sample_key = (*key, signal) if signal is not None else key
                live.add(sample_key)
                self.speeds.sample(sample_key, self._channel_depth(depth, key[0]), now)
        self.speeds.samples = {key: value for (key, value) in self.speeds.samples.items() if key in live}

    async def _apply_current_winner(self):
        winner = self._winner()
        self._set_winner(winner)
        await self.handler_depth(winner[0])

    async def trigger_map_event(self, seconds):
        if self.world_exclusive:
            return False
        if not self.enabled or not self.map_enabled:
            return False
        self.map_event_until = max(self.map_event_until, time.monotonic() + seconds)
        winner = self._winner()
        self._set_winner(winner)
        await self.handler_depth(winner[0])
        return True

    def _set_winner(self, winner):
        (depth, source, zone, parameter, raw_value) = winner
        if source in (SPS_SOCKET, SPS_PLUG):
            key = self.motion.key if depth <= 0 and self.motion.key in self.calculators else (source, zone)
            self.motion.observe(key, depth, time.monotonic(), self.response_settings)
        elif source not in (SOURCE_MAP, SOURCE_PANEL) and (not hasattr(self.DG_CONN, 'broadcast_sources')):
            self.motion.reset()
        if depth <= 0:
            source = zone = parameter = ''
            raw_value = 0.0
        self.active_source = source
        self.current_mode = source or 'none'
        self.active_zone = zone
        self.last_parameter = parameter or (f'{source}:{zone}' if source and zone else '')
        self.last_raw_value = raw_value

    async def reconfigure(self, channel_settings):
        """Apply channel settings without replacing the live APP connection."""
        self.eye_height = None
        self.calculators.clear()
        self.speeds.samples.clear()
        self.calculator_inputs.clear()
        self.extra_values.clear()
        self.extra_ogb_calculators.clear()
        self.lms_value = None
        self.pcs_value = None
        self.query_input_expiries.clear()
        self.udp_input_times.clear()
        self.input_reset_time = time.perf_counter()
        self.map_event_until = 0.0
        self.world_input = None
        self.raw_map_input = None
        self.panel.reset(preserve_route=True)
        self._load_settings(channel_settings)
        self._set_winner((0.0, '', '', '', 0.0))
        await self._clear_output()

    async def hot_update(self, channel_settings):
        old = self.shock_settings
        (index, waveform) = (self.wave_frame_index, self.waveform)
        old_extra = self.extra_config
        self._load_settings(channel_settings)
        if old.get('socket_depth_split', False) != self.socket_depth_split:
            self.speeds.samples.clear()
            self.motion.reset()
            await self._clear_transport()
        if not self.panel_enabled or old.get('panel_enabled', False) != self.panel_enabled or old.get('panel_buttons', {}) != channel_settings.get('panel_buttons', {}) or (old.get('panel_sync', False) != self.panel.sync_channels):
            self.panel.reset(preserve_route=True)
        if not self.map_enabled:
            self.world_input = None
            self.raw_map_input = None
        if old.get('self_enabled', True) != self.self_enabled:
            self.speeds.samples.clear()
            for calculator in (*self.calculators.values(), *self.extra_ogb_calculators.values()):
                for signal in tuple(calculator.values):
                    if 'Self' in signal:
                        calculator.forget(signal)
        if not self.enabled or old.get('enabled', True) != self.enabled:
            await self.reconfigure(channel_settings)
            return None
        if waveform == self.waveform:
            self.wave_frame_index = index
        for (kind, zone_key, needed) in ((SPS_SOCKET, 'socket_zone', self.socket_enabled), (SPS_PLUG, 'plug_zone', self.plug_enabled)):
            if old[zone_key] != channel_settings[zone_key] or not needed:
                for key in tuple(self.calculators):
                    if key[0] == kind:
                        self.calculators.pop(key, None)
                        self.calculator_inputs.pop(key, None)
        for calculator in self.extra_ogb_calculators.values():
            field = 'socket_enabled' if calculator.parameter.canonical_kind == 'Orf' else 'plug_enabled'
            if calculator.depth_calculator and old.get(field) != channel_settings.get(field):
                for signal in tuple(calculator.depth_calculator.values):
                    calculator.forget(signal)
        range_changed = any((old_extra[key] != self.extra_config[key] for key in ('bottom', 'top')))
        old_routes = {key: old_extra.get(key) for key in ('enabled', 'paths', 'bottom', 'top')}
        new_routes = {key: self.extra_config.get(key) for key in old_routes}
        if old_routes != new_routes:
            self.extra_values.clear()
            self.extra_ogb_calculators.clear()
        elif old_extra.get('contacts', {}).get('enabled', False) != self.contacts_enabled:
            for calculator in self.extra_ogb_calculators.values():
                for signal in tuple(calculator.values):
                    parsed = parse_ogb_parameter(calculator.parameter.address(signal))
                    if parsed is not None and (not parsed.is_depth):
                        calculator.forget(signal)
        if not self.enabled or not self.map_enabled:
            self.map_event_until = 0
        if range_changed or old.get('pcs_enabled') != channel_settings.get('pcs_enabled'):
            self.pcs_value = None
        if range_changed or old.get('lms_enabled') != channel_settings.get('lms_enabled'):
            self.lms_value = None
        winner = self._winner()
        self._set_winner(winner)
        if winner[0] > 0:
            await self.handler_depth(winner[0])
            return None
        if not self.is_cleared and self.enabled:
            if all((old.get(field) == channel_settings.get(field) for field in ('enabled', 'map_enabled', 'socket_zone', 'plug_zone', 'socket_enabled', 'plug_enabled', 'pcs_enabled', 'lms_enabled', 'extra_parameters'))):
                await self.handler_depth(0)
                return None
        await self._clear_output()
        return None

    def reset_for_avatar_change(self, observed_at=None, *, preserve_panel_route=False):
        self.eye_height = None
        self.calculators.clear()
        self.speeds.samples.clear()
        self.calculator_inputs.clear()
        self.extra_values.clear()
        self.extra_ogb_calculators.clear()
        self.lms_value = None
        self.pcs_value = None
        self.query_input_expiries.clear()
        self.udp_input_times.clear()
        self.input_reset_time = time.perf_counter() if observed_at is None else max(self.input_reset_time, observed_at)
        self.avatar_parameter_paths = None
        self.has_native_ogb = False
        self.map_event_until = 0.0
        self.world_input = None
        self.raw_map_input = None
        self.panel.reset(preserve_route=preserve_panel_route)
        self._set_winner((0.0, '', '', '', 0.0))
        self._track_task(self._clear_output())

    def _emit_debug_event(self):
        if self.event_callback is None:
            return
        self.event_callback({'type': 'channel', 'device_kind': self.device_kind, 'channel': self.channel, 'parameter': self.last_parameter, 'raw_value': self.last_raw_value, 'source': self.active_source, 'strength_percentage': self.current_strength_percentage, 'active': self.is_active, 'active_zone': self.active_zone, 'sent_frame': self.last_sent_frame, 'sent_strengths': self.last_sent_strengths})

    async def _clear_output(self):
        if hasattr(self.DG_CONN, 'broadcast_sources') and self._winner()[0] > 0:
            await self.render_sources(force=True)
            return
        await self._clear_transport()

    async def _clear_transport(self):
        if self.world_exclusive:
            return
        self.motion.reset()
        self.is_cleared = True
        self.input_depth = 0.0
        self.depth_current_strength = 0.0
        self.is_active = False
        self.current_strength_percentage = 0.0
        await self.DG_CONN.broadcast_clear_wave(self.channel, device_kind=self.device_kind)
        self.last_sent_frame = ''
        self.last_sent_strengths = (0, 0, 0, 0)
        self._emit_debug_event()
        if self.chatbox_manager:
            self.chatbox_manager.update_channel_mode(self.channel, self.current_mode, 0.0, is_active=False, device_kind=self.device_kind)

    async def clear_check(self):
        while True:
            await asyncio.sleep(0.05)
            now = time.monotonic()
            query_expired = [path for (path, expiry) in self.query_input_expiries.items() if expiry <= now]
            for path in query_expired:
                self.query_input_expiries.pop(path, None)
                if path == EYE_HEIGHT_ADDRESS:
                    self.eye_height = None
                parameter = parse_ogb_parameter(path)
                if parameter and parameter.canonical_kind in ('Orf', 'Pen'):
                    kind = SPS_SOCKET if parameter.canonical_kind == 'Orf' else SPS_PLUG
                    calculator = self.calculators.get((kind, parameter.zone_id))
                    if calculator is not None:
                        calculator.forget(parameter.signal)
                if parameter:
                    calculator = self.extra_ogb_calculators.get((parameter.namespace, parameter.kind, parameter.zone))
                    if calculator is not None:
                        calculator.forget(parameter.signal)
            expired = [address for (address, (_depth, expiry, _raw)) in self.extra_values.items() if expiry <= now]
            map_expired = bool(self.map_event_until and self.map_event_until <= now)
            lms_expired = self.lms_value is not None and self.lms_value[1] <= now
            if lms_expired:
                self.lms_value = None
            pcs_expired = self.pcs_value is not None and self.pcs_value[1] <= now
            if pcs_expired:
                self.pcs_value = None
            if map_expired:
                self.map_event_until = 0.0
            if expired or map_expired or lms_expired or pcs_expired or query_expired:
                for address in expired:
                    self.extra_values.pop(address, None)
                winner = self._winner(now)
                self._set_winner(winner)
                if winner[0] > 0:
                    await self.handler_depth(winner[0])
                else:
                    await self._clear_output()
            elif not self.is_cleared:
                if now > self.to_clear_time:
                    await self._clear_output()

    async def set_clear_after(self, seconds):
        self.is_cleared = False
        self.to_clear_time = time.monotonic() + seconds

    @staticmethod
    def generate_wave_100ms(freq, from_, to_):
        if not isinstance(freq, int) or not 0 <= freq <= 255:
            raise ValueError('波形频率必须是 0~255 之间的整数。')
        if not 0 <= from_ <= 1 or not 0 <= to_ <= 1:
            raise ValueError('波形强度必须位于 0~1。')
        from_value = int(100 * from_)
        to_value = int(100 * to_)
        result = [f'{freq:02X}'] * 4
        delta = (to_value - from_value) // 4
        result += [f'{min(max(from_value + delta * index, 0), 100):02X}' for index in range(1, 5)]
        return json.dumps([''.join(result)], separators=(',', ':'))

    async def handler_depth(self, depth):
        if self.world_exclusive:
            return
        depth = float(depth)
        self.input_depth = min(max(depth, 0.0), 1.0) if math.isfinite(depth) else 0.0
        strength = self._mapped_strength(self.input_depth, self.active_source)
        if strength > 0:
            self.is_cleared = False
            self.to_clear_time = float('inf')
        elif not hasattr(self.DG_CONN, 'broadcast_control'):
            await self.set_clear_after(0.5)
        else:
            self.is_cleared = False
            self.to_clear_time = float('inf')
        self.depth_current_strength = strength
        self.current_strength_percentage = strength
        self.is_active = strength > 0
        self._emit_debug_event()
        if self.chatbox_manager:
            self.chatbox_manager.update_channel_mode(self.channel, self.current_mode, strength, is_active=self.is_active, device_kind=self.device_kind)

    async def trigger_wave_event(self, frame, seconds):
        if not self.enabled or not self.map_enabled:
            return False
        self.raw_map_input = (frame, time.monotonic() + seconds)
        self.is_cleared = False
        await self.render_sources(force=True)
        return True

    async def set_world_input(self, ratio, deadline):
        previous = self.world_input
        self.world_input = (min(1.0, max(0.0, ratio)), deadline) if self.enabled and self.map_enabled and (ratio > 0) else None
        if previous != self.world_input:
            self.is_cleared = False
            await self.render_sources(force=True)

    async def clear_world_input(self):
        if self.world_input is not None:
            self.world_input = None
            await self.render_sources(force=True)

    def _panel_frame(self):
        name = self.panel.waveform or self.playback.current
        if name is None:
            return '0A0A0A0A00000000'
        if name != self._panel_waveform or self._panel_frames is None:
            try:
                frames = load_waveform_frames(name, self.device_kind, self.SETTINGS)
            except ValueError:
                name = self.waveform
                frames = load_waveform_frames(name, self.device_kind, self.SETTINGS)
            self._panel_frames = frames
            (self._panel_waveform, self._panel_frame_index) = (name, 0)
        frame = self._panel_frames[self._panel_frame_index]
        self._panel_frame_index = (self._panel_frame_index + 1) % len(self._panel_frames)
        return frame

    async def play_waveform_now(self, key):
        self.playback.play_now(key)
        self._playback_time = time.monotonic()
        await self.render_sources(force=True)
        return self.playback.snapshot()

    def _playback_frame(self):
        name = self.playback.current
        token = (name, self.playback.serial)
        if token != self._playback_token:
            self.wave_frames = load_waveform_frames(name, self.device_kind, self.SETTINGS) if name else ('0A0A0A0A00000000',)
            self.wave_frame_index = 0
            self._playback_token = token
        return (self.wave_frames[self.wave_frame_index], name)

    async def render_sources(self, force=False):
        async with self._output_lock:
            now = time.monotonic()
            if not force:
                if now - self._last_output_at < self.depth_update_time_window * 0.95:
                    return False
            self._sample_depth_speeds(now)
            hosts = self.DG_CONN.device_states()
            host_ids = tuple(sorted((str((state.get('transport'), state.get('connection_uuid'), state['slot_id'], state.get('generation'))) for state in hosts if state['device_kind'] == self.device_kind)))
            if self._panel_host_ids is not None and host_ids != self._panel_host_ids:
                self.panel.reset(preserve_route=True)
                self._playback_output = False
                self.raw_map_input = None
                self.map_event_until = 0
            self._panel_host_ids = host_ids
            self.playback.advance(min(0.25, max(0, now - self._playback_time)) if self._playback_time is not None else 0, self._playback_output and bool(host_ids) and (not self.DG_CONN.paused))
            (self._playback_time, self._playback_output) = (now, False)
            interaction = self._winner(now, external=False, depth_only=True)
            plain = self._winner(now, external=False, depth_only=False, contact_only=False)
            contact = self._winner(now, external=False, depth_only=False, contact_only=True)
            (depth, source, zone, parameter, raw) = interaction
            parsed = parse_ogb_parameter(parameter)
            attachment = source in (SPS_SOCKET, SPS_PLUG) or bool(parsed and parsed.is_depth)
            if depth <= 0 and (not source):
                attachment = self._last_attachment
                source = self._last_interaction_type
            else:
                (self._last_attachment, self._last_interaction_type) = (attachment, source)
            if (source == SPS_SOCKET and not self.socket_enabled) or (source == SPS_PLUG and not self.plug_enabled):
                attachment = False
            if attachment:
                self.motion.observe((source, zone), depth, now, self.response_settings)
            else:
                self.motion.reset()
            ratio = self._mapped_strength(depth, source, zone, parameter)
            if not attachment:
                ratio = depth
            (frame, playing) = self._playback_frame()
            if playing is None:
                ratio = 0
                plain = (0.0, '', '', '', 0.0)
                contact = (0.0, '', '', '', 0.0)
            if ratio > 0 or plain[0] > 0 or contact[0] > 0:
                self.wave_frame_index = (self.wave_frame_index + 1) % len(self.wave_frames)
            sources = [dict(id='interaction', source_type=source or '', ratio=ratio, depth=depth, parameter=parameter, zone=zone, frame=frame, response=self.response_settings, gain=self.motion.state(now, self.response_settings)[2] if attachment else 1, attachment=attachment, waveform=playing or '', source_limit=self.contact_limit if source == SOURCE_CONTACT else None)]
            if plain[0] > 0:
                sources.append(dict(id='parameters', source_type=plain[1], ratio=plain[0], depth=plain[0], parameter=plain[3], frame=frame, response=DIRECT_RESPONSE, attachment=False, source_limit=self.contact_limit if plain[1] == SOURCE_CONTACT else None, waveform=playing or ''))
            if contact[0] > 0:
                sources.append(dict(id='contacts', source_type=contact[1], ratio=contact[0], depth=contact[0], parameter=contact[3], frame=frame, response=DIRECT_RESPONSE, attachment=False, source_limit=self.contact_limit, waveform=playing or ''))
            limit = self.shock_settings['strength_limit']
            panel = self.panel.strength(limit, now) if self.panel_enabled and self.enabled else 0
            if playing is None and (not self.panel.waveform):
                panel = 0
            if self.panel.chatbox_requested:
                self.panel.chatbox_requested = False
                if self.chatbox_manager is not None:
                    self.chatbox_manager.toggle_from_panel(now)
            if panel > 0:
                sources.append(dict(id='panel', source_type=SOURCE_PANEL, ratio=panel / limit, frame=self._panel_frame(), response=DIRECT_RESPONSE, attachment=False, parameter=self.panel.parameter, waveform=self._panel_waveform))
            if self.map_enabled and self.enabled:
                if self.raw_map_input is not None and self.raw_map_input[1] > now:
                    sources.append(dict(id='map_wave', source_type=SOURCE_MAP, ratio=1.0, frame=self.raw_map_input[0], response=DIRECT_RESPONSE, attachment=False, parameter='地图波形', deadline=self.raw_map_input[1]))
                if self.map_event_until > now:
                    sources.append(dict(id='map', source_type=SOURCE_MAP, ratio=1.0, frame='0A0A0A0A64646464', response=DIRECT_RESPONSE, attachment=False, parameter='地图事件', deadline=self.map_event_until))
                if self.world_input is not None and self.world_input[1] > now:
                    sources.append(dict(id='world', source_type=SOURCE_MAP, ratio=self.world_input[0], frame='0A0A0A0A64646464', response=DIRECT_RESPONSE, attachment=False, parameter='麻将世界事件', deadline=self.world_input[1]))
            if not self.enabled:
                await self._clear_transport()
                return False
            if not any((s['ratio'] > 0 for s in sources)):
                if self.is_cleared:
                    return False
            sent = await self.DG_CONN.broadcast_sources(self.channel, sources, self.device_kind, now=now, replace=force)
            self._last_output_at = now
            winner = self._winner(now)
            self._set_winner(winner)
            await self.handler_depth(winner[0])
            records = [state.get('control', {}).get(self.channel, {}) for state in self.DG_CONN.device_states() if state['device_kind'] == self.device_kind]
            self._playback_output = sent is not False and any(item.get('output', 0) > 0 and not item.get('feedback_fault') and any(frame_amplitudes(item.get('frame', '0A0A0A0A00000000'))) for item in records)
            if not any((item.get('output', 0) > 0 for item in records)):
                if not any((s['ratio'] > 0 for s in sources)):
                    self.is_cleared = True
            return sent

    async def depth_background_wave_feeder(self):
        last_strength = 0.0
        while True:
            await asyncio.sleep(self.depth_update_time_window)
            if self.world_exclusive:
                continue
            if hasattr(self.DG_CONN, 'broadcast_sources'):
                await self.render_sources()
                continue
            now = time.monotonic()
            self._sample_depth_speeds(now)
            if self.active_source == SOURCE_MAP and self.map_event_until <= now:
                winner = self._winner(now)
                await self._clear_output()
                self._set_winner(winner)
                if winner[0] <= 0:
                    last_strength = 0.0
                    continue
                await self.handler_depth(winner[0])
            if self.depth_weight != 1 or self.map_event_until or self.active_source == SOURCE_MAP:
                winner = self._winner(now)
                self._set_winner(winner)
                await self.handler_depth(winner[0])
            current_strength = self.depth_current_strength
            if current_strength == 0 and self.is_cleared:
                last_strength = 0.0
                continue
            if current_strength == last_strength == 0:
                if not hasattr(self.DG_CONN, 'broadcast_control'):
                    continue
            if self.active_source == SOURCE_MAP:
                source_frame = '0A0A0A0A64646464'
            else:
                source_frame = self.wave_frames[self.wave_frame_index]
                self.wave_frame_index = (self.wave_frame_index + 1) % len(self.wave_frames)
            control = getattr(self.DG_CONN, 'broadcast_control', None)
            if control is not None:
                now = time.monotonic()
                gain = self.motion.state(now, self.response_settings)[2] if self.active_source in (SPS_SOCKET, SPS_PLUG) else 1.0
                options = {'now': now}
                if self.active_source == SOURCE_MAP:
                    options['deadline'] = self.map_event_until
                ratio = current_strength
                if self.active_source == SOURCE_CONTACT:
                    options['source_limit'] = self.contact_limit
                    ratio = map_depth_to_strength(self.input_depth, self.depth_curve)
                await control(self.channel, source_frame, ratio, gain, self.response_settings, self.device_kind, **options)
                continue
            sent_frame = scale_coyote_frame(source_frame, current_strength)
            wave = json.dumps([sent_frame], separators=(',', ':'))
            last_strength = current_strength
            started = time.perf_counter()
            delivered = await self.DG_CONN.broadcast_wave(self.channel, wavestr=wave, device_kind=self.device_kind)
            from srv.diagnostics import record_latency
            record_latency(f'output.{self.device_kind}.enqueue_or_send', started)
            if delivered is False:
                continue
            self.last_sent_frame = sent_frame
            self.last_sent_strengths = frame_amplitudes(sent_frame)
            self._emit_debug_event()
