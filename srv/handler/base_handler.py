import asyncio
import math
from loguru import logger

class BaseHandler:
    @staticmethod
    def param_sanitizer(param, *, clamp=True):
        if isinstance(param, (tuple, list)):
            if len(param) != 1:
                raise ValueError('OSC 参数必须且只能包含一个值。')
            param = param[0]
        if isinstance(param, bool):
            if param:
                param = 1
                return param
            param = 0
            return param
        if isinstance(param, float):
            if not math.isfinite(param):
                raise ValueError('OSC 参数必须是有限数值。')
            if clamp:
                param = min(max(param, 0.0), 1.0)
            return param
        if isinstance(param, int):
            if clamp:
                param = min(max(param, 0), 1)
            return param
        raise ValueError('错误的输入参数类型，仅支持 0~1 之间的 float、int 或 bool。')

    def osc_handler(self, address, *args):
        try:
            val = self.param_sanitizer(args)
        except ValueError as exc:
            logger.warning(f'忽略无效 OSC 参数 {address}: {exc}')
            return
        track_task = getattr(self, '_track_task', None)
        if callable(track_task):
            track_task(self._handler(val))
            return
        asyncio.create_task(self._handler(val))


