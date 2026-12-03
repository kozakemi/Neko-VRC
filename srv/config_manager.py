import copy
import re
import secrets
import uuid
from pathlib import Path
import yaml
from srv.persistence import atomic_write_text
from srv.app_paths import (APP_NAME, LEGACY_APP_NAME, PRODUCT_NAME, CONFIG_FILE_VERSION, CONFIG_FILENAME, roaming_directory)
from srv import WAVEFORM_NAMES_BY_DEVICE
from srv.depth_curve import LINEAR_DEPTH_CURVE, validate_depth_curve
from srv.strength_response import DEFAULT_RESPONSE, validate_response
from srv.channel_modulation import validate_modulation
from srv.soundpad import validate_panel_buttons
from srv.waveform_playback import DEFAULT_PLAYBACK, validate_playback
DEFAULT_EXTRA_PARAMETERS = ('/avatar/parameters/Shock/TouchAreaA', '/avatar/parameters/Shock/TouchAreaC', '/avatar/parameters/Shock/wildcard/*')
TRIGGER_SWITCH_FIELDS = ('socket_enabled', 'plug_enabled', 'pcs_enabled', 'lms_enabled')

def default_trigger_switches(device_kind):
    return {'socket_enabled': True, 'plug_enabled': True, 'pcs_enabled': False, 'lms_enabled': False}

DEFAULT_BASIC_SETTINGS = {'dglab3': {device_kind: {'sync_channels': False, 'socket_depth_split': False, 'channel_a': {**default_trigger_switches(device_kind), 'enabled': True, 'map_enabled': True, 'panel_enabled': False, 'panel_buttons': {}, 'waveform_playback': copy.deepcopy(DEFAULT_PLAYBACK), 'socket_zone': '*', 'plug_zone': '*', 'extra_parameters': {'enabled': True, 'contacts': {'enabled': False, 'strength_limit': None}, 'paths': list(DEFAULT_EXTRA_PARAMETERS), 'bottom': 0.0, 'top': 1.0}, 'strength_limit': 100, 'depth_curve': list(LINEAR_DEPTH_CURVE), 'response': dict(DEFAULT_RESPONSE)}, 'channel_b': {**default_trigger_switches(device_kind), 'enabled': True, 'map_enabled': True, 'panel_enabled': False, 'panel_buttons': {}, 'waveform_playback': copy.deepcopy(DEFAULT_PLAYBACK), 'socket_zone': '*', 'plug_zone': '*', 'extra_parameters': {'enabled': True, 'contacts': {'enabled': False, 'strength_limit': None}, 'paths': list(DEFAULT_EXTRA_PARAMETERS), 'bottom': 0.0, 'top': 1.0}, 'strength_limit': 100, 'depth_curve': list(LINEAR_DEPTH_CURVE), 'response': dict(DEFAULT_RESPONSE)}} for device_kind in ('coyote', 'opossum')}, 'version': CONFIG_FILE_VERSION}
DEFAULT_SETTINGS = {'SERVER_IP': None, 'connections': {'coyote': {'mode': 'bluetooth', 'address': '', 'model': 'coyote3'}, 'opossum': {'mode': 'bluetooth', 'address': '', 'model': 'opossum'}}, 'dglab3': {(device_kind,): {channel: {'depth': {'freq_ms': 10, 'waveform': WAVEFORM_NAMES_BY_DEVICE[device_kind][0]}} for channel in ('channel_a', 'channel_b')} for device_kind in ('coyote', 'opossum')}, 'ws': {'master_uuid': None, 'listen_host': '0.0.0.0', 'listen_port': 28846}, 'osc': {'listen_host': '127.0.0.1', 'listen_port': 9001}, 'oscquery': {'listen_host': '127.0.0.1', 'listen_port': 8801}, 'relay': {'enabled': False, 'listen_host': '127.0.0.1', 'listen_port': 9001, 'vrcft_host': '127.0.0.1', 'vrcft_port': 9011, 'internal_host': '127.0.0.1', 'internal_port': 9021}, 'web_server': {'listen_host': '127.0.0.1', 'listen_port': 8800}, 'log_level': 'INFO', 'version': CONFIG_FILE_VERSION, 'general': {'theme': 'system', 'run_in_background': True, 'steamvr_auto_start': False, 'game_bridge_enabled': True, 'onboarding': {'status': 'pending', 'step': 0, 'device': 'coyote'}, 'local_ip_detect': {'host': '223.5.5.5', 'port': 80}}, 'chatbox': {'enable': True, 'show_strength_animation': True, 'show_channel_limits': True, 'show_waveform_name': False, 'show_panel_buttons': False, 'show_when_idle': False, 'osc_host': '127.0.0.1', 'osc_port': 9000, 'update_interval': 1.0, 'set_avatar_parameter': True}, 'api': {'control_enabled': False, 'token': None}}

