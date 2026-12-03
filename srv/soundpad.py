"""SoundPad input state; no device I/O and no mutation of other sources.

Protocol reference: ccvrc/DG-LAB-VRCOSC, dglab_controller.py (BSD-3-Clause).
"""
import math
import re
PREFIX = '/avatar/parameters/SoundPad/'
PANEL_TOGGLE = PREFIX + 'Toggle'
PANEL_TOGGLE_ALIAS = '/avatar/parameters/VF*_SoundPad/Toggle'
PANEL_VISIBILITY_PATHS = (PANEL_TOGGLE, PANEL_TOGGLE_ALIAS)
PANEL_PATHS = tuple((PREFIX + field for field in ('Page', 'Volume', 'PanelControl'))) + tuple((PREFIX + f'Button/{number}' for number in range(1, 23))) + PANEL_VISIBILITY_PATHS
PANEL_WAVEFORMS = ('呼吸', '潮汐', '连击', '快速按捏', '按捏渐强', '心跳节奏', '压缩', '节奏步伐', '颗粒摩擦', '渐变弹跳', '波浪涟漪', '雨水冲刷', '变速敲击', '信号灯', '挑逗1', '挑逗2')
PANEL_ACTIONS = ('none', 'increase', 'decrease', 'reset', 'fire', 'toggle', 'chatbox', 'waveform')

def is_panel_visibility_parameter(address):
    return bool(re.fullmatch('/avatar/parameters/(?:VF\\d+_)?SoundPad/Toggle', address))

def validate_panel_buttons(value):
    """Sparse overrides, keyed by the actual OSC button number, not UI position."""
    if not isinstance(value, dict) or len(value) > 22:
        raise ValueError('面板按钮配置必须为字典，最多 22 项。')
    result = {}
    for (key, item) in value.items():
        if isinstance(key, str):
            if key not in {str(i) for i in range(1, 23)} or not isinstance(item, dict):
                raise ValueError('面板按钮编号必须为 1~22。')
        action = item.get('action')
        waveform = item.get('waveform', '')
        if action not in PANEL_ACTIONS or not isinstance(waveform, str) or len(waveform) > 200:
            raise ValueError('面板按钮作用或波形无效。')
        if action == 'waveform' and (not waveform.strip()):
            raise ValueError('请选择面板按钮使用的波形。')
        result[key] = {'action': action, 'waveform': waveform}
    return result

def default_panel_button(number, device_kind='coyote'):
    action = {2: 'reset', 3: 'decrease', 4: 'increase', 5: 'fire', 6: 'chatbox'}.get(number, 'none')
    if 7 <= number <= 22 and device_kind == 'coyote':
        return {'action': 'waveform', 'waveform': PANEL_WAVEFORMS[number - 7]}
    return {'action': action, 'waveform': ''}

