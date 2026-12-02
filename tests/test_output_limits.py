"""Regression cases for delayed App feedback and live BLE cap changes."""

import json
import tempfile
import unittest
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch

import srv
from srv.connector.bluetooth import BLEHost
from srv.connector.ble_protocol import ZERO_FRAME, coyote_limits
from srv.connector.coyotev4ws import DGV4Connection
from srv.output_trace import configure_output_trace, close_output_trace


ACTIVE = '0A0A0A0A64646464'


def settings(cap=30):
    return {
        'ws': {'master_uuid': 'test'},
        'dglab3': {kind: {f'channel_{c}': {'strength_limit': cap} for c in ('a', 'b')}
                   for kind in ('coyote', 'opossum')},
    }


class AppLimitTests(unittest.IsolatedAsyncioTestCase):
    async def test_trace_correlates_delta_request_and_above_cap_feedback(self):
        with tempfile.TemporaryDirectory() as root:
            path = configure_output_trace(root)
            try:
                connection = self.make_connection()
                await self.event(connection, 'devices.snapshot', devices=[self.device()])
                await self.event(connection, 'slots.patch', slots=[{
                    'slotId': 'test', 'props': {'intensityA': 40},
                    'slotState': {'channelA': {'protected': True}},
                }])
                request_id = next(iter(connection._pending_requests))
                connection._handle_data({'t': 'resp', 'reqId': request_id,
                                         'ok': False, 'error': 'channel-protected'})
            finally:
                close_output_trace()
            rows = [json.loads(line) for line in path.read_text().splitlines()]
        decisions = [r['data'] for r in rows if r['event'] == 'app.strength_decision']
        self.assertEqual(decisions[0]['delta'], 30)
        self.assertEqual(decisions[0]['upper'], 30)
        feedback = [r['data'] for r in rows if r['event'] == 'app.channel_feedback' and r['data']['reported'] == 40]
        self.assertTrue(feedback[0]['over_limit'])
        self.assertTrue(feedback[0]['channel_state']['protected'])
        response = next(r['data'] for r in rows if r['event'] == 'app.response')
        self.assertEqual(response['response']['reqId'], request_id)
        self.assertEqual(response['operation']['v'], 30)

    def make_connection(self):
        connection = DGV4Connection(SimpleNamespace(send=AsyncMock()), settings())
        self.addCleanup(srv.remove_ws_connection, connection)
        return connection

    async def event(self, connection, event, **data):
        await connection._handle_message(json.dumps({
            'type': 'message', 'data': {'t': 'ev', 'ev': event, **data},
        }))

    def device(self, **props):
        return {'slotId': 'test', 'type': 'COYOTE_030',
                'props': {'intensityA': 0, 'intensityB': 0, **props}}

    def strength_ops(self, connection):
        return [json.loads(call.args[0])['data']['data']
                for call in connection.ws_conn.send.await_args_list
                if json.loads(call.args[0])['data'].get('m') == 'device.op']

    async def test_old_feedback_and_repeated_snapshot_do_not_repeat_plus_30(self):
        connection = self.make_connection()
        await self.event(connection, 'devices.snapshot', devices=[self.device()])
        for _ in range(3):
            await self.event(connection, 'slots.patch', slots=[{
                'slotId': 'test', 'props': {'intensityA': 0, 'intensityB': 0},
            }])
            await self.event(connection, 'devices.snapshot', devices=[self.device()])
        ops = self.strength_ops(connection)
        self.assertEqual([(op['c'], op['v']) for op in ops], [(0, 30), (1, 30)])
        self.assertEqual(connection.device_states['test']['reported_strength']['A'], 0)

    async def test_confirmed_zero_is_not_automatically_rearmed(self):
        connection = self.make_connection()
        await self.event(connection, 'devices.snapshot', devices=[self.device()])
        await self.event(connection, 'slots.patch', slots=[{
            'slotId': 'test', 'props': {'intensityA': 30, 'intensityB': 30},
        }])
        connection.ws_conn.send.reset_mock()
        await self.event(connection, 'slots.patch', slots=[{
            'slotId': 'test', 'props': {'intensityA': 0, 'intensityB': 0},
        }])
        connection.ws_conn.send.assert_not_awaited()
        self.assertEqual(connection.strength, {'A': 0, 'B': 0})

    async def test_unrelated_patch_does_not_replay_merged_old_intensity(self):
        connection = self.make_connection()
        await self.event(connection, 'devices.snapshot', devices=[self.device()])
        await self.event(connection, 'slots.patch', slots=[{
            'slotId': 'test', 'props': {'intensityA': 30, 'intensityB': 30},
        }])
        await connection.set_strength('A', value=0, slot_id='test')
        await self.event(connection, 'slots.patch', slots=[{
            'slotId': 'test', 'props': {'battery': 80},
        }])
        self.assertEqual(connection.strength['A'], 0)
        self.assertEqual(connection.device_states['test']['pending_strength']['A'], 0)

    async def test_snapshot_remains_json_serializable(self):
        connection = self.make_connection()
        await self.event(connection, 'devices.snapshot', devices=[self.device()])
        snapshot = connection.get_device_states()
        json.dumps(snapshot)
        self.assertNotIn('pending_strength', snapshot[0])
        self.assertNotIn('initialized_strength', snapshot[0])


