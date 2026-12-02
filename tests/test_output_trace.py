import json
from pathlib import Path
import tempfile
import threading
import unittest
from unittest.mock import patch

from srv.output_trace import OutputTrace
import srv.output_trace as tracing


class OutputTraceTests(unittest.TestCase):
    def test_probe_failure_cannot_interrupt_output(self):
        from unittest.mock import Mock
        recorder = Mock(capture_errors=0)
        recorder.record.side_effect = RuntimeError('diagnostic failure')
        with patch.object(tracing, '_recorder', recorder):
            tracing.output_trace('strength', target=30)
        self.assertEqual(recorder.capture_errors, 1)

    def make_trace(self, **kwargs):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        trace = OutputTrace(Path(directory.name) / 'output-trace.jsonl', **kwargs)
        self.addCleanup(trace.close)
        return trace

    def read(self, trace):
        trace.close()
        return [json.loads(line) for line in trace.path.read_text().splitlines()]

    def test_capture_is_immutable_and_state_changes_bypass_sampling(self):
        trace = self.make_trace()
        payload = {'A': 30}
        trace.record('feedback', interval=60, change=30, reported=payload)
        payload['A'] = 200
        for _ in range(10):
            trace.record('feedback', interval=60, change=30, reported=payload)
        trace.record('feedback', interval=60, change=0, reported={'A': 0})
        rows = [r for r in self.read(trace) if r['event'] == 'feedback']
        self.assertEqual(len(rows), 2)
        self.assertEqual(rows[0]['data']['reported']['A'], 30)
        self.assertEqual(rows[1]['data']['reported']['A'], 0)
        self.assertEqual(rows[1]['sampled_out'], 10)
        # Windows clock resolution can give consecutive events the same tick.
        self.assertLessEqual(rows[0]['mono_ns'], rows[1]['mono_ns'])
        self.assertLess(rows[0]['seq'], rows[1]['seq'])

    def test_slow_disk_drops_instead_of_waiting_and_reports_loss(self):
        entered, release = threading.Event(), threading.Event()
        original = OutputTrace._write
        def slow_write(trace, item):
            entered.set()
            release.wait(3)
            original(trace, item)
        with patch.object(OutputTrace, '_write', slow_write):
            trace = self.make_trace(capacity=2)
            self.assertTrue(entered.wait(1))
            try:
                for index in range(1000):
                    trace.record('strength', target=index)
                self.assertGreater(trace.dropped, 900)
                self.assertLessEqual(trace._queue.qsize(), 2)
            finally:
                release.set()
            rows = self.read(trace)
        health = [r for r in rows if r['event'] == 'trace.health'][-1]
        self.assertEqual(health['data']['dropped_total'], trace.dropped)
        self.assertEqual(rows[-1]['event'], 'session.end')

    def test_rotation_bounds_disk_and_keeps_valid_json(self):
        trace = self.make_trace(max_bytes=1600, backups=2)
        for index in range(50):
            trace.record('strength', target=index, detail='x' * 250)
        trace.close()
        files = list(trace.path.parent.glob('output-trace.jsonl*'))
        self.assertLessEqual(len(files), 3)
        self.assertGreater(len(files), 1)
        for file in files:
            self.assertLess(file.stat().st_size, 1600)
            for line in file.read_text().splitlines():
                self.assertIn('session', json.loads(line))

    def test_disk_failure_does_not_escape_into_producer(self):
        trace = self.make_trace()
        trace._queue.join()
        with patch.object(trace._handler, 'flush', side_effect=OSError('disk full')):
            trace.record('strength', target=30)
            trace._queue.join()
        self.assertGreater(trace.write_errors, 0)

    def test_payload_size_and_sampling_key_count_are_bounded(self):
        trace = self.make_trace(capacity=4096)
        for index in range(1050):
            trace.record('feedback', key=index, interval=60, data='x' * 2000)
        trace.record('large', data={str(i): ['x' * 10000] * 100 for i in range(100)})
        self.assertLessEqual(len(trace._samples), 1024)
        rows = self.read(trace)
        large = next(r for r in rows if r['event'] == 'large')
        self.assertLess(len(json.dumps(large)), 20000)


if __name__ == '__main__':
    unittest.main()