def merge_defaults(defaults, values):
    '''Recursively add missing defaults without overwriting user values.'''

    if not isinstance(values, dict):
        return copy.deepcopy(values)
    merged = copy.deepcopy(defaults)
    for key, value in values.items():
        if key in merged and isinstance(merged[key], dict) and isinstance(value, dict):
            merged[key] = merge_defaults(merged[key], value)
        else:
            merged[key] = copy.deepcopy(value)
    return merged

def apply_basic_settings(settings, basic_settings):
    '''Build the runtime settings without mutating persisted dictionaries.'''

    runtime = copy.deepcopy(settings)
    for device_kind in ('coyote', 'opossum'):
        synced = basic_settings['dglab3'][device_kind].get('sync_channels', False)
        split = device_kind == 'opossum' and basic_settings['dglab3'][device_kind].get('socket_depth_split', False)
        shared = synced or split
        for channel in ('channel_a', 'channel_b'):
            source_channel = 'channel_a' if shared else channel
            basic_channel = basic_settings['dglab3'][device_kind][source_channel]
            if shared and channel == 'channel_b':
                runtime['dglab3'][device_kind][channel] = copy.deepcopy(runtime['dglab3'][device_kind]['channel_a'])
            runtime_channel = runtime['dglab3'][device_kind][channel]
            runtime_channel['self_enabled'] = basic_channel.get('self_enabled', True)
            runtime_channel['depth_weight'] = basic_channel.get('depth_weight', 100)
            runtime_channel['modulation'] = validate_modulation(basic_channel.get('modulation', {}))
            runtime_channel['enabled'] = basic_channel.get('enabled', True)
            runtime_channel['panel_enabled'] = basic_channel.get('panel_enabled', False)
            runtime_channel['panel_sync'] = synced
            runtime_channel['socket_depth_split'] = split
            runtime_channel['panel_buttons'] = validate_panel_buttons(basic_channel.get('panel_buttons', {}))
            runtime_channel['waveform_playback'] = validate_playback(basic_channel.get('waveform_playback', {}))
            runtime_channel['map_enabled'] = basic_channel.get('map_enabled', basic_channel['extra_parameters']['enabled'])
            runtime_channel['socket_zone'] = basic_channel['socket_zone']
            runtime_channel['plug_zone'] = basic_channel['plug_zone']
            runtime_channel['extra_parameters'] = copy.deepcopy(basic_channel['extra_parameters'])
            runtime_channel['strength_limit'] = basic_channel['strength_limit']
            runtime_channel['depth_curve'] = copy.deepcopy(basic_channel.get('depth_curve', list(LINEAR_DEPTH_CURVE)))
            runtime_channel['response'] = validate_response(basic_channel.get('response', {}))
            if 'zone_profiles' in basic_channel:
                runtime_channel['zone_profiles'] = copy.deepcopy(basic_channel['zone_profiles'])
            for field, default in default_trigger_switches(device_kind).items():
                runtime_channel[field] = basic_channel.get(field, basic_channel['extra_parameters']['enabled'] if field == 'map_enabled' else default)
    return runtime

def synchronize_channels(settings, basic):
    for kind in ('coyote', 'opossum'):
        if basic['dglab3'][kind].get('sync_channels', False) or kind == 'opossum' and basic['dglab3'][kind].get('socket_depth_split', False):
            basic['dglab3'][kind]['channel_b'] = copy.deepcopy(basic['dglab3'][kind]['channel_a'])
            settings['dglab3'][kind]['channel_b'] = copy.deepcopy(settings['dglab3'][kind]['channel_a'])

