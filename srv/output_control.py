'''Per-host output planning. This module performs no network or BLE writes.'''

import math

def advance_control(record, frame, ratio, gain, response, base, maximum, now, source_limit=None, addition=0):
    """Advance one envelope and return the bounded 100 ms output plan.

    The record owns its envelope. Host discovery and transport dispatch remain
    the router's responsibility; feedback never changes the depth input.
    """

    dt = max(0.0, min(0.2, now - record['time']))
    addition = addition if ratio > 0 and base > 0 else 0
    requested_cap = min(maximum, 200, round(base * gain) + addition)
    target_cap = min(requested_cap, source_limit) if source_limit is not None else requested_cap
    target = min(target_cap, ratio * min(target_cap, round(base * gain)) + addition)
    ceiling = min(maximum, 200, round(base * (1 + response['boost_percent'] / 100)) + addition)
    if base < record.get('base', base):
        ceiling = min(ceiling, requested_cap)
    response_ceiling = min(ceiling, source_limit) if source_limit is not None else ceiling
    values = [record['envelope'].step(target, dt / 4, response, response_ceiling) for _ in range(4)]
    cap = min(ceiling, max(requested_cap, math.ceil(max(values))))
    quantize = math.floor if source_limit is not None else round
    amplitude = bytes((quantize(value * output / cap) if cap else 0 for value, output in zip(bytes.fromhex(frame[8:]), values)))
    plan = dict(time=now, target=target, calculated=min(target_cap, ratio * min(base, maximum, target_cap) + addition), addition=addition, output=values[-1], cap=cap, gain=gain, base=base, frame=frame[:8] + amplitude.hex().upper())
    record.update(plan)
    return plan

