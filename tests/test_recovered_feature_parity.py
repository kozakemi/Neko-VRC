"""Behavior oracles captured from the official v2.0.3 EXE, not old test expectations."""
import asyncio
import copy
import hashlib
import importlib
import itertools
import json
import random
import unittest
from types import SimpleNamespace
from unittest.mock import AsyncMock, Mock, patch

MODULES = ('srv.soundpad', 'srv.sps_depth', 'srv.ogb_parameters', 'srv.waveform_playback',
           'srv.oscquery', 'srv.connector.coyotev3ws', 'srv.connector.coyotev4ws',
           'srv.handler.shock_handler', 'srv.device_router', 'shocking_vrchat')
ACTIVE = '0A0A0A0A64646464'


def runtime_settings():
    from srv.config_manager import DEFAULT_SETTINGS, DEFAULT_BASIC_SETTINGS, apply_basic_settings
    settings = apply_basic_settings(copy.deepcopy(DEFAULT_SETTINGS), copy.deepcopy(DEFAULT_BASIC_SETTINGS))
    settings['ws']['master_uuid'] = '00000000-0000-0000-0000-000000000001'
    return settings


def digest(value):
    return hashlib.sha256(json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':'), allow_nan=False).encode()).hexdigest()


def soundpad_trace(module):
    trace = []
    rng = random.Random(203)
    for kind, channel, sync in itertools.product(('coyote', 'opossum'), ('A', 'B'), (False, True)):
        panel = module.SoundPadInput(channel, {str(n): {'action': a, 'waveform': '呼吸' if a == 'waveform' else ''} for n, a in enumerate(module.PANEL_ACTIONS, 1)}, kind)
        panel.sync_channels = sync
        for step in range(500):
            address = rng.choice(module.PANEL_PATHS + ('/avatar/parameters/VF12_SoundPad/Toggle', 'invalid'))
            value = rng.choice((0, 1, True, False, .25, .75, 2, 255, -1, float('nan')))
            try:
                received = panel.receive(address, value, 80, step * .15, query=step % 11 == 0, active=step % 7 != 0)
            except ValueError:
                received = 'ValueError'
            trace.append([received, panel.strength(80, step * .15 + .12), panel.page, panel.selected, panel.fire_amount, panel.waveform, panel.avatar_visible, panel.remote_enabled, panel.chatbox_requested])
    return trace


def depth_trace(sps, ogb):
    trace = []
    for kind, ns, owner in itertools.product(('Orf', 'Pen', 'Socket', 'Plug'), ('OGB', 'VFH', 'TPS_Internal'), ('Self', 'Others')):
        signals = tuple(ogb.depth_signals(kind, ns))
        paths = [ogb.parameter_address(ns, kind, 'zone', signal.replace('*', 'tag')) for signal in signals]
        for cut in range(len(paths) + 1):
            zones = sps.discover_depth_zones(paths[:cut])
            trace.append({key: sorted(value) for key, value in zones.items()})
        for radius, proximity, separation in itertools.product((0, .1, .5), (0, .25, .75, 1), (-1, 0, .3, 1, 4)):
            calc = sps.SPSDepthCalculator(sps.SPS_SOCKET, advanced_depth=True)
            contact = 'Depth' + owner
            calc.values.update({contact: proximity, contact + '_PointSeparation': separation, 'DepthRadius': radius})
            first = calc._socket_plug_length(contact)
            calc.values[contact] = 1
            second = calc._socket_plug_length(contact)
            trace.append([first, second])
    for enabled, contacts, limit, percent in itertools.product((False, True), (False, True), (0, 20, 200), (None, 0, 25, 100)):
        extra = {'enabled': enabled, 'paths': ['/avatar/parameters/X'] * 2, 'contacts': {'enabled': contacts, 'strength_limit': None, 'strength_percent': percent}}
        trace.append([ogb.custom_parameter_patterns(extra), ogb.contact_strength_limit(extra, limit)])
    return trace


def playlist_trace(module):
    trace = []
    for order in ('sequential', 'random'):
        player = module.WaveformPlayer(random.Random(203))
        player.configure({'mode': 'playlist', 'order': order, 'duration_seconds': 10, 'items': [{'id': key} for key in ('a', 'b', 'c')]}, 'fixed')
        for index in range(240):
            player.advance((-.5, 0, .1, 5, 10, 25)[index % 6], index % 9 != 0)
            if index % 17 == 0:
                player.play_now(('a', 'b', 'c')[index % 3])
            trace.append([player.snapshot(), player.serial])
    return trace