def migrate_sps_schema(settings, basic_settings):
    '''Migrate old single-trigger channels to the automatic max-source model.'''

    old_runtime_root = copy.deepcopy(settings.get('dglab3', {}))
    settings = merge_defaults(DEFAULT_SETTINGS, settings)
    migrated_basic = copy.deepcopy(DEFAULT_BASIC_SETTINGS)
    old_basic_root = basic_settings.get('dglab3', {})
    migrated_runtime = copy.deepcopy(DEFAULT_SETTINGS['dglab3'])
    for device_kind in ('coyote', 'opossum'):
        migrated_basic['dglab3'][device_kind]['sync_channels'] = old_basic_root.get(device_kind, {}).get('sync_channels', False)
        migrated_basic['dglab3'][device_kind]['socket_depth_split'] = old_basic_root.get(device_kind, {}).get('socket_depth_split', False)
        for channel_name in ('channel_a', 'channel_b'):
            shared_basic = old_basic_root.get(channel_name, {})
            device_basic = old_basic_root.get(device_kind, {}).get(channel_name, {})
            old_basic = device_basic if isinstance(device_basic, dict) and device_basic else shared_basic
            new_basic = migrated_basic['dglab3'][device_kind][channel_name]
            new_basic['self_enabled'] = old_basic.get('self_enabled', True)
            new_basic['depth_weight'] = old_basic.get('depth_weight', 100)
            new_basic['modulation'] = validate_modulation(old_basic.get('modulation', {}))
            if 'zone_profiles' in old_basic:
                new_basic['zone_profiles'] = copy.deepcopy(old_basic['zone_profiles'])
            if 'depth_curve' in old_basic:
                new_basic['depth_curve'] = copy.deepcopy(old_basic['depth_curve'])
            if 'response' in old_basic:
                new_basic['response'] = copy.deepcopy(old_basic['response'])
            for field in TRIGGER_SWITCH_FIELDS:
                if field in old_basic:
                    new_basic[field] = old_basic[field]
            strength_limit = old_basic.get('strength_limit')
            if not isinstance(strength_limit, int) and isinstance(shared_basic, dict):
                strength_limit = shared_basic.get(f'{device_kind}_strength_limit')
                if not isinstance(strength_limit, int):
                    strength_limit = shared_basic.get('strength_limit')
            if isinstance(strength_limit, int):
                new_basic['strength_limit'] = strength_limit
            for trigger_type, field in (('sps_socket', 'socket_zone'), ('sps_plug', 'plug_zone')):
                configured = old_basic.get(field)
                if isinstance(configured, str) and configured.strip():
                    new_basic[field] = configured.strip()
                elif old_basic.get('trigger_type') == trigger_type and isinstance(old_basic.get('zone'), str) and old_basic['zone'].strip():
                    new_basic[field] = old_basic['zone'].strip()
            old_extra = old_basic.get('extra_parameters')
            new_basic['enabled'] = old_basic.get('enabled', True)
            new_basic['panel_enabled'] = old_basic.get('panel_enabled', False)
            new_basic['panel_buttons'] = copy.deepcopy(old_basic.get('panel_buttons', {}))
            new_basic['waveform_playback'] = validate_playback(old_basic.get('waveform_playback', DEFAULT_PLAYBACK))
            new_basic['map_enabled'] = old_basic.get('map_enabled', old_extra.get('enabled', True) if isinstance(old_extra, dict) else True)
            if isinstance(old_extra, dict):
                new_basic['extra_parameters'] = merge_defaults(new_basic['extra_parameters'], old_extra)
            elif isinstance(old_basic.get('avatar_params'), list):
                paths = [str(item).strip() for item in old_basic['avatar_params'] if str(item).strip()]
                if paths:
                    new_basic['extra_parameters']['paths'] = paths
            contacts = new_basic['extra_parameters'].get('contacts')
            if isinstance(contacts, dict):
                contact_limit = contacts.get('strength_limit')
                if type(contact_limit) in (int, float) and contact_limit > new_basic['strength_limit']:
                    contacts['strength_limit'] = new_basic['strength_limit']
            shared_runtime = old_runtime_root.get(channel_name, {})
            device_runtime = old_runtime_root.get(device_kind, {}).get(channel_name, {})
            old_runtime = device_runtime if isinstance(device_runtime, dict) and device_runtime else shared_runtime
            frequency = None
            waveform = None
            if isinstance(old_runtime.get('depth'), dict):
                frequency = old_runtime['depth'].get('freq_ms')
                waveform = old_runtime['depth'].get('waveform')
            legacy_mode = old_runtime.get('mode_config')
            if frequency is None and isinstance(legacy_mode, dict):
                distance = legacy_mode.get('distance')
                if isinstance(distance, dict):
                    frequency = distance.get('freq_ms')
            if waveform is None and isinstance(legacy_mode, dict):
                shock = legacy_mode.get('shock')
                if isinstance(shock, dict):
                    waveform = shock.get('waveform')
            default_depth = DEFAULT_SETTINGS['dglab3'][device_kind][channel_name]['depth']
            if isinstance(frequency, int):
                if not 0 <= frequency <= 255:
                    frequency = default_depth['freq_ms']
            if waveform not in WAVEFORM_NAMES_BY_DEVICE[device_kind] and waveform not in settings.get('_waveform_frames', {}).get(device_kind, {}):
                waveform = default_depth['waveform']
            migrated_runtime[device_kind][channel_name] = {'depth': {'freq_ms': frequency, 'waveform': waveform}}
            continue
        continue
    settings['dglab3'] = migrated_runtime
    synchronize_channels(settings, migrated_basic)
    settings['dglab3'].pop('waveform_sync', None)
    settings.pop('device', None)
    settings.pop('opossum', None)
    settings['version'] = CONFIG_FILE_VERSION
    migrated_basic['version'] = CONFIG_FILE_VERSION
    return settings, migrated_basic

