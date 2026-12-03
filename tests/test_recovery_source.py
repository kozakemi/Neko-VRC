import asyncio
import copy
import json
from pathlib import Path
import sys
import tempfile
import time
import unittest
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

import neko_recovery_patch as fixes
fixes.install()
import srv
from srv.connector.bluetooth import BLEHost
from srv.connector.coyotev4ws import DGV4Connection
from srv.connector.ble_protocol import ZERO_FRAME, coyote_packet
from srv.output_trace import configure_output_trace, close_output_trace

ACTIVE = '0A0A0A0A64646464'


def settings(cap=60):
    return {'ws': {'master_uuid': 'test'}, 'dglab3': {
        kind: {f'channel_{c}': {'strength_limit': cap} for c in ('a', 'b')}
        for kind in ('coyote', 'opossum')}}


class BLETests(unittest.IsolatedAsyncioTestCase):
    def host(self, model='coyote3', cap=60):
        host = BLEHost('opossum' if model == 'opossum' else 'coyote', model, 'mock-host', settings(cap))
        host._write = AsyncMock()
        return host

    async def test_proves_original_nonzero_decrease_bug(self):
        host = self.host()
        host.commanded = {'A': 60, 'B': 60}
        host._coyote_pending = (1, time.monotonic())
        original = fixes._originals[(BLEHost, '_write_output')]
        await original(host, ACTIVE, ACTIVE, {'A': 20, 'B': 20})
        # Reproduce the published EXE behavior before the patch.
        self.assertEqual(host.commanded, {'A': 60, 'B': 60})
        self.assertEqual(host._write.await_args.args[0], coyote_packet(ACTIVE, ACTIVE, 60, 60, 0, False))

    async def test_nonzero_decrease_bypasses_pending_sequence(self):
        host = self.host()
        host.commanded = {'A': 60, 'B': 60}
        host._coyote_pending = (1, time.monotonic())
        await host._write_output(ACTIVE, ACTIVE, {'A': 20, 'B': 20})
        self.assertEqual(host.commanded, {'A': 20, 'B': 20})
        self.assertEqual(host._write.await_args.args[0], coyote_packet(ACTIVE, ACTIVE, 20, 20, 1, True))

    async def test_stale_target_is_clamped_to_current_effective_cap(self):
        host = self.host(cap=20)
        host.commanded = {'A': 60, 'B': 60}
        host._coyote_pending = (1, time.monotonic())
        await host._write_output(ACTIVE, ACTIVE, {'A': 60, 'B': 60})
        self.assertEqual(host.commanded, {'A': 20, 'B': 20})

    async def test_live_apply_settings_reduces_pending_output_immediately(self):
        host = self.host()
        host.connected = True
        host.frames = {c: (ACTIVE, time.monotonic()) for c in ('A', 'B')}
        host.commanded = {'A': 60, 'B': 60}
        host._coyote_pending = (1, time.monotonic())
        await host.apply_settings(settings(20))
        self.assertEqual(host.commanded, {'A': 20, 'B': 20})

    async def test_increase_still_waits_for_ack(self):
        host = self.host()
        host.commanded = {'A': 20, 'B': 20}
        host._coyote_pending = (1, time.monotonic())
        await host._write_output(ACTIVE, ACTIVE, {'A': 60, 'B': 60})
        self.assertEqual(host.commanded, {'A': 20, 'B': 20})
        self.assertEqual(host._write.await_args.args[0], coyote_packet(ACTIVE, ACTIVE, 20, 20, 0, False))

    async def test_dynamic_cap_above_base_is_preserved(self):
        host = self.host(cap=30)
        host.set_control_cap('A', 45)
        await host._write_output(ACTIVE, ACTIVE, {'A': 45, 'B': 30})
        self.assertEqual(host.commanded, {'A': 45, 'B': 30})

    async def test_zero_bypasses_pending(self):
        host = self.host()
        host.commanded = {'A': 60, 'B': 60}
        host._coyote_pending = (1, time.monotonic())
        await host._write_output(ZERO_FRAME, ZERO_FRAME, {'A': 0, 'B': 0}, force=True)
        self.assertEqual(host.commanded, {'A': 0, 'B': 0})

    async def test_write_failure_does_not_claim_new_commanded_target(self):
        host = self.host()
        host.commanded = {'A': 60, 'B': 60}
        host._coyote_pending = (1, time.monotonic())
        host._write.side_effect = OSError('mock disconnect')
        with self.assertRaises(OSError):
            await host._write_output(ACTIVE, ACTIVE, {'A': 20, 'B': 20})
        self.assertEqual(host.commanded, {'A': 60, 'B': 60})

    async def test_other_protocol_packets_match_original_when_within_cap(self):
        for model in ('coyote3', 'coyote2', 'opossum'):
            with self.subTest(model=model):
                baseline = self.host(model)
                patched = self.host(model)
                original = fixes._originals[(BLEHost, '_write_output')]
                await original(baseline, ACTIVE, ACTIVE, {'A': 20, 'B': 30})
                await patched._write_output(ACTIVE, ACTIVE, {'A': 20, 'B': 30})
                self.assertEqual(baseline._write.await_args_list, patched._write.await_args_list)


