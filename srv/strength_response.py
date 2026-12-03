'''Default motion gain and monotone time response, independent of transport.'''

import math
from collections import deque
from statistics import median
DEFAULT_RESPONSE = dict(rise_time=0.3, fall_time=0.3, boost_percent=10.0, frequency_start=1.0, frequency_full=2.0, stroke_start=0.1, stroke_full=0.4)

def validate_response(values):
    result = {**DEFAULT_RESPONSE, **values} if isinstance(values, dict) else None
    if result is None:
        raise ValueError('动态响应设置无效。')
    for name, maximum in (('rise_time', 5), ('fall_time', 5), ('boost_percent', 100), ('frequency_start', 10), ('frequency_full', 10), ('stroke_start', 1), ('stroke_full', 1)):
        value = result[name]
        if type(value) not in (int, float) or not math.isfinite(value) or not 0 <= value <= maximum:
            raise ValueError(f'动态响应 {name} 无效。')
    if result['frequency_full'] <= result['frequency_start'] or result['stroke_full'] <= result['stroke_start']:
        raise ValueError('完整加成阈值必须高于起始阈值。')
    return result

def smooth_weight(value, low, high):
    x = min(1.0, max(0.0, (value - low) / (high - low)))
    return x * x * (3 - 2 * x)

class MotionTracker:
    def __init__(self):
        self.reset()

    def reset(self):
        self.key = None
        self.direction = 0
        self.anchor = self.extreme = 0.0
        self.extreme_time = self.sample_time = -math.inf
        self.turns = deque(maxlen=5)

    def observe(self, key, depth, now, settings):
        if key != self.key:
            self.reset()
            self.key = key
            self.anchor = self.extreme = depth
            self.extreme_time = now
        if now - self.sample_time < 0.02:
            return
        self.sample_time = now
        threshold = max(0.02, settings['stroke_start'])
        if not self.direction:
            if abs(depth - self.anchor) >= threshold:
                self.direction = 1 if depth > self.anchor else -1
                self.extreme, self.extreme_time = depth, now
            return
        if (depth - self.extreme) * self.direction >= 0:
            self.extreme, self.extreme_time = depth, now
            return
        if (self.extreme - depth) * self.direction >= threshold:
            self.turns.append((self.extreme_time, self.extreme))
            self.direction *= -1
            self.extreme, self.extreme_time = depth, now

    def state(self, now, settings):
        if len(self.turns) < 5 or now - self.sample_time > 0.6 or now - self.turns[-1][0] > 1.5:
            return (0.0, 0.0, 1.0)
        turns = list(self.turns)
        periods = [turns[i][0] - turns[i - 2][0] for i in (2, 4)]
        if min(periods) < 0.08:
            return (0.0, 0.0, 1.0)
        frequency = 1 / median(periods)
        stroke = min((abs(turns[i][1] - turns[i - 1][1]) for i in range(1, 5)))
        weight = smooth_weight(frequency, settings['frequency_start'], settings['frequency_full'])
        weight *= smooth_weight(stroke, settings['stroke_start'], settings['stroke_full'])
        return frequency, stroke, 1 + settings['boost_percent'] / 100 * weight


class ResponseEnvelope:
    def __init__(self):
        self.value = 0.0

    def step(self, target, dt, settings, cap):
        target = min(cap, max(0.0, target))
        self.value = min(cap, max(0.0, self.value))
        duration = settings['rise_time'] if target > self.value else settings['fall_time']
        alpha = 1.0 if duration == 0 else -math.expm1(-math.log(10) * max(0.0, dt) / duration)
        self.value += (target - self.value) * alpha
        if abs(target - self.value) < 0.01:
            self.value = target
        return self.value