def _validate_port(section, name):
    port = section.get(name)
    if not isinstance(port, int) or not 1 <= port <= 65535:
        raise ValueError(f'{name} 必须是 1~65535 之间的整数。')


def _validate_host(section, name):
    host = section.get(name)
    if not isinstance(host, str) or not host.strip() or any(char.isspace() for char in host):
        raise ValueError(f'{name} 不是有效的监听地址。')


def validate_onboarding(value):
    if isinstance(value, dict) and set(value) == {'device', 'status', 'step'} and value['status'] in ('pending', 'completed', 'skipped') and type(value['step']) is int:
        if 0 <= value['step'] <= 4:
            if value['device'] not in ('coyote', 'opossum'):
                raise ValueError('新手引导状态无效。')
    return copy.deepcopy(value)

def validate_config(settings, basic_settings):
    validate_onboarding(settings.get('general', {}).get('onboarding', {'status': 'pending', 'step': 0, 'device': 'coyote'}))
    connections = settings.get('connections', DEFAULT_SETTINGS['connections'])
    if not isinstance(connections, dict):
        raise ValueError('connections 必须是设备连接配置。')
    for kind in ('coyote', 'opossum'):
        connection = connections.get(kind)
        if not isinstance(connection, dict) or connection.get('mode') not in ('app', 'bluetooth'):
            raise ValueError(f'{kind} 连接方式无效。')
        if not isinstance(connection.get('address'), str):
            raise ValueError(f'{kind} 蓝牙地址无效。')
        models = ('coyote3', 'coyote2') if kind == 'coyote' else ('opossum',)
        if connection.get('model') not in models:
            raise ValueError(f'{kind} 蓝牙型号无效。')
    general = settings['general']
    for option in ('run_in_background', 'steamvr_auto_start', 'game_bridge_enabled'):
        if not isinstance(general.get(option), bool):
            raise ValueError(f'general.{option} 必须是布尔值。')
    for section_name in ('osc', 'web_server', 'ws'):
        section = settings[section_name]
        _validate_host(section, 'listen_host')
        _validate_port(section, 'listen_port')
    relay = settings['relay']
    for host_name in ('listen_host', 'vrcft_host', 'internal_host'):
        _validate_host(relay, host_name)
    for port_name in ('listen_port', 'vrcft_port', 'internal_port'):
        _validate_port(relay, port_name)
    if relay['enabled']:
        listen = relay['listen_host'], relay['listen_port']
        vrcft = relay['vrcft_host'], relay['vrcft_port']
        internal = relay['internal_host'], relay['internal_port']
        wildcard_hosts = {'::', '[::]', '0.0.0.0'}
        def overlaps_listener(target):
            return target == listen or target[1] == listen[1] and (listen[0] in wildcard_hosts or target[0] in ('127.0.0.1', 'localhost', '::1'))

        if overlaps_listener(vrcft) or overlaps_listener(internal):
            raise ValueError('分流目标不能与分流入口相同，否则会形成 UDP 循环。')
        if vrcft == internal:
            raise ValueError('VRCFT 目标与本程序内部目标不能相同。')
    if settings.get('general', {}).get('theme', 'system') not in ('system', 'light', 'dark'):
        raise ValueError('general.theme 必须为 system、light 或 dark。')
    chatbox = settings['chatbox']
    for field in ('enable', 'show_strength_animation', 'show_channel_limits', 'show_waveform_name', 'show_panel_buttons', 'show_when_idle'):
        if type(chatbox.get(field, True)) is not bool:
            raise ValueError(f'chatbox.{field} 必须是布尔值。')
    _validate_host(chatbox, 'osc_host')
    _validate_port(chatbox, 'osc_port')
    if float(chatbox['update_interval']) < 1.0:
        raise ValueError('chatbox.update_interval 不能小于 1 秒。')
    for device_kind in ('coyote', 'opossum'):
        if type(basic_settings['dglab3'][device_kind].get('sync_channels', False)) is not bool:
            raise ValueError('AB 同步开关无效。')
        split = basic_settings['dglab3'][device_kind].get('socket_depth_split', False)
        if type(split) is not bool or split and device_kind != 'opossum':
            raise ValueError('插座深度分段模式仅适用于负鼠。')
        if split and basic_settings['dglab3'][device_kind].get('sync_channels', False):
            raise ValueError('插座深度分段与 A/B 同步不能同时启用。')
        for channel_name in ('channel_a', 'channel_b'):
            basic_channel = basic_settings['dglab3'][device_kind][channel_name]
            path = f'{device_kind}.{channel_name}'
            if type(basic_channel.get('self_enabled', True)) is not bool:
                raise ValueError('自我触发开关无效。')
            weight = basic_channel.get('depth_weight', 100)
            if type(weight) in (int, float):
                if 0 <= weight:
                    if not weight <= 100:
                        raise ValueError('深度权重必须在 0~100。')
                        raise ValueError('深度权重必须在 0~100。')
            validate_modulation(basic_channel.get('modulation', {}))
            validate_panel_buttons(basic_channel.get('panel_buttons', {}))
            validate_playback(basic_channel.get('waveform_playback', {}))
            for field, default in {**default_trigger_switches(device_kind), 'enabled': True, 'map_enabled': True, 'panel_enabled': False}.items():
                if not isinstance(basic_channel.get(field, default), bool):
                    raise ValueError(f'{path}.{field} 必须是布尔值。')
            limit = basic_channel['strength_limit']
            profiles = basic_channel.get('zone_profiles', {})
            if not isinstance(profiles, dict):
                raise ValueError(f'{path}.zone_profiles 必须是字典。')
            for name, selection in profiles.items():
                if not isinstance(name, str) or not name or not isinstance(selection, dict):
                    raise ValueError(f'{path}.zone_profiles 模型记录无效。')
                for field in ('socket_zone', 'plug_zone'):
                    zone = selection.get(field, '*')
                    if not isinstance(zone, str) or not zone.strip() or '/' in zone:
                        raise ValueError(f'{path}.zone_profiles 部位记录无效。')
            if isinstance(limit, int):
                if not 0 <= limit <= 200:
                    raise ValueError(f'{path}.strength_limit 必须是 0~200 之间的整数。')
            try:
                validate_depth_curve(basic_channel.get('depth_curve', LINEAR_DEPTH_CURVE))
            except ValueError as exc:
                raise ValueError(f'{path}.depth_curve: {exc}') from exc
            try:
                validate_response(basic_channel.get('response', {}))
            except ValueError as exc:
                raise ValueError(f'{path}.response: {exc}') from exc
            for field in ('socket_zone', 'plug_zone'):
                zone = basic_channel[field]
                if isinstance(zone, str):
                    if not zone.strip() or zone != '*' and '/' in zone:
                        raise ValueError(f'{path}.{field} 必须是有效的 SPS 部位 ID。')
            extra = basic_channel['extra_parameters']
            contacts = extra.get('contacts', {'enabled': False, 'strength_limit': None})
            if not isinstance(contacts, dict) or type(contacts.get('enabled', False)) is not bool:
                raise ValueError(f'{path}.extra_parameters.contacts.enabled 必须是布尔值。')
            contact_limit = contacts.get('strength_limit')
            percent = contacts.get('strength_percent')
            if percent is not None:
                if type(percent) in (int, float):
                    if not 0 <= percent <= 100:
                        raise ValueError(f'{path}.extra_parameters.contacts.strength_percent 必须介于 0 和 100 之间。')
            if contact_limit is not None:
                if type(contact_limit) in (int, float):
                    if not 0 <= contact_limit <= limit:
                        raise ValueError(f'{path}.extra_parameters.contacts.strength_limit 必须介于 0 和通道上限之间。')
            if not isinstance(extra.get('enabled'), bool):
                raise ValueError(f'{path}.extra_parameters.enabled 必须是布尔值。')
            paths = extra.get('paths')
            if isinstance(paths, list):
                if any((not item.startswith('/avatar/parameters/') for item in paths if isinstance(item, str))):
                    raise ValueError(f'{path}.extra_parameters.paths 包含无效 OSC 参数。')
            bottom, top = extra.get('bottom'), extra.get('top')
            if not isinstance(bottom, (int, float)) or not isinstance(top, (int, float)) or float(bottom) >= float(top):
                raise ValueError(f'{path}.extra_parameters 范围无效。')
            frequency = settings['dglab3'][device_kind][channel_name]['depth']['freq_ms']
            if isinstance(frequency, int):
                if not 0 <= frequency <= 255:
                    raise ValueError(f'{path}.depth.freq_ms 必须是 0~255 之间的整数。')
            waveform = settings['dglab3'][device_kind][channel_name]['depth']['waveform']
            if waveform not in WAVEFORM_NAMES_BY_DEVICE[device_kind] and waveform not in settings.get('_waveform_frames', {}).get(device_kind, {}):
                raise ValueError(f'{path}.depth.waveform 不是有效波形。')
            for item in validate_playback(basic_channel.get('waveform_playback', {}))['items']:
                if item['id'] not in WAVEFORM_NAMES_BY_DEVICE[device_kind] and item['id'] not in settings.get('_waveform_frames', {}).get(device_kind, {}):
                    raise ValueError(f'{path}.waveform_playback 包含本设备不可用的波形。')
            continue
        continue
    try:
        uuid.UUID(str(settings['ws']['master_uuid']))
    except (ValueError, TypeError, AttributeError):
        exc = contact_limit
        raise ValueError('ws.master_uuid 必须是有效 UUID。') from exc
        exc = None
        del exc
    if settings['api']['control_enabled'] and not settings['api'].get('token'):
        raise ValueError('启用 API 控制时必须设置 api.token。')

