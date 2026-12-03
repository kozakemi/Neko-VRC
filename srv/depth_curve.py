'''Per-channel depth/strength envelope at six fixed percentage positions.'''

import math
LINEAR_DEPTH_CURVE = (0, 20, 40, 60, 80, 100)

def validate_depth_curve(values):
    if (not isinstance(values, (list, tuple)) or len(values) != 6):
        raise ValueError('深度强度曲线必须包含 6 个纵坐标。')
    if any(((type(value) not in (int, float) or (not (0 <= value <= 100)) or (not math.isfinite(value))) for value in values)):
        raise ValueError('深度强度曲线的纵坐标必须是 0~100 的有限数值。')
    return tuple(values)


def map_depth_to_strength(depth, values=LINEAR_DEPTH_CURVE):
    '''Interpolate linearly; an absent trigger stays off even with an edited y0.'''

    depth = float(depth)
    if not math.isfinite(depth) or depth <= 0:
        return 0.0
    position = min(depth, 1.0) * 5
    segment = min(int(position), 4)
    fraction = position - segment
    strength = (values[segment] * (1 - fraction) + values[segment + 1] * fraction) / 100
    return min(max(strength, 0.0), 1.0)

