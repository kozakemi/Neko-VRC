"""Windows CI only: exercise the rebuilt launch provider's real virtual interface."""
import configparser
import ctypes
import io
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time

if os.name != 'nt' or os.environ.get('GITHUB_ACTIONS') != 'true':
    raise SystemExit('This test requires a Windows runner')

library = ctypes.CDLL(str(Path(sys.argv[1]).resolve()))
factory = library.HmdDriverFactory
factory.argtypes = (ctypes.c_char_p, ctypes.POINTER(ctypes.c_int))
factory.restype = ctypes.c_void_p
error = ctypes.c_int()
assert not factory(b'unsupported-interface', ctypes.byref(error))
assert error.value != 0
provider = factory(b'IServerTrackedDeviceProvider_004', ctypes.byref(error))
assert provider
vtable = ctypes.cast(provider, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
init = ctypes.CFUNCTYPE(ctypes.c_int, ctypes.c_void_p, ctypes.c_void_p)(vtable[0])
cleanup = ctypes.CFUNCTYPE(None, ctypes.c_void_p)(vtable[1])
standby = ctypes.CFUNCTYPE(ctypes.c_bool, ctypes.c_void_p)(vtable[4])
# Get the same known folder as the provider, without changing a real user profile.
# This script is invoked only on the disposable GitHub Windows build runner.
path = Path(os.environ['APPDATA']) / 'Neko-VRC/steamvr/launch.ini'
previous = path.read_bytes() if path.exists() else None
path.parent.mkdir(parents=True, exist_ok=True)
try:
    with tempfile.TemporaryDirectory() as directory:
        marker = Path(directory) / 'launch-count.txt'
        code = f"from pathlib import Path; p=Path({str(marker)!r}); p.write_text(p.read_text()+'x' if p.exists() else 'x')"
        arguments = subprocess.list2cmdline(['-c', code])
        parser = configparser.ConfigParser(interpolation=None)
        parser['launch'] = dict(owner='Neko-VRC', enabled='0', executable=sys.executable, arguments=arguments)
        def write():
            stream = io.StringIO()
            parser.write(stream, space_around_delimiters=False)
            path.write_text(stream.getvalue(), encoding='utf-16')
        write()
        assert init(provider, None) == 0
        assert not standby(provider)
        time.sleep(.3)
        assert not marker.exists(), 'Disabled preference launched a process'
        cleanup(provider)
        parser['launch']['enabled'] = '1'
        write()
        assert init(provider, None) == 0
        assert init(provider, None) == 0
        deadline = time.monotonic() + 10
        while not marker.exists() and time.monotonic() < deadline:
            time.sleep(.05)
        assert marker.read_text() == 'x', 'Provider failed to launch exactly once'
        time.sleep(.3)
        assert marker.read_text() == 'x', 'Repeated Init launched a duplicate process'
        cleanup(provider)
finally:
    if previous is None:
        path.unlink(missing_ok=True)
    else:
        path.write_bytes(previous)
print('Native launch-provider ABI, disabled preference and one-shot launch passed')
