import json
import time
import unittest
from types import SimpleNamespace
from unittest.mock import AsyncMock

from srv.world_game_bridge import WorldGameBridge, MARKER


def runtime(connected=False):
    states = [{'device_kind':'coyote', 'control':{}}] if connected else []
    return SimpleNamespace(settings={'general':{'game_bridge_enabled':True},
        'dglab3':{'coyote':{f'channel_{c}':{'strength_limit':50, 'enabled':True, 'map_enabled':True} for c in ('a','b')}}},
        world_service_session='session', handlers=[],
        router=SimpleNamespace(paused=False, device_states=lambda:states, broadcast_clear_wave=AsyncMock()))


def message(**changes):
    value = dict(v=2, service='session', ts=time.time()*1000, scope='scope0001', context='world',
                 kind='lease', wallet='wallet001')
    value.update(changes)
    return MARKER + json.dumps(value)


class BridgeTests(unittest.IsolatedAsyncioTestCase):
    async def test_scope_wallet_steps_and_replay_validation(self):
        bridge = WorldGameBridge(runtime())
        for scope in ('', 'short', 12, 'x'*101):
            self.assertFalse(await bridge.ingest(message(scope=scope)))
        for wallet in ('', 'short', None, 'x'*101):
            self.assertFalse(await bridge.ingest(message(wallet=wallet)))
        self.assertTrue(await bridge.ingest(message()))
        for steps in ([], [[-1,1]], [[10001,1]], [[1,-1]], [[1,9001]], [[True,1]], [[1]], [[1,9000]]*4):
            self.assertFalse(await bridge.ingest(message(kind='play', seq=1, steps=steps)))
        self.assertTrue(await bridge.ingest(message(kind='play', seq=1, steps=[[5000,10]])))
        self.assertEqual(bridge.done_seq, 1)
        self.assertFalse(await bridge.ingest(message(kind='play', seq=1, steps=[[5000,10]])))
        self.assertFalse(await bridge.ingest(message(kind='play', seq=True, steps=[[5000,10]])))
        self.assertTrue(await bridge.ingest(message(kind='cancel')))
        self.assertEqual(bridge.lease_until, 0)

    async def test_cooperative_execute_always_clears_and_releases_busy_state(self):
        host = runtime(connected=True)
        handler = SimpleNamespace(device_kind='coyote', channel='A', set_world_input=AsyncMock(), clear_world_input=AsyncMock())
        host.handlers = [handler]
        bridge = WorldGameBridge(host)
        bridge.lease_until = time.monotonic()+2
        bridge.accepted = 1
        bridge.queue.put_nowait((1, [[5000,10]]))
        await bridge.execute()
        self.assertFalse(bridge.busy)
        self.assertEqual(bridge.done_seq, 1)
        handler.set_world_input.assert_awaited()
        self.assertGreaterEqual(handler.clear_world_input.await_count, 2)

    async def test_revoked_output_does_not_emit_positive_input(self):
        host = runtime(connected=True)
        host.router.paused = True
        handler = SimpleNamespace(device_kind='coyote', channel='A', set_world_input=AsyncMock(), clear_world_input=AsyncMock())
        host.handlers = [handler]
        bridge = WorldGameBridge(host)
        bridge.lease_until = time.monotonic()+2
        bridge.queue.put_nowait((1, [[5000,10]]))
        await bridge.execute()
        handler.set_world_input.assert_not_awaited()
        handler.clear_world_input.assert_awaited()
        self.assertFalse(bridge.busy)

    def test_corrupt_wallet_totals_reset(self):
        bridge = WorldGameBridge(runtime())
        for value in (None, [1], [-1,0], [True,0], [float('nan'),0], ['bad',0]):
            bridge.accounts['wallet001'] = value
            bridge.select_wallet('wallet001')
            self.assertEqual((bridge.reward, bridge.seconds), (0,0))
