"""Elapsed-output-time additions. Never sends a device command by itself."""
import copy
import random
DEFAULT_MODULATION = {'random': {'enabled': False, 'amount': [5, 10], 'interval': [30, 60], 'duration': [30, 60]}, 'increment': {'enabled': False, 'limit': 20, 'interval': [30, 60], 'restore': 60}}

def validate_modulation(value):
    if not isinstance(value, dict):
        raise ValueError('强度调节配置无效。')
    result = copy.deepcopy(DEFAULT_MODULATION)
    for (section, options) in result.items():
        supplied = value.get(section, {})
        if not isinstance(supplied, dict):
            raise ValueError('强度调节配置无效。')
        options.update(supplied)
        if type(options['enabled']) is not bool:
            raise ValueError('强度调节开关必须是布尔值。')
    for (section, field, minimum, maximum) in (('random', 'amount', 0, 50), ('random', 'interval', 1, 300), ('random', 'duration', 1, 60), ('increment', 'interval', 1, 600)):
        bounds = result[section][field]
        if not isinstance(bounds, (list, tuple)) or len(bounds) != 2 or any((type(v) is not int for v in bounds)) or (not minimum <= bounds[0] <= bounds[1] <= maximum):
            raise ValueError(f'{section}.{field} 区间无效。')
    for (field, minimum, maximum) in (('limit', 0, 50), ('restore', 1, 600)):
        number = result['increment'][field]
        if type(number) is not int or not minimum <= number <= maximum:
            raise ValueError(f'increment.{field} 无效。')
    return result

def maximum_addition(value):
    options = validate_modulation(value)
    if options['increment']['enabled']:
        return (options['random']['amount'][1] if options['random']['enabled'] else 0) + options['increment']['limit']
    return (options['random']['amount'][1] if options['random']['enabled'] else 0) + 0

class IntensityAdditions:

    def __init__(self, rng=None):
        self.rng = rng or random.Random()
        self.options = None
        self.last_time = None
        self.output_active = False
        self.random_remaining = self.rise_remaining = None
        self.burst = self.increment = 0
        self.idle_elapsed = 0.0

    def advance(self, now, options):
        if options != self.options:
            validated = validate_modulation(options)
            if self.options is None or validated['random'] != self.options['random']:
                (self.burst, self.random_remaining) = (0, None)
            if self.options is None or validated['increment'] != self.options['increment']:
                self.rise_remaining = None
            self.options = validated
        (rnd, inc) = (self.options['random'], self.options['increment'])
        elapsed = max(0.0, now - self.last_time) if self.last_time is not None else 0.0
        self.last_time = now
        active = min(elapsed, 0.35) if self.output_active else 0.0
        idle = elapsed - active
        if not rnd['enabled']:
            (self.burst, self.random_remaining) = (0, None)
        else:
            if self.random_remaining is None:
                self.random_remaining = self.rng.randint(*rnd['interval'])
            while active >= self.random_remaining - 1e-09:
                active -= self.random_remaining
                if self.burst:
                    self.burst = 0
                    self.random_remaining = self.rng.randint(*rnd['interval'])
                else:
                    self.burst = self.rng.randint(*rnd['amount'])
                    self.random_remaining = self.rng.randint(*rnd['duration'])
                    if self.burst == 0:
                        self.random_remaining += self.rng.randint(*rnd['interval'])
            self.random_remaining -= active
        if not inc['enabled']:
            (self.increment, self.idle_elapsed, self.rise_remaining) = (0, 0.0, None)
        else:
            self.increment = min(self.increment, inc['limit'])
            work = min(elapsed, 0.35) if self.output_active else 0.0
            if self.rise_remaining is None:
                self.rise_remaining = self.rng.randint(*inc['interval'])
            while self.increment < inc['limit'] and work >= self.rise_remaining - 1e-09:
                work -= self.rise_remaining
                self.increment += 1
                self.rise_remaining = self.rng.randint(*inc['interval'])
            if self.increment < inc['limit']:
                self.rise_remaining -= work
            self.idle_elapsed += idle if self.increment else 0.0
            decrease = min(self.increment, int((self.idle_elapsed + 1e-09) // inc['restore']))
            self.increment -= decrease
            self.idle_elapsed = self.idle_elapsed - decrease * inc['restore'] if self.increment else 0.0
        return self.burst + self.increment

class DepthSpeed:
    """OGB motion ratio: abs(delta normalized depth / seconds) / 5."""

    def __init__(self):
        self.samples = {}

    def sample(self, key, depth, now):
        previous = self.samples.get(key)
        speed = 0.0
        if previous:
            if 0 < now - previous[1] <= 0.5 and depth > 0:
                speed = min(1.0, abs(depth - previous[0]) / (now - previous[1]) / 5)
        self.samples[key] = (depth, now, speed)

    def level(self, key, now):
        sample = self.samples.get(key)
        return sample[2] if sample and 0 <= now - sample[1] <= 0.2 else 0.0