class BLELimitTests(unittest.IsolatedAsyncioTestCase):
    async def test_trace_keeps_wire_bytes_and_over_limit_feedback(self):
        with tempfile.TemporaryDirectory() as root:
            path = configure_output_trace(root)
            try:
                host = BLEHost('coyote', 'coyote3', 'test', settings(30))
                host.client = SimpleNamespace(write_gatt_char=AsyncMock())
                host.connected = True
                host.accept_frame('A', json.dumps([ACTIVE]))
                await host.tick()
                host._notify(None, bytes.fromhex('B1012800'))
            finally:
                close_output_trace()
            rows = [json.loads(line) for line in path.read_text().splitlines()]
        tx = next(r['data'] for r in rows if r['event'] == 'ble.tx')
        self.assertEqual(bytes.fromhex(tx['raw'])[2], 30)
        feedback = next(r['data'] for r in rows if r['event'] == 'ble.feedback')
        self.assertEqual(feedback['reported']['A'], 40)
        self.assertTrue(feedback['over_limit'])

    def host(self, cap=100):
        host = BLEHost('coyote', 'coyote3', 'test', settings(cap))
        host.connected = True
        host._write = AsyncMock()
        return host

    async def test_lowering_pending_100_to_30_does_not_wait_for_ack(self):
        host = self.host()
        with patch('srv.connector.bluetooth.time.monotonic', return_value=10):
            host.accept_frame('A', json.dumps([ACTIVE]))
            await host.tick()
            self.assertEqual(host.commanded['A'], 100)
            await host.apply_settings(settings(30))
        self.assertEqual(host.commanded['A'], 30)
        packets = [call.args[0] for call in host._write.await_args_list]
        self.assertEqual(packets[-2], coyote_limits(30, 30))
        self.assertEqual(packets[-1][2], 30)
        self.assertEqual(packets[-1][1] & 15, 15)

    async def test_absolute_channel_cap_is_distinct_from_waveform_amplitude(self):
        host = self.host(30)
        host.accept_frame('A', json.dumps([ACTIVE]))
        await host.tick()
        packet = host._write.await_args.args[0]
        self.assertEqual(packet[2:4], bytes((30, 0)))
        self.assertEqual(packet[8:12], bytes((100,) * 4))

    async def test_encoder_boundary_clamps_stale_target(self):
        host = self.host(30)
        await host._write_output(ACTIVE, ZERO_FRAME, {'A': 100, 'B': 0})
        self.assertEqual(host._write.await_args.args[0][2], 30)
