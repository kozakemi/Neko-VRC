"""Process-local timing requests while device services are running."""
import ctypes
import sys
import threading
from loguru import logger
EXECUTION_SPEED = 1
IGNORE_TIMER_RESOLUTION = 4

class _PowerState(ctypes.Structure):
    _fields_ = [('Version', ctypes.c_uint32), ('ControlMask', ctypes.c_uint32), ('StateMask', ctypes.c_uint32)]

class _WindowsAPI:

    def __init__(self):
        kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        self._current = kernel.GetCurrentProcess
        (self._current.argtypes, self._current.restype) = ([], ctypes.c_void_p)
        signature = [ctypes.c_void_p, ctypes.c_int, ctypes.POINTER(_PowerState), ctypes.c_uint32]
        (self._get, self._set) = (kernel.GetProcessInformation, kernel.SetProcessInformation)
        for method in (self._get, self._set):
            (method.argtypes, method.restype) = (signature, ctypes.c_int)
        multimedia = ctypes.WinDLL('winmm', use_last_error=True)
        (self._begin, self._end) = (multimedia.timeBeginPeriod, multimedia.timeEndPeriod)
        for method in (self._begin, self._end):
            (method.argtypes, method.restype) = ([ctypes.c_uint], ctypes.c_uint)
        return None

    def get(self):
        state = _PowerState(1, 0, 0)
        if not self._get(self._current(), 4, ctypes.byref(state), ctypes.sizeof(state)):
            raise ctypes.WinError(ctypes.get_last_error())
        return (state.ControlMask, state.StateMask)

    def set(self, control, enabled):
        state = _PowerState(1, control, enabled)
        if not self._set(self._current(), 4, ctypes.byref(state), ctypes.sizeof(state)):
            raise ctypes.WinError(ctypes.get_last_error())

    def begin(self):
        return self._begin(1) == 0

    def end(self):
        return self._end(1) == 0

class ProcessTimingPolicy:

    def __init__(self, api_factory=None):
        self._factory = api_factory
        self._lock = threading.RLock()
        self._users = 0
        self._api = None
        self._saved = None
        self._timer = False

    def __enter__(self):
        with self._lock:
            self._users += 1
            if self._users != 1 or (self._factory is None and sys.platform != 'win32'):
                return self
            try:
                self._api = (self._factory or _WindowsAPI)()
                saved = self._api.get()
                flags = EXECUTION_SPEED | IGNORE_TIMER_RESOLUTION
                try:
                    self._api.set(saved[0] | flags, saved[1] & ~flags)
                except OSError:
                    flags = EXECUTION_SPEED
                    self._api.set(saved[0] | flags, saved[1] & ~flags)
                self._saved = saved
                logger.info('后台时序保障：已禁用本进程执行速度节流，策略掩码 {}。', flags)
            except (OSError, AttributeError) as exc:
                logger.warning('Windows 后台调度策略不可用，继续运行：{}', exc)
            if self._api is not None:
                try:
                    self._timer = self._api.begin()
                    if self._timer:
                        logger.info('后台时序保障：服务期间请求 1ms 定时器精度。')
                except (OSError, AttributeError) as exc:
                    logger.warning('Windows 定时器精度请求不可用：{}', exc)
            else:
                return self
            return self
        return self

    def __exit__(self, *_error):
        with self._lock:
            self._users -= 1
            if self._users:
                return
            try:
                try:
                    if self._timer and (not self._api.end()):
                        logger.warning('Windows 定时器精度请求释放失败。')
                except (OSError, AttributeError) as exc:
                    logger.warning('Windows 定时器精度请求释放失败：{}', exc)
            finally:
                try:
                    if self._saved is not None:
                        self._api.set(*self._saved)
                except (OSError, AttributeError) as exc:
                    logger.warning('Windows 后台调度策略恢复失败：{}', exc)
                (self._saved, self._api, self._timer) = (None, None, False)
            return
service_timing = ProcessTimingPolicy()