def parse_endpoint(value):
    '''Parse host:port or [IPv6]:port into a validated pair.'''

    value = str(value).strip()
    if value.startswith('['):
        match = re.fullmatch('\\[([^]]+)]:(\\d+)', value)
        if not match:
            raise ValueError(f'地址格式无效：{value}')
        host, port_text = match.groups()
    else:
        try:
            host, port_text = value.rsplit(':', 1)
        except ValueError as exc:
            raise ValueError(f'地址格式无效：{value}') from exc
    port = int(port_text)
    section = {'host': host, 'port': port}
    _validate_host(section, 'host')
    _validate_port(section, 'port')
    return host, port

def format_endpoint(host, port):
    host = str(host)
    if ':' in host and not host.startswith('['):
        return f'[{host}]:{port}'
    return f'{host}:{port}'

class ConfigManager:
    def __init__(self, app_dir=None, config_dir=None):
        self.app_dir = Path(app_dir) if app_dir else Path.cwd()
        self.legacy_config_dir = None
        if config_dir is None:
            roaming = roaming_directory()
            config_dir = roaming / APP_NAME
            self.legacy_config_dir = roaming / LEGACY_APP_NAME
        self.config_dir = Path(config_dir)
        self.path = self.config_dir / CONFIG_FILENAME
        self.migrated_from = None
        from srv.waveform_library import WaveformLibrary
        self.waveform_library = WaveformLibrary(self.config_dir)

    def _new_config(self):
        settings = copy.deepcopy(DEFAULT_SETTINGS)
        basic = copy.deepcopy(DEFAULT_BASIC_SETTINGS)
        settings['ws']['master_uuid'] = str(uuid.uuid4())
        settings['api']['token'] = secrets.token_urlsafe(32)
        return settings, basic

    def _read_yaml(self, path):
        with Path(path).open('r', encoding='utf-8') as stream:
            value = yaml.safe_load(stream) or {}
        if not isinstance(value, dict):
            raise ValueError(f'配置文件格式无效：{path}')
        return value

    def _find_legacy_files(self):
        candidates = tuple(dict.fromkeys((base for base in (self.config_dir, self.legacy_config_dir, self.app_dir) if base is not None)))
        for version in ('v2.0', 'v0.9', 'v0.8', 'v0.7', 'v0.6', 'v0.5', 'v0.4', 'v0.3'):
            for base in candidates:
                unified = base / f'settings-{version}.yaml'
                if unified.exists():
                    return unified
        for base in candidates:
            advanced = base / 'settings-advanced-v0.2.yaml'
            basic = base / 'settings-v0.2.yaml'
            if advanced.exists() and basic.exists():
                return advanced, basic

    def load(self):
        self.config_dir.mkdir(parents=True, exist_ok=True)
        new_profile = False
        if self.path.exists():
            document = self._read_yaml(self.path)
            settings = document.get('settings', {})
            basic = document.get('channels', {})
        else:
            legacy = self._find_legacy_files()
            if legacy:
                if isinstance(legacy, Path):
                    document = self._read_yaml(legacy)
                    settings = document.get('settings', {})
                    basic = document.get('channels', {})
                    self.migrated_from = str(legacy)
                else:
                    advanced_path, basic_path = legacy
                    settings = self._read_yaml(advanced_path)
                    basic = self._read_yaml(basic_path)
                    self.migrated_from = str(advanced_path.parent)
            else:
                settings, basic = self._new_config()
                new_profile = True
        if not new_profile:
            if 'onboarding' not in settings.get('general', {}):
                settings.setdefault('general', {})['onboarding'] = {'status': 'skipped', 'step': 0, 'device': 'coyote'}
        settings, basic = migrate_sps_schema(self.waveform_library.attach(settings), basic)
        settings['general']['game_bridge_enabled'] = True
        if settings['ws'].get('master_uuid') is None:
            settings['ws']['master_uuid'] = str(uuid.uuid4())
        if settings['api'].get('token') is None:
            settings['api']['token'] = secrets.token_urlsafe(32)
        validate_config(settings, basic)
        self.save(settings, basic)
        return settings, basic

    def save(self, settings, basic_settings):
        settings = copy.deepcopy(settings)
        basic_settings = copy.deepcopy(basic_settings)
        synchronize_channels(settings, basic_settings)
        settings['version'] = CONFIG_FILE_VERSION
        basic_settings['version'] = CONFIG_FILE_VERSION
        validate_config(settings, basic_settings)
        settings.pop('_waveform_frames', None)
        settings.pop('_waveform_names', None)
        self.config_dir.mkdir(parents=True, exist_ok=True)
        document = {'version': CONFIG_FILE_VERSION, 'settings': settings, 'channels': basic_settings}
        atomic_write_text(self.path, yaml.safe_dump(document, allow_unicode=True, sort_keys=False))



# Recovered literal defaults replace the decompiler-truncated initialization loops.
from srv.recovered_defaults import DEFAULT_SETTINGS, DEFAULT_BASIC_SETTINGS