class AppTests(unittest.IsolatedAsyncioTestCase):
    def connection(self):
        c = DGV4Connection(SimpleNamespace(send=AsyncMock()), settings(30))
        self.addCleanup(srv.remove_ws_connection, c)
        return c

    async def event(self, c, event, **data):
        await c._handle_message(json.dumps({'type': 'message', 'data': {'t': 'ev', 'ev': event, **data}}))

    def ops(self, c):
        frames = [json.loads(call.args[0])['data'] for call in c.ws_conn.send.await_args_list]
        return [f['data'] for f in frames if f.get('m') == 'device.op']

    async def test_repeated_stale_feedback_does_not_duplicate_increase(self):
        c = self.connection()
        device = {'slotId': 'mock-slot', 'type': 'COYOTE_030', 'props': {'intensityA': 0, 'intensityB': 0}}
        await self.event(c, 'devices.snapshot', devices=[device])
        await c.send_wave('A', json.dumps([ACTIVE]), 'coyote', slot_id='mock-slot', valid_until=time.monotonic() + 10)
        for _ in range(4):
            await self.event(c, 'slots.patch', slots=[{'slotId': 'mock-slot', 'props': {'intensityA': 0}}])
            await c.send_wave('A', json.dumps([ACTIVE]), 'coyote', slot_id='mock-slot', valid_until=time.monotonic() + 10)
        positive_a = [op for op in self.ops(c) if op['c'] == 0 and op['t'] == 3 and op['v'] > 0]
        self.assertEqual(len(positive_a), 1)
        self.assertEqual(positive_a[0]['v'], 30)

    async def test_expired_send_validity_does_not_send_positive_output(self):
        c = self.connection()
        await self.event(c, 'devices.snapshot', devices=[{'slotId': 'mock-slot', 'type': 'COYOTE_030', 'props': {}}])
        c.ws_conn.send.reset_mock()
        await c.set_strength('A', value=30, slot_id='mock-slot', valid=lambda: False)
        c.ws_conn.send.assert_not_awaited()

    async def test_requests_feedback_and_response_are_correlated_in_trace(self):
        with tempfile.TemporaryDirectory() as temp:
            path = configure_output_trace(temp)
            try:
                c = self.connection()
                await self.event(c, 'devices.snapshot', devices=[{'slotId': 'mock-slot', 'type': 'COYOTE_030', 'props': {}}])
                await c.set_strength('A', value=30, slot_id='mock-slot')
                request = next(json.loads(call.args[0])['data'] for call in c.ws_conn.send.await_args_list
                               if json.loads(call.args[0])['data'].get('m') == 'device.op')
                c._handle_data({'t': 'resp', 'reqId': request['reqId'], 'ok': False, 'error': 'mock protection'})
                await self.event(c, 'slots.patch', slots=[{'slotId': 'mock-slot', 'props': {'intensityA': 40},
                    'slotState': {'channelA': {'protected': True}}}])
            finally:
                close_output_trace()
            rows = [json.loads(line) for line in path.read_text().splitlines()]
        response = next(r['data'] for r in rows if r['event'] == 'app.response')
        self.assertEqual(response['operation'], request['data'])
        above = [r['data'] for r in rows if r['event'] == 'app.channel_feedback' and r['data']['reported'] == 40]
        self.assertTrue(above[-1]['over_limit'])
        self.assertTrue(above[-1]['channel_state']['protected'])


class LifecycleTests(unittest.TestCase):
    def test_real_backend_initializes_trace_next_to_isolated_profile_log(self):
        from srv.desktop_backend import BackendAPI
        with tempfile.TemporaryDirectory() as temp:
            api = BackendAPI(config_dir=temp, launch_executable=ROOT / 'original-app/Neko-VRC.exe')
            try:
                state = api.state()
                trace = state['output_trace']
                self.assertEqual(Path(trace['path']).parent, Path(temp).resolve() / 'log')
                self.assertIn('channels', state['runtime'])
                self.assertEqual(trace['write_errors'], 0)
                path = Path(trace['path'])
            finally:
                api.close()
            rows = [json.loads(line) for line in path.read_text().splitlines()]
            self.assertTrue(any(r['event'] == 'config.initial' for r in rows))
            self.assertEqual(rows[-1]['event'], 'session.end')
            from loguru import logger
            logger.remove()  # Release process-wide file sinks before Windows deletes the profile.

    def test_install_is_idempotent_and_keeps_new_upstream_modules(self):
        original = BLEHost._write_output
        fixes.install()
        self.assertIs(BLEHost._write_output, original)
        import srv.channel_modulation
        import srv.depth_curve
        import srv.soundpad
        import srv.steamvr_launcher
        import srv.world_game_bridge
        self.assertTrue(callable(srv.depth_curve.map_depth_to_strength))


class V3Tests(unittest.IsolatedAsyncioTestCase):
    async def test_force_nonzero_cannot_bypass_effective_cap(self):
        from srv.connector.coyotev3ws import DGConnection
        c = DGConnection(SimpleNamespace(send=AsyncMock(), id='mock-v3'), SETTINGS=settings(30))
        c.strength_max = {'A': 200, 'B': 200}
        self.addCleanup(srv.remove_ws_connection, c)
        await c.set_strength('A', mode='2', value=200, force=True)
        self.assertEqual(c.strength['A'], 30)

    async def test_out_of_range_nonforce_input_remains_invalid(self):
        from srv.connector.coyotev3ws import DGConnection
        c = DGConnection(SimpleNamespace(send=AsyncMock(), id='mock-v3'), SETTINGS=settings(30))
        self.addCleanup(srv.remove_ws_connection, c)
        with self.assertRaises(ValueError):
            await c.set_strength('A', value=-1)


if __name__ == '__main__':
    unittest.main()
