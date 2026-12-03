'''Crash-safe replacement shared by settings, waveform and SteamVR stores.'''

import os
import tempfile
from pathlib import Path
from threading import Lock
from contextlib import contextmanager
_publish_lock = Lock()

@contextmanager
def _staged_stream(path, **options):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(dir=path.parent, prefix=path.name + '.', suffix='.tmp', delete=False, **options) as stream:
            temporary = Path(stream.name)
            yield stream
            stream.flush()
            os.fsync(stream.fileno())
        with _publish_lock:
            os.replace(temporary, path)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)

def atomic_write_text(path, text, *, encoding='utf-8'):
    '''Retain text/newline behavior while sharing the atomic publication path.'''

    with _staged_stream(path, mode='w', encoding=encoding) as stream:
        stream.write(text)

def atomic_write_bytes(path, data):
    '''Restore exact original bytes, including BOM and newline conventions.'''

    with _staged_stream(path, mode='wb') as stream:
        stream.write(data)