async def integration_trace(modules):
    results = {}
    v3, v4 = modules['srv.connector.coyotev3ws'], modules['srv.connector.coyotev4ws']
    # No real connection or send is permitted in these protocol scenarios.
    conn = v3.DGConnection.__new__(v3.DGConnection)
    conn.uuid = 'test'
    conn.strength = {'A': 0, 'B': 0}
    conn.strength_max = {'A': 200, 'B': 200}
    conn.reported_strength_revision = {'A': 0, 'B': 0}
    conn._active_outputs = set()
    conn.get_upper_strength = lambda channel: 80
    conn.set_strength = AsyncMock()
    values = []
    for channel in range(4):
        for number in (-201, -1, 0, 1, 200, 201):
            numbers = [0, 0, 200, 200]
            numbers[channel] = number
            try:
                with patch.object(v3, 'time', SimpleNamespace(monotonic=lambda: 100)):
                    await conn.msg_handler(v3.DGWSMessage('msg', message='strength-' + '+'.join(map(str, numbers))))
                values.append(['ok', dict(conn.reported_strength), dict(conn.strength_max)])
            except ValueError:
                values.append(['rejected'])
    results['v3_feedback'] = values
    statuses = []
    for device_type, status, muted in itertools.product(('COYOTE_030', 'COYOTE_020', 'OVC_1'), (None, False, True, -1, 0, 1, 2, 3, 4, 5, .5, '2'), (False, True)):
        state = {'device_type': device_type, 'device_kind': 'opossum' if device_type == 'OVC_1' else 'coyote', 'channel_output_ready': {}, 'strength_max': {}, 'slot_id': 'test', 'reported_strength': {}, 'pending_strength': {}}
        feedback_host = SimpleNamespace(uuid='test', get_upper_strength=lambda channel, slot_id=None: 80)
        v4.DGV4Connection._update_device_state(feedback_host, state, {'props': {'channelAStatus': status, 'channelBStatus': status}, 'slotState': {'channelA': {'isMuted': muted, 'intensityMax': 80}}}, feedback_channels=())
        statuses.append([device_type, status, muted, state['channel_output_ready']])
    results['v4_status'] = statuses
    empty = v4.DGV4Connection.__new__(v4.DGV4Connection)
    results['v4_wave_validation'] = []
    for payload in ('[]', '[1]', 'null', 'not json'):
        try:
            await empty.send_wave('A', wavestr=payload)
            results['v4_wave_validation'].append('accepted')
        except (ValueError, TypeError) as exc:
            results['v4_wave_validation'].append(type(exc).__name__)
    router_module = modules['srv.device_router']
    router = router_module.DeviceRouter(runtime_settings())
    host = SimpleNamespace(clear=AsyncMock(), set_control_cap=Mock(), accept_frame=Mock())
    router.hosts['coyote'] = host
    state = {'transport': 'bluetooth', 'device_kind': 'coyote', 'slot_id': 'ble', 'generation': 1, 'strength_max': {'A': 200, 'B': 200}}
    router.device_states = lambda: [state]
    from srv.source_mixer import DIRECT_RESPONSE
    for index, waveform in enumerate(('a', 'a', 'b', 'b', 'c')):
        source = {'id': 'interaction', 'source_type': 'sps_socket', 'frame': ACTIVE, 'ratio': .5, 'response': DIRECT_RESPONSE, 'waveform': waveform}
        await router._broadcast_control('A', ACTIVE, .5, 1, DIRECT_RESPONSE, 'coyote', now=100 + index * .1, sources=[source])
    results['waveform_replacements'] = host.clear.await_count
    handler_module = modules['srv.handler.shock_handler']
    playback = []
    for output, fault, frame, socket_enabled in itertools.product((0, 50), ('', 'fault'), (ACTIVE, '0A0A0A0A00000000'), (False, True)):
        record = {'output': output, 'feedback_fault': fault, 'frame': frame}
        fake = SimpleNamespace(paused=False, device_states=lambda: [{'device_kind': 'coyote', 'slot_id': 'test', 'control': {'A': record}}], broadcast_sources=AsyncMock(return_value=True))
        handler = handler_module.ShockHandler(runtime_settings(), fake, 'A')
        handler.socket_enabled = socket_enabled
        handler._winner = lambda *a, **k: (.5, handler_module.SPS_SOCKET, 'zone', '', .5)
        handler._sample_depth_speeds = Mock()
        handler._set_winner = Mock()
        handler.handler_depth = AsyncMock()
        with patch.object(handler_module, 'time', SimpleNamespace(monotonic=lambda: 100)):
            await handler.render_sources(force=True)
        sent_sources = fake.broadcast_sources.await_args.args[1]
        playback.append([handler._playback_output, sent_sources[0]['attachment']])
    results['playback_and_attachment'] = playback
    core = modules['shocking_vrchat']
    dispatch = []
    class Handler:
        def callback(self):
            pass
        def receive_query_value(self, *args, **kwargs):
            dispatch.append([list(args), kwargs])
    handler = Handler()
    binding = SimpleNamespace(callback=handler.callback, args=['binding'])
    for paused, buttons, endpoint, observed, available in itertools.product((False, True), repeat=5):
        runtime = SimpleNamespace(router=SimpleNamespace(paused=paused), settings={'chatbox': {'show_panel_buttons': buttons}}, dispatcher=SimpleNamespace(handlers_for_address=lambda address: [binding]) if available else None)
        snapshot = SimpleNamespace(endpoint='http://127.0.0.1' if endpoint else '', observed_at=100 if observed else 0, parameter_values=(('/avatar/parameters/X', .5),))
        before = len(dispatch)
        with patch.object(core, 'ShockHandler', Handler):
            core.DeviceRuntime._apply_query_values(runtime, snapshot)
        dispatch.append([paused, buttons, endpoint, observed, available, len(dispatch) - before])
    results['query_dispatch'] = dispatch
    return results


