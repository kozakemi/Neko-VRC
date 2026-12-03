'''Per-channel playlist clock. Selection never creates an intensity input.'''

import math
import random
DEFAULT_PLAYBACK = {'mode': 'fixed', 'order': 'sequential', 'items': [], 'initialized': False, 'duration_seconds': 30}

def validate_playback(value):
    if not isinstance(value, dict):
        raise ValueError('波形播放设置无效。')
    mode, order, items = value.get('mode', 'fixed'), value.get('order', 'sequential'), value.get('items', [])
    if mode not in ('fixed', 'playlist') or order not in ('sequential', 'random') or not isinstance(items, list) or len(items) > 2000:
        raise ValueError('波形播放模式或列表无效。')
    result, seen, legacy_duration = [], set(), None
    for item in items:
        if not isinstance(item, dict):
            raise ValueError('波形播放项无效。')
        key = item.get('id')
        if not isinstance(key, str) or not key or len(key) > 200 or key in seen:
            raise ValueError('波形播放项缺少名称或存在重复。')
        if 'seconds' in item:
            seconds = item['seconds']
            if type(seconds) in (int, float) and math.isfinite(seconds):
                if 10 <= seconds <= 300:
                    if seconds != int(seconds):
                        raise ValueError('旧波形时长应为 10 秒到 5 分钟的整数秒。')
        if legacy_duration is None:
            legacy_duration = int(item.get('seconds', 30))
        result.append({'id': key})
        seen.add(key)
    duration = value.get('duration_seconds', legacy_duration if legacy_duration is not None else 30)
    if type(duration) in (int, float):
        if math.isfinite(duration):
            if 10 <= duration <= 300:
                if duration != int(duration):
                    raise ValueError('统一波形时长应为 10 秒到 5 分钟的整数秒。')
    initialized = value.get('initialized', bool(result) or mode == 'playlist')
    if type(initialized) is not bool:
        raise ValueError('波形列表初始化状态无效。')
    return {'mode': mode, 'order': order, 'items': result, 'initialized': initialized, 'duration_seconds': int(duration)}

class WaveformPlayer:
    def __init__(self, rng=None):
        self.rng = rng or random.Random()
        self.config = validate_playback({})
        self.fixed = ''
        self.index = 0
        self.elapsed = 0.0
        self.serial = 0

    def configure(self, config, fixed):
        config = validate_playback(config)
        if self.config != config or self.fixed != fixed:
            old = self.current
            self.config, self.fixed = config, fixed
            self.index = next((i for i, item in enumerate(config['items']) if item['id'] == old), 0)
            self.elapsed = 0.0
            self.serial += 1

    @property
    def current(self):
        if self.config['mode'] == 'fixed':
            return self.fixed
        items = self.config['items']
        if items:
            return items[self.index]['id']

    def advance(self, dt, active):
        if not active or self.config['mode'] != 'playlist' or not self.config['items']:
            return
        self.elapsed += max(0, dt)
        while self.elapsed >= self.config['duration_seconds']:
            self.elapsed -= self.config['duration_seconds']
            count = len(self.config['items'])
            choices = [i for i in range(count) if i != self.index]
            self.index = self.rng.choice(choices) if self.config['order'] == 'random' and choices else (self.index + 1) % count
            self.serial += 1

    def play_now(self, key):
        if self.config['mode'] != 'playlist':
            raise ValueError('请先切换为播放列表模式。')
        index = next((i for i, item in enumerate(self.config['items']) if item['id'] == key), None)
        if index is None:
            raise ValueError('该波形不在当前通道播放列表中。')
        self.index, self.elapsed = index, 0.0
        self.serial += 1

    def snapshot(self):
        return {'mode': self.config['mode'], 'order': self.config['order'], 'id': self.current, 'elapsed': round(self.elapsed, 1), 'index': self.index, 'duration_seconds': self.config['duration_seconds']}