class SoundPadInput:

    def __init__(self, channel, mapping=None, device_kind='coyote'):
        self.channel = channel
        self.device_kind = device_kind
        self.mapping = validate_panel_buttons(mapping or {})
        self._sync_channels = False
        self.page = 0
        self.fire_amount = 30
        self.remote_enabled = True
        self.visibility_paths = None
        self.visibility_values = {}
        self.reset()

    def reset(self, *, preserve_route=False):
        (page, amount) = (self.page, self.fire_amount)
        buttons = getattr(self, 'buttons', {})
        edges = getattr(self, 'last_edges', {})
        self.volumes = getattr(self, 'volumes', {'A': 30, 'B': 30}) if preserve_route else {'A': 30, 'B': 30}
        if not preserve_route:
            self.visibility_paths = None
            self.visibility_values = {}
        (self.page, self.fire_amount, self.remote_enabled) = (page, amount, True) if preserve_route else (0, 30, True)
        self.base = 0
        self.fire = False
        self.waveform = None
        self.buttons = buttons if preserve_route else {}
        self.last_edges = edges if preserve_route else {}
        self.mode_since = None
        self.mode_button = None
        self.fire_buttons = set()
        self.chatbox_since = None
        self.chatbox_button = None
        self.chatbox_requested = False
        self.parameter = ''

    @property
    def avatar_visible(self):
        paths = self.visibility_paths if self.visibility_paths is not None else set(self.visibility_values)
        if PANEL_TOGGLE in paths:
            return self.visibility_values.get(PANEL_TOGGLE, False)
        aliases = [path for path in paths if is_panel_visibility_parameter(path)]
        return len(aliases) == 1 and self.visibility_values.get(aliases[0], False)

    def set_avatar_parameters(self, paths):
        self.visibility_paths = None if paths is None else {path for path in paths if is_panel_visibility_parameter(path)}
        if self.visibility_paths is not None:
            self.visibility_values = {path: value for (path, value) in self.visibility_values.items() if path in self.visibility_paths}

    @property
    def input_channel(self):
        if self.page <= 1:
            return 'A'
        return 'B'

    @property
    def sync_channels(self):
        return self._sync_channels

    @sync_channels.setter
    def sync_channels(self, enabled):
        if enabled != self._sync_channels:
            self._sync_channels = enabled
            self.fire_amount = self.volumes[self.input_channel if enabled else self.channel]

    @property
    def selected(self):
        return self.sync_channels or self.channel == self.input_channel

    def tick(self, now):
        if self.chatbox_since is not None and now - self.chatbox_since >= 1:
            self.chatbox_requested = True
            self.chatbox_since = None
        if self.mode_since is not None and now - self.mode_since >= 1:
            self.remote_enabled = not self.remote_enabled
            self.mode_since = None
            if not self.remote_enabled:
                (self.base, self.fire) = (0, False)
                self.fire_buttons.clear()

    def strength(self, limit, now):
        self.tick(now)
        if self.remote_enabled:
            if self.fire:
                return min(limit, self.base + self.fire_amount)
            return min(limit, self.base + 0)
        return 0

    def receive(self, address, value, limit, now, *, query=False, active=True):
        visibility = is_panel_visibility_parameter(address)
        if type(value) not in (int, float, bool) or not math.isfinite(value) or (address not in PANEL_PATHS and (not visibility)):
            return False
        if visibility:
            if value in (0, 1):
                self.visibility_values[address] = bool(value)
            return False
        field = address[len(PREFIX):None]
        if field == 'Page':
            if not value != int(value):
                if 0 <= value:
                    if not value <= 255:
                        return False
                    self.page = int(value)
                    return True
                value
            return False
        if 0 <= value:
            if not value <= 1:
                return False
            if field == 'Volume':
                self.volumes[self.input_channel] = int(value * 100)
                if not self.selected:
                    return False
                self.fire_amount = int(value * 100)
                return True
            if field == 'PanelControl':
                return False
            number = int(field.split('/')[-1])
            pressed = bool(value)
            if query and pressed:
                return False
            before = self.buttons.get(number, False)
            self.buttons[number] = pressed
            if not pressed:
                self.fire_buttons.discard(number)
                self.fire = bool(self.fire_buttons)
                if number == self.mode_button:
                    self.mode_since = None
                if number == self.chatbox_button:
                    self.chatbox_since = None
                return True
            if before or not self.selected or (not active):
                return False
            binding = self.mapping.get(str(number), default_panel_button(number, self.device_kind))
            action = binding['action']
            if action == 'chatbox':
                (self.chatbox_since, self.chatbox_button) = (now, number)
                return True
            if action == 'toggle':
                self.mode_since = now
                self.mode_button = number
                return True
            if not self.remote_enabled:
                return False
            if now - self.last_edges.get(number, float('-inf')) < 0.1:
                return False
            self.last_edges[number] = now
            self.parameter = address
            if action == 'reset':
                (self.base, self.fire) = (0, False)
                self.fire_buttons.clear()
                return True
            if action == 'decrease':
                self.base = max(0, self.base - 5)
                return True
            if action == 'increase':
                self.base = min(limit, self.base + 5)
                return True
            if action == 'fire':
                self.fire_buttons.add(number)
                self.fire = True
                return True
            if action == 'waveform':
                self.waveform = binding['waveform']
            return True
        value
        return False