class ReleaseFeatureOracleTests(unittest.IsolatedAsyncioTestCase):
    async def test_release_feature_scenarios(self):
        modules = {name: importlib.import_module(name) for name in MODULES}
        traces = {'soundpad': soundpad_trace(modules['srv.soundpad']),
                  'depth_and_ogb': depth_trace(modules['srv.sps_depth'], modules['srv.ogb_parameters']),
                  'playlist': playlist_trace(modules['srv.waveform_playback']),
                  'integration': await integration_trace(modules)}
        expected = json.loads((__import__('pathlib').Path(__file__).parent / 'fixtures/release-feature-oracles.json').read_text())
        for key, value in traces.items():
            with self.subTest(feature=key):
                self.assertEqual(digest(value), expected[key]['sha256'])


class RecoveredBranchRegressionTests(unittest.IsolatedAsyncioTestCase):
    async def test_actual_output_drives_playlist_and_disabled_attachment_is_direct(self):
        modules = {name: importlib.import_module(name) for name in MODULES}
        trace = await integration_trace(modules)
        expected = [[output > 0 and not fault and frame == ACTIVE, enabled]
                    for output, fault, frame, enabled in itertools.product((0, 50), ('', 'fault'), (ACTIVE, '0A0A0A0A00000000'), (False, True))]
        self.assertEqual(trace['playback_and_attachment'], expected)
        self.assertEqual(trace['waveform_replacements'], 3)
        self.assertEqual(trace['v4_wave_validation'], ['ValueError'] * 4)
        for device_type, status, muted, ready in trace['v4_status']:
            if device_type == 'OVC_1' and type(status) is bool:
                self.assertEqual(ready['A'], False if muted else status)
                self.assertEqual(ready['B'], status)

    async def test_explicit_steamvr_path_does_not_fall_back_to_registry(self):
        import tempfile
        from pathlib import Path
        from srv import steamvr_launcher
        with tempfile.TemporaryDirectory() as directory:
            registry = Mock()
            with patch.object(steamvr_launcher, 'os', SimpleNamespace(name='nt')), patch.dict('sys.modules', {'winreg': registry}):
                with self.assertRaises(RuntimeError):
                    steamvr_launcher.find_steamvr_root(directory)
            registry.OpenKey.assert_not_called()

    async def test_failed_waveform_store_publish_leaves_no_temporary_files(self):
        import tempfile
        from pathlib import Path
        from srv.waveform_library import WaveformLibrary
        with tempfile.TemporaryDirectory() as directory:
            library = WaveformLibrary(directory)
            before = copy.deepcopy(library.data)
            with patch('srv.persistence.os.replace', side_effect=OSError('simulated disk failure')):
                with self.assertRaises(OSError):
                    library._commit(copy.deepcopy(library.data))
            self.assertEqual(library.data, before)
            self.assertFalse(library.path.exists())
            self.assertEqual(list(Path(directory).rglob('*.tmp')), [])
