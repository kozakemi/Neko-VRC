import time
import unicodedata
from loguru import logger
from pythonosc.udp_client import SimpleUDPClient
BAR_FILLED = '█'
BAR_EMPTY = '\u3000'
BAR_CELLS = 5
CHATBOX_MAX_CHARACTERS = 144
CHATBOX_MAX_LINES = 9

class AdvancedChatboxManager:

    def __init__(self, settings):
        self.enabled = settings.get('chatbox', {}).get('enable', True)
        self.settings = settings.get('chatbox', {})
        self.waveform_names = settings.get('_waveform_names', {})
        self.panel_displays = {}
        self.channel_waveforms = {}
        for kind in ('coyote', 'opossum'):
            self.channel_waveforms[kind] = {}
            for channel in ('A', 'B'):
                config = settings.get('dglab3', {}).get(kind, {}).get('channel_' + channel.lower(), {})
                playback = config.get('waveform_playback', {})
                items = playback.get('items', [])
                self.channel_waveforms[kind][channel] = (items[0]['id'] if items else '') if playback.get('mode') == 'playlist' else config.get('depth', {}).get('waveform', '')
        self.channel_enabled = {kind: {channel: settings.get('dglab3', {}).get(kind, {}).get('channel_' + channel.lower(), {}).get('enabled', True) for channel in ('A', 'B')} for kind in ('coyote', 'opossum')}
        self.osc_client = None
        self.update_interval = 1.0
        self.last_update_time = 0.0
        self.last_status_text = None
        self.last_device_keys = ()
        self.panel_revision = 0
        self._last_panel_toggle = float('-inf')
        self.channel_modes = {device_kind: {channel: {'mode': 'unknown', 'strength_percentage': 0.0, 'is_active': False, 'last_active_time': 0.0, 'duration': 0.0} for channel in ('A', 'B')} for device_kind in ('coyote', 'opossum')}
        if self.enabled:
            self.osc_client = SimpleUDPClient(self.settings.get('osc_host', '127.0.0.1'), int(self.settings.get('osc_port', 9000)))
            if self.settings.get('set_avatar_parameter', True):
                try:
                    self.osc_client.send_message('/avatar/parameters/ChatboxEnable', 1.0)
                    logger.info('Chatbox功能已启用')
                except Exception as exc:
                    logger.warning(f'启用Chatbox失败: {exc}')
                    return

    def toggle_from_panel(self, now):
        if now - self._last_panel_toggle < 1:
            return
        self._last_panel_toggle = now
        if self.enabled:
            self.cleanup()
            self.enabled = False
        else:
            self.osc_client = SimpleUDPClient(self.settings.get('osc_host', '127.0.0.1'), int(self.settings.get('osc_port', 9000)))
            self.enabled = True
            (self.last_update_time, self.last_status_text) = (0.0, None)
            if self.settings.get('set_avatar_parameter', True):
                self.osc_client.send_message('/avatar/parameters/ChatboxEnable', 1.0)
        self.settings['enable'] = self.enabled
        self.panel_revision += 1

    def update_channel_mode(self, channel, mode, strength_percentage, is_active=False, duration=0, device_kind='coyote'):
        """更新通道模式信息。"""
        channel = channel.upper()
        if device_kind in self.channel_modes and channel in self.channel_modes[device_kind]:
            channel_info = self.channel_modes[device_kind][channel]
            channel_info['mode'] = mode
            channel_info['strength_percentage'] = strength_percentage
            channel_info['is_active'] = is_active
            channel_info['duration'] = duration
            if is_active:
                channel_info['last_active_time'] = time.monotonic()

    def get_mode_display_name(self, mode):
        """获取模式显示名称。"""
        mode_names = {'sps_socket': 'Socket 深度', 'sps_plug': 'Plug 深度', 'extra': '额外参数', 'ogb_contact': '触摸 / 摩擦', 'map': '地图事件', 'lms': 'LMS distance', 'pcs': 'PCS distance', 'none': '未触发', 'unknown': '未知模式'}
        return mode_names.get(mode, mode)

    def get_activity_indicator(self, channel_info):
        """获取活动状态指示器。"""
        if channel_info['is_active']:
            return '🔴'
        if time.monotonic() - channel_info['last_active_time'] < 5:
            return '🟡'
        return '⚫'

    def _refresh_handler_status(self, shock_handlers):
        self.panel_displays = {}
        if not shock_handlers:
            return
        for handler in shock_handlers:
            if not hasattr(handler, 'get_mode_info'):
                continue
            mode_info = handler.get_mode_info()
            handler_settings = getattr(handler, 'SETTINGS', None)
            if isinstance(handler_settings, dict):
                self.waveform_names = handler_settings.get('_waveform_names', self.waveform_names)
            (kind, channel) = (mode_info.get('device_kind', 'coyote'), mode_info['channel'])
            panel = mode_info.get('panel_display')
            if kind == 'coyote' and isinstance(panel, dict):
                self.panel_displays[channel] = panel
            if 'waveform_playback' in mode_info or 'waveform' in mode_info:
                playback = mode_info.get('waveform_playback', {})
                self.channel_waveforms[kind][channel] = playback.get('id') or '' if playback.get('mode') == 'playlist' else mode_info.get('waveform', '')
            self.channel_enabled[mode_info.get('device_kind', 'coyote')][mode_info['channel']] = getattr(handler, 'enabled', True)
            self.update_channel_mode(mode_info['channel'], mode_info['mode'], mode_info['strength_percentage'], mode_info['is_active'], device_kind=mode_info.get('device_kind', 'coyote'))

    @staticmethod
    def _device_states(connections, device_states=None):
        """优先使用实际输出路由的快照；兼容旧连接调用。"""
        if device_states is not None:
            return tuple(device_states)
        states = []
        for conn in connections:
            ready = getattr(conn, 'is_device_ready', None)
            if ready is not None and (not ready()) or not getattr(conn, 'bound', True):
                continue
            getter = getattr(conn, 'get_device_states', None)
            if getter is not None:
                states.extend(getter())
            else:
                states.append({'slot_id': getattr(conn, 'uuid', ''), 'device_kind': 'coyote', 'strength': getattr(conn, 'strength', {}), 'upper_strength': {channel: conn.get_upper_strength(channel) for channel in ('A', 'B')}})
        return tuple(states)

    def _waveform_name(self, kind, channel, control, output):
        key = self.channel_waveforms[kind][channel]
        if output > 0:
            if control.get('waveform'):
                key = control['waveform']
            elif control.get('source_type') == 'map':
                key = '地图波形' if control.get('parameter') == '地图波形' else '纯粹'
        name = self.waveform_names.get(kind, {}).get(key, '' if key.startswith('custom:') else key)
        return ''.join((char for char in ' '.join(name.split()) if char.isprintable()))

    def _current_panel(self):
        if not self.settings.get('show_panel_buttons', False):
            return
        for panel in self.panel_displays.values():
            selected = self.panel_displays.get(panel.get('channel'))
            if selected and selected.get('visible'):
                return selected

    @staticmethod
    def _text_width(text):
        return sum((2 if char == '…' or unicodedata.east_asian_width(char) in ('W', 'F') else 1 for char in text))

    @classmethod
    def _panel_cell(cls, text, width):
        if cls._text_width(text) > width:
            (clipped, used) = ('', 0)
            for char in text:
                size = cls._text_width(char)
                if used + size > width - cls._text_width('…'):
                    break
                (clipped, used) = (clipped + char, used + size)
            text = clipped + '…'
        padding = width - cls._text_width(text)
        return text + '\u3000' * (padding // 2) + ' ' * (padding % 2)

    def _panel_grid(self, panel, budget, *, minimal=False):
        actions = {'none': '无', 'increase': '加大', 'decrease': '减小', 'reset': '归零', 'fire': '开火', 'chatbox': '聊天', 'toggle': '启停'}
        labels = []
        bindings = panel.get('bindings', [])
        for index in range(15):
            binding = bindings[index] if index < len(bindings) else {}
            if binding.get('action') == 'waveform':
                key = binding.get('waveform', '')
                text = self.waveform_names.get('coyote', {}).get(key, '' if key.startswith('custom:') else key) or '无'
            else:
                text = actions.get(binding.get('action', 'none'), '无')
            text = ' '.join(text.replace('|', ' ').replace('｜', ' ').split())
            labels.append(''.join((char for char in text if char.isprintable())) or '无')
        widths = [4 if minimal else max(4, min(6, max((self._text_width(labels[row * 5 + col]) for row in range(3))))) for col in range(5)]
        header = '面板 ' + ('A/B' if panel.get('sync') else panel['channel'])
        if not panel.get('enabled'):
            header += '（关）'

        def render():
            return '\n'.join([header] + ['｜'.join((self._panel_cell(labels[row * 5 + col], widths[col]) for col in range(5))).rstrip() for row in range(3)])
        result = render()
        while len(result) > budget and max(widths) > 4:
            col = max(range(5), key=lambda index: widths[index])
            widths[col] -= 1
            result = render()
        if len(result) <= budget:
            return result
        return ''

    def _format_limits(self, states, *, char_limit=CHATBOX_MAX_CHARACTERS, line_limit=CHATBOX_MAX_LINES):
        import math
        show_strength = self.settings.get('show_strength_animation', True)
        show_limits = self.settings.get('show_channel_limits', True)
        show_waveform = self.settings.get('show_waveform_name', False)
        show_idle = self.settings.get('show_when_idle', False)
        if not show_strength and (not show_limits) and (not show_waveform):
            return ''
        counts = {kind: sum((s['device_kind'] == kind for s in states)) for kind in ('coyote', 'opossum')}
        indexes = dict.fromkeys(counts, 0)
        lines = []
        for state in states:
            kind = state['device_kind']
            indexes[kind] += 1
            label = '负鼠' if kind == 'opossum' else '郊狼'
            if counts[kind] > 1:
                label += str(indexes[kind])
            for channel in ('A', 'B'):
                if not self.channel_enabled[kind][channel]:
                    pass
            continue
            ready = state.get('channel_output_ready', {}).get(channel)
            if ready is False:
                if not show_idle:
                    pass
            continue
            cap = state['upper_strength'].get(channel, 0)
            control = {}
            if 'control' in state:
                control = state['control'].get(channel, {})
                output = control.get('output', 0)
                cap = control.get('cap', cap)
            else:
                output = self.channel_modes[kind][channel]['strength_percentage'] * cap
            if math.isfinite(output):
                pass
            if math.isfinite(cap):
                pass
            if not cap < 0:
                pass
            if not show_idle:
                if not output <= 0:
                    pass
                if cap <= 0:
                    pass
            continue
            output = max(0, output) if ready is not False else 0
            filled = min(BAR_CELLS, max(0, math.ceil(output / cap * BAR_CELLS))) if cap > 0 else 0
            parts = [f'{label} {channel}']
            if show_strength:
                bar = BAR_FILLED * filled + BAR_EMPTY * (BAR_CELLS - filled)
                parts.append(f'[{bar}]')
            if show_limits:
                parts.append(f'{cap:g}')
            if show_waveform:
                name = self._waveform_name(kind, channel, control, output)
                available = char_limit - sum(map(len, lines)) - len(lines) - len(' '.join(parts)) - 1
                if name and available > 0:
                    parts.append(name if len(name) <= available else name[:max(0, available - 1)] + '…')
            if len(parts) == 1:
                continue
            line = ' '.join(parts)
            if len(lines) >= line_limit or sum(map(len, lines)) + len(lines) + len(line) > char_limit:
                return '\n'.join(lines)
            lines.append(line)
            continue
            continue
        return '\n'.join(lines)

    def format_device_status(self, connections, shock_handlers=None, *, device_states=None):
        self._refresh_handler_status(shock_handlers)
        states = self._device_states(connections, device_states)
        panel = self._current_panel()
        if panel is None:
            return self._format_limits(states)
        minimum = self._panel_grid(panel, CHATBOX_MAX_CHARACTERS, minimal=True)
        strength = self._format_limits(states, char_limit=CHATBOX_MAX_CHARACTERS - len(minimum) - 1, line_limit=CHATBOX_MAX_LINES - 4)
        grid = self._panel_grid(panel, CHATBOX_MAX_CHARACTERS - len(strength) - bool(strength))
        return '\n'.join((part for part in (strength, grid) if part))

    def format_detailed_status(self, connections, shock_handlers=None, *, device_states=None):
        return self.format_device_status(connections, shock_handlers, device_states=device_states)

    async def update_chatbox(self, connections, shock_handlers=None, detailed=False, *, device_states=None):
        """按配置的间隔更新 Chatbox。"""
        if not self.enabled or self.osc_client is None:
            return
        states = self._device_states(connections, device_states)
        device_keys = tuple(((state['device_kind'], state.get('slot_id', '')) for state in states))
        status_text = self.format_detailed_status((), shock_handlers, device_states=states) if detailed else self.format_device_status((), shock_handlers, device_states=states)
        current_time = time.monotonic()
        if not status_text:
            if not self.last_status_text:
                return
        elif self.last_status_text and device_keys == self.last_device_keys and (current_time - self.last_update_time < self.update_interval):
            return
        if status_text == self.last_status_text and current_time - self.last_update_time < 10.0:
            return
        try:
            self.osc_client.send_message('/chatbox/input', [status_text, True, False])
            self.last_update_time = current_time
            self.last_status_text = status_text
            self.last_device_keys = device_keys
            logger.debug(f'Chatbox更新: {status_text}')
        except Exception as exc:
            logger.warning(f'Chatbox更新失败: {exc}')
            return

    def send_custom_message(self, message):
        """发送自定义消息到 Chatbox。"""
        if not self.enabled or self.osc_client is None:
            return
        try:
            text = str(message)
            self.osc_client.send_message('/chatbox/input', [text, True, False])
            self.last_status_text = text
            logger.debug(f'Chatbox自定义消息: {message}')
        except Exception as exc:
            logger.warning(f'Chatbox自定义消息发送失败: {exc}')
            return

    def cleanup(self, notify=True):
        """清理 Chatbox 状态。"""
        if not self.enabled or self.osc_client is None:
            return
        try:
            try:
                if notify and self.last_status_text:
                    self.send_custom_message('')
                if notify and self.settings.get('set_avatar_parameter', True):
                    self.osc_client.send_message('/avatar/parameters/ChatboxEnable', 0.0)
                logger.info('Chatbox功能已清理')
            except Exception as exc:
                logger.warning(f'Chatbox清理失败: {exc}')
        finally:
            osc_socket = getattr(self.osc_client, '_sock', None)
            if osc_socket is not None:
                osc_socket.close()
            self.osc_client = None
