"""Bounded, nonblocking output diagnostics; JSON encoding and disk IO run off-loop."""

import atexit
from datetime import datetime, timezone
import json
import logging
from logging.handlers import RotatingFileHandler
from pathlib import Path
import platform
import queue
import threading
import time
import uuid
from itertools import islice


def _snapshot(value, depth=0, budget=None):
    """Freeze bounded payloads; never retain mutable device state or large frames."""
    if budget is None:
        budget = [128, 8192]
    if budget[0] <= 0 or budget[1] <= 0:
        return '[payload limit]'
    budget[0] -= 1
    if value is None or isinstance(value, (bool, int, float)):
        return value
    if isinstance(value, str):
        length = min(1024, budget[1])
        budget[1] -= min(len(value), length)
        return value if len(value) <= length else value[:length] + '...[truncated]'
    if depth >= 6:
        return '[depth limit]'
    if isinstance(value, dict):
        result = {}
        for k, v in islice(value.items(), 24):
            if budget[0] <= 0 or budget[1] <= 0:
                result['_truncated'] = True
                break
            result[str(k)[:128]] = _snapshot(v, depth + 1, budget)
        if len(value) > 24:
            result['_omitted_fields'] = len(value) - 24
        return result
    if isinstance(value, (list, tuple, set)):
        result = []
        for v in islice(value, 16):
            if budget[0] <= 0 or budget[1] <= 0:
                result.append('[payload limit]')
                break
            result.append(_snapshot(v, depth + 1, budget))
        if len(value) > 16:
            result.append({'omitted_items': len(value) - 16})
        return result
    return str(value)[:1024]


class OutputTrace:
    def __init__(self, path, *, capacity=2048, max_bytes=8 * 1024 * 1024, backups=4):
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self.session = uuid.uuid4().hex[:12]
        self._queue = queue.Queue(maxsize=capacity)
        self._lock = threading.Lock()
        self._stop = threading.Event()
        self._samples = {}
        self._sequence = 0
        self.dropped = 0
        self.write_errors = 0
        self.capture_errors = 0
        self._handler = RotatingFileHandler(self.path, maxBytes=max_bytes,
                                           backupCount=backups, encoding='utf-8')
        self._handler.setFormatter(logging.Formatter('%(message)s'))
        self._thread = threading.Thread(target=self._run, name='output-trace', daemon=True)
        self._thread.start()
        self.record('session.start', python=platform.python_version(),
                    platform=platform.platform(), capacity=capacity,
                    max_bytes=max_bytes, backups=backups, schema=1)

    def record(self, event, *, key='', interval=0, change=None, **fields):
        if self._stop.is_set():
            return
        now = time.monotonic()
        with self._lock:
            if self._stop.is_set():
                return
            sample_key = (event, key)
            previous = self._samples.get(sample_key)
            if interval and previous and now - previous[0] < interval and change == previous[1]:
                self._samples[sample_key] = (previous[0], change, previous[2] + 1)
                return
            suppressed = previous[2] if previous else 0
            if interval:
                if len(self._samples) >= 1024 and sample_key not in self._samples:
                    self._samples.pop(next(iter(self._samples)))
                self._samples[sample_key] = (now, change, 0)
            self._sequence += 1
            item = {'event': event, 'session': self.session, 'seq': self._sequence,
                    'unix_ns': time.time_ns(), 'mono_ns': time.monotonic_ns(),
                    'sampled_out': suppressed, 'data': _snapshot(fields)}
            try:
                self._queue.put_nowait(item)
            except queue.Full:
                self.dropped += 1

    def _write(self, item):
        try:
            item['utc'] = datetime.fromtimestamp(item['unix_ns'] / 1e9, timezone.utc).isoformat()
            message = json.dumps(item, ensure_ascii=False, separators=(',', ':'))
            # Call emit through our own error handling (logging's default can
            # print repeated stack traces). Failure must not affect output.
            if self._handler.shouldRollover(logging.makeLogRecord({'msg': message})):
                self._handler.doRollover()
            if self._handler.stream is None:
                self._handler.stream = self._handler._open()
            self._handler.stream.write(message + '\n')
            self._handler.flush()
        except Exception:
            self.write_errors += 1

    def _run(self):
        last_report = time.monotonic()
        while not self._stop.is_set() or not self._queue.empty():
            try:
                item = self._queue.get(timeout=0.2)
            except queue.Empty:
                item = None
            if item is not None:
                self._write(item)
                self._queue.task_done()
            now = time.monotonic()
            if now - last_report >= 5:
                self._health()
                last_report = now
        self._health()
        self._write({'event': 'session.end', 'session': self.session,
                     'unix_ns': time.time_ns(), 'mono_ns': time.monotonic_ns(), 'data': {}})
        self._handler.close()

    def _health(self):
        with self._lock:
            fields = {'dropped_total': self.dropped, 'write_errors_total': self.write_errors,
                      'capture_errors_total': self.capture_errors,
                      'queue_depth': self._queue.qsize(),
                      'sampled_out_pending': sum(v[2] for v in self._samples.values())}
        self._write({'event': 'trace.health', 'session': self.session,
                     'unix_ns': time.time_ns(), 'mono_ns': time.monotonic_ns(), 'data': fields})

    def close(self):
        with self._lock:
            self._stop.set()
        self._thread.join(timeout=5)


_recorder = None


def configure_output_trace(directory):
    global _recorder
    close_output_trace()
    _recorder = OutputTrace(Path(directory) / 'output-trace.jsonl')
    return _recorder.path


def output_trace(event, **fields):
    recorder = _recorder
    if recorder is not None:
        try:
            recorder.record(event, **fields)
        except Exception:
            # A diagnostic probe must never interrupt a device control path.
            recorder.capture_errors += 1


def trace_status():
    recorder = _recorder
    return {'path': str(recorder.path), 'dropped': recorder.dropped,
            'write_errors': recorder.write_errors,
            'capture_errors': recorder.capture_errors} if recorder else None


def close_output_trace():
    global _recorder
    recorder, _recorder = _recorder, None
    if recorder:
        recorder.close()


atexit.register(close_output_trace)
