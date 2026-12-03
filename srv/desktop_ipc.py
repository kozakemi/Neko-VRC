'''Private IPC transport; independent of configuration and device services.'''

import json
import queue
import threading
import time
from loguru import logger
MAX_REQUEST_BYTES = 1048576

def validate_request(request):
    if not isinstance(request, dict) or type(request.get('id')) is not int or not isinstance(request.get('method'), str) or not request['method'] or request.get('data') is not None and not isinstance(request['data'], dict):
        raise ValueError('IPC 请求格式无效。')
    return request

def serve_stream(stream, api, heartbeat_timeout=60):
    """Serve one parent; EOF or a missing heartbeat disarms and closes it."""
    requests = queue.Queue(maxsize=32)
    input_closed = threading.Event()
    def read_loop():
        try:
            while True:
                line = stream.readline(MAX_REQUEST_BYTES + 1)
                if not line or len(line) > MAX_REQUEST_BYTES:
                    break
                requests.put(line, timeout=2)
        except (OSError, ValueError, queue.Full):
            pass
        finally:
            input_closed.set()
            try:
                requests.put(None, timeout=1)
            except queue.Full:
                pass
    threading.Thread(target=read_loop, daemon=True, name='wpf-pipe-read').start()
    last_request = time.monotonic()
    try:
        while True:
            try:
                line = requests.get(timeout=0.5)
            except queue.Empty:
                if input_closed.is_set() or time.monotonic() - last_request > heartbeat_timeout:
                    break
                continue
            if line is None:
                break
            last_request = time.monotonic()
            request = {}
            try:
                request = json.loads(line)
                request = validate_request(request)
                result = api.dispatch(request.get('method'), request.get('data'))
                response = {'id': request['id'], 'ok': True, 'data': result}
            except Exception as exc:
                logger.exception('前端操作失败')
                response = {'id': request.get('id') if isinstance(request, dict) else None, 'ok': False, 'error': str(exc)}
            stream.write((json.dumps(response, ensure_ascii=False, separators=(',', ':')) + '\n').encode('utf-8'))
            stream.flush()
            if response['ok'] and request.get('method') == 'shutdown':
                break
    finally:
        api.close()

class PipeStream:
    """Use Win32 pipe I/O, not CRT FileIO's disk-file update semantics."""

    def __init__(self, name):
        import _winapi
        self.api = _winapi
        self.handle = _winapi.CreateFile('\\\\.\\pipe\\' + name, _winapi.GENERIC_READ | _winapi.GENERIC_WRITE, 0, 0, _winapi.OPEN_EXISTING, _winapi.FILE_FLAG_OVERLAPPED, 0)
        self.buffer = bytearray()

    def _complete(self, overlapped, error):
        if error == self.api.ERROR_IO_PENDING:
            self.api.WaitForSingleObject(overlapped.event, self.api.INFINITE)
        transferred, error = overlapped.GetOverlappedResult(True)
        if error:
            raise OSError(error, '私有管道已断开。')
        return transferred

    def readline(self, limit):
        while b'\n' not in self.buffer and len(self.buffer) < limit:
            overlapped, error = self.api.ReadFile(self.handle, 65536, overlapped=True)
            self._complete(overlapped, error)
            data = overlapped.getbuffer()
            if not data:
                break
            self.buffer.extend(data)
        end = self.buffer.find(b'\n')
        length = min(end + 1 if end >= 0 else len(self.buffer), limit)
        line = bytes(self.buffer[:length])
        del self.buffer[:length]
        return line

    def write(self, data):
        while data:
            overlapped, error = self.api.WriteFile(self.handle, data, overlapped=True)
            written = self._complete(overlapped, error)
            if written <= 0:
                raise OSError('私有管道写入失败。')
            data = data[written:]

    def flush(self):
        pass

    def close(self):
        self.api.CloseHandle(self.handle)


def watch_stop_event(name, api, done):
    '''Emergency output stop must not queue behind scanning or IPC saves.'''

    import ctypes
    from ctypes import wintypes
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    kernel.OpenEventW.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.LPCWSTR]
    kernel.OpenEventW.restype = wintypes.HANDLE
    kernel.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]
    handle = kernel.OpenEventW(1048576, False, name)
    if not handle:
        logger.error('无法打开前端急停事件。')
        return
    try:
        while not done.is_set():
            if kernel.WaitForSingleObject(handle, 500) == 0:
                runtime = api.controller.runtime
                if runtime is not None:
                    try:
                        runtime.device_action('stop', timeout=10)
                    except Exception as exc:
                        logger.warning('急停归零未确认：{}', exc)
    finally:
        kernel.CloseHandle(handle)

