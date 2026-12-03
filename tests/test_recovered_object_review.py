"""Focused behavior scenarios for the 64 objects left in the e8e6a03 inventory."""
import asyncio
import copy
import importlib
import itertools
import json
from pathlib import Path
import random
from types import SimpleNamespace
import unittest
from unittest.mock import AsyncMock, Mock, patch

from tests.test_recovered_feature_parity import runtime_settings, digest

MODULES = ('shocking_vrchat', 'srv.channel_modulation', 'srv.config_manager',
           'srv.connector.bluetooth', 'srv.connector.coyotev3ws', 'srv.connector.coyotev4ws',
           'srv.desktop_backend', 'srv.desktop_ipc', 'srv.device_router',
           'srv.handler.shock_handler', 'srv.ogb_parameters', 'srv.oscquery', 'srv.output_feedback',
           'srv.soundpad', 'srv.sps_depth', 'srv.steamvr_autostart', 'srv.strength_response',
           'srv.waveform_library', 'srv.windows_timing', 'srv.world_game_bridge')


def clean(value):
    if isinstance(value, float):
        return repr(round(value, 8))
    if isinstance(value, dict):
        return {str(key): clean(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [clean(item) for item in value]
    return value


def expression_trace(modules):
    modulation = modules['srv.channel_modulation']
    ogb = modules['srv.ogb_parameters']
    trace = []
    for rnd, inc, upper, limit in itertools.product((False, True), (False, True), (0, 10, 50), (0, 20, 50)):
        options = {'random': {'enabled': rnd, 'amount': [0, upper]}, 'increment': {'enabled': inc, 'limit': limit}}
        trace.append(modulation.maximum_addition(options))
    for enabled, contacts, percent, selected in itertools.product((False, True), (False, True), (None, 0, 25, 100), (None, 0, 20)):
        extra = {'enabled': enabled, 'paths': ['/avatar/parameters/X'] * 2, 'contacts': {'enabled': contacts, 'strength_percent': percent, 'strength_limit': selected}}
        trace.append([ogb.custom_parameter_patterns(extra), ogb.contact_strength_limit(extra, 80)])
    for channel, split, source, parameter, depth in itertools.product(('A', 'B'), (False, True), ('sps_socket', 'sps_plug', 'extra'), ('', '/avatar/parameters/OGB/Orf/Z/PenOthers', '/avatar/parameters/OGB/Pen/Z/PenSelf'), (0, .25, .5, .75, 1)):
        fake = SimpleNamespace(channel=channel, socket_depth_split=split)
        trace.append(modules['srv.handler.shock_handler'].ShockHandler._channel_depth(fake, depth, source, parameter))
    for ns, kind, signal in itertools.product(('OGB', 'VFH', 'TPS_Internal'), ('Orf', 'Pen', 'Socket', 'Plug'), (None, '', 'PenSelf')):
        p = ogb.OGBParameter(ns, kind, 'Z', 'PenOthers')
        trace.append(p.address(signal))
    for name in ('rise_time', 'fall_time', 'boost_percent', 'frequency_start', 'stroke_start'):
        for value in (-1, 10 ** 500, float('nan'), float('inf'), True):
            try:
                modules['srv.strength_response'].validate_response({name: value})
                outcome = 'accepted'
            except Exception as exc:
                outcome = type(exc).__name__
            trace.append([name, str(value), outcome])
    return trace


def feedback_trace(module):
    rng = random.Random(64)
    guard = module.OutputFeedback()
    trace = []
    for step in range(600):
        now = step * .1
        if step % 11 == 0:
            guard.expect(rng.choice((0, 20, 80)), now, now + .35)
        value = rng.choice((None, False, -1, 0, 20, 80, 201, 2.5, '20'))
        observed = now - rng.choice((0, .1, 1))
        guard.observe(value, observed, rng.choice((None, -1, step, step - 5, True)))
        reason = guard.check(now)
        trace.append([clean(vars(guard)), reason])
    return trace


def ipc_trace(module):
    class Stream:
        def __init__(self, lines):
            self.lines = iter(lines)
            self.output = bytearray()
        def readline(self, limit):
            return next(self.lines, b'')
        def write(self, data):
            self.output.extend(data)
        def flush(self):
            pass
    payloads = [b'{bad json}\n', b'[]\n', b'null\n',
                b'{"id":12,"method":""}\n', b'{"id":13,"method":"echo","data":[]}\n',
                b'{"id":14,"method":"echo","data":{"x":1}}\n',
                b'{"id":15,"method":"fail"}\n', b'{"id":16,"method":"shutdown"}\n']
    calls = []
    def dispatch(method, data):
        calls.append([method, data])
        if method == 'fail':
            raise ValueError('dispatch rejected')
        return data
    api = SimpleNamespace(dispatch=dispatch, close=lambda: calls.append(['close']))
    stream = Stream(payloads)
    module.serve_stream(stream, api)
    result = [json.loads(line) for line in bytes(stream.output).splitlines()]
    # Oversize input closes without dispatch; EOF closes exactly once.
    oversize = Stream([b'x' * (module.MAX_REQUEST_BYTES + 1)])
    module.serve_stream(oversize, api)
    return [result, calls, bytes(oversize.output).decode()]


def metadata_trace(modules):
    return [modules['srv.connector.coyotev3ws'].DGWSMessage.__init__.__annotations__,
            modules['srv.sps_depth'].SPSZone.__annotations__,
            modules['srv.sps_depth'].AvatarSPSConfig.__annotations__]


async def receiver_trace(module):
    trace = []
    addresses = ('/avatar/parameters/OGB/Orf/Z/PenOthers', '/avatar/parameters/OGB/Pen/Z/PenSelf',
                 '/avatar/parameters/OGB/Orf/Z/TouchSelf', '/avatar/parameters/OGB/Orf/Z/Unknown',
                 '/avatar/parameters/NotSPS', '/avatar/parameters/OGB/Orf/Z',
                 '/avatar/parameters/OGB/Socket/Z/DepthOthers_SenderVelocityMagnitude')
    for enabled_socket, enabled_plug, source, address, value in itertools.product((False, True), (False, True), ('sps_socket', 'sps_plug'), addresses, (.5, float('nan'))):
        handler = module.ShockHandler(runtime_settings(), SimpleNamespace(), 'A')
        handler.socket_enabled, handler.plug_enabled = enabled_socket, enabled_plug
        handler._winner = lambda *a, **kw: (0, '', '', '', 0)
        handler._set_winner = Mock()
        tracked = []
        def track(coroutine):
            tracked.append(coroutine.cr_code.co_name)
            coroutine.close()
        handler._track_task = track
        try:
            with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: 100, perf_counter=lambda: 100)):
                result = handler._receive_value(address, (source, '*'), (value,))
            error = None
        except Exception as exc:
            result, error = None, type(exc).__name__
        trace.append([result, error, sorted((list(key), dict(calc.values)) for key, calc in handler.calculators.items()), tracked, handler.udp_input_times])
    return clean(trace)


async def protocol_trace(v3, v4):
    trace = []
    for module, cls, key in ((v3, v3.DGConnection, 'A'), (v4, v4.DGV4Connection, ('slot', 'A'))):
        for active, epoch, deadline in itertools.product((False, True), (None, 0, 1, 2), (None, 99, 100, 101)):
            fake = SimpleNamespace(_active_outputs={key} if active else set(), _output_epochs={key: 1}, _output_deadlines={key: deadline} if deadline is not None else {})
            with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: 100)):
                result = cls._wave_current(fake, 'A', epoch) if module is v3 else cls._wave_current(fake, 'slot', 'A', epoch)
            trace.append(result)
    for valid, fail in itertools.product((False, True), (False, True)):
        events = []
        async def send(message):
            if fail:
                raise OSError('send failure')
            events.append(message)
        fake = SimpleNamespace(uuid='test', _send_lock=asyncio.Lock(), ws_conn=SimpleNamespace(send=send))
        try:
            result = await v3.DGConnection.send_text(fake, 'message', valid=lambda: valid)
            error = None
        except OSError:
            result, error = None, 'OSError'
        trace.append([result, error, events])
    return trace


async def timing_trace(module):
    trace = []
    for fail_get, fail_extended, fail_begin, fail_end in itertools.product((False, True), repeat=4):
        events = []
        class API:
            def get(self):
                events.append(['get'])
                if fail_get: raise OSError('get')
                return 8, 9
            def set(self, control, state):
                events.append(['set', control, state])
                if fail_extended and control == 13: raise OSError('extended')
            def begin(self):
                events.append(['begin'])
                if fail_begin: raise OSError('begin')
                return True
            def end(self):
                events.append(['end'])
                if fail_end: raise OSError('end')
                return True
        policy = module.ProcessTimingPolicy(API)
        with policy:
            with policy:
                events.append(['users', policy._users])
        trace.append([events, policy._users, policy._api, policy._saved, policy._timer])
    return trace


async def world_execute_trace(module):
    trace = []
    for cooperative, revoked, scale, reported in itertools.product((False, True), (False, True), (0, 5000, 10000), (0, 20)):
        clock = [100.0]
        events = []
        async def output(*args, **kwargs):
            events.append(['output', list(args)])
            return True
        async def clear(*args, **kwargs):
            events.append(['clear', list(args)])
        handlers = [SimpleNamespace(device_kind='coyote', channel=c, world_exclusive=False, map_event_until=0, depth_current_strength=0) for c in ('A', 'B')]
        if cooperative:
            for handler in handlers:
                handler.set_world_input = output
                handler.clear_world_input = clear
        states = [{'device_kind': 'coyote', 'control': {c: {'output': reported, 'cap': 50, 'frame': '0A0A0A0A28282828'} for c in ('A', 'B')}}]
        runtime = SimpleNamespace(settings={'general': {'game_bridge_enabled': True}, 'dglab3': {'coyote': {f'channel_{c}': {'strength_limit': 50, 'enabled': True, 'map_enabled': True} for c in ('a', 'b')}}}, handlers=handlers,
                                  router=SimpleNamespace(paused=revoked, device_states=lambda: states, broadcast_control=output, broadcast_clear_wave=clear))
        bridge = module.WorldGameBridge(runtime)
        bridge.lease_until = 101
        bridge.accepted = 1
        bridge.ledger_id = 'ledger'
        bridge.queue.put_nowait((1, [[scale, 150], [0, 50]]))
        async def sleep(delay):
            clock[0] += max(delay, .001)
        # Substitute only this module's asyncio view, not the event loop's clock.
        with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: clock[0])), patch.object(module, 'asyncio', SimpleNamespace(sleep=sleep)):
            await bridge.execute()
        trace.append([events, bridge.reward, bridge.seconds, bridge.done_seq, bridge.busy, [[h.world_exclusive, h.depth_current_strength] for h in handlers]])
    return clean(trace)


async def basic_traces(modules):
    return {'expressions': expression_trace(modules), 'feedback': feedback_trace(modules['srv.output_feedback']),
            'ipc': ipc_trace(modules['srv.desktop_ipc']), 'metadata': metadata_trace(modules),
            'receiver': await receiver_trace(modules['srv.handler.shock_handler']),
            'protocol': await protocol_trace(modules['srv.connector.coyotev3ws'], modules['srv.connector.coyotev4ws']),
            'timing': await timing_trace(modules['srv.windows_timing']),
            'world_execution': await world_execute_trace(modules['srv.world_game_bridge'])}


class ObjectReviewOracleTests(unittest.IsolatedAsyncioTestCase):
    async def test_reviewed_objects_match_release_behavior(self):
        modules = {name: importlib.import_module(name) for name in MODULES}
        actual = await traces(modules)
        expected = json.loads((Path(__file__).parent / 'fixtures/release-object-oracles.json').read_text())
        for category, value in actual.items():
            with self.subTest(category=category):
                self.assertEqual(digest(value), expected[category]['sha256'])

    def test_invalid_ipc_request_keeps_its_id(self):
        result, _, _ = ipc_trace(importlib.import_module('srv.desktop_ipc'))
        self.assertEqual(result[3]['id'], 12)
        self.assertEqual(result[4]['id'], 13)


async def service_lifecycle_trace(module):
    trace = []
    for scenario in ('normal', 'dispatcher-error', 'osc-busy', 'osc-error', 'query-error', 'ws-error', 'stop-error'):
        events = []
        binds = []
        async def idle():
            await asyncio.Event().wait()
        async def mark(name):
            events.append(name)
        async def emergency():
            events.append('emergency')
            if scenario == 'stop-error': raise OSError('stop')
        runtime = SimpleNamespace(settings={'osc': {'listen_host': '127.0.0.1', 'listen_port': 1234}, 'ws': {'listen_host': '127.0.0.1', 'listen_port': 2345}},
            handlers=[SimpleNamespace(start_background_jobs=lambda: events.append('handler-start'), stop_background_jobs=lambda: mark('handler-stop'))],
            router=SimpleNamespace(supervise_feedback=idle, emergency_stop=emergency, close=lambda: mark('router-close')),
            game_bridge=SimpleNamespace(run=idle), _chatbox_task=idle, _diagnostics_task=idle,
            ready=SimpleNamespace(set=lambda: events.append('ready')), chatbox_manager=SimpleNamespace(cleanup=lambda: events.append('chatbox-close')),
            _oscquery_avatar_callback=lambda *a: None, _websocket_handler=lambda *a: None, oscquery=None, error=None)
        def dispatcher():
            if scenario == 'dispatcher-error': raise ValueError('dispatcher')
            return 'dispatcher'
        runtime._build_dispatcher = dispatcher
        def emit(event):
            events.append(event['state'])
            if event['state'] == 'running': runtime.stop_event.set()
        runtime._emit = emit
        transport = SimpleNamespace(get_extra_info=lambda key: ('127.0.0.1', 3456), close=lambda: events.append('osc-close'))
        class OSC:
            def __init__(self, address, *args):
                self.address = address
                binds.append(list(address))
            async def create_serve_endpoint(self):
                if scenario == 'osc-busy' and self.address[1] == 1234:
                    raise OSError(module.errno.EADDRINUSE, 'busy')
                if scenario == 'osc-error': raise OSError(5, 'fatal')
                return transport, None
        class Query:
            def __init__(self, *a, **kw): pass
            def start(self):
                events.append('query-start')
                if scenario == 'query-error': raise ValueError('query')
            def stop(self): events.append('query-stop')
        class WS:
            def __init__(self, *a, **kw): pass
            async def __aenter__(self):
                if scenario == 'ws-error': raise ValueError('ws')
            async def __aexit__(self, *a): events.append('ws-close')
        with patch.object(module, 'AsyncIOOSCUDPServer', OSC), patch.object(module, 'OSCQueryService', Query), patch.object(module, 'wsserve', WS):
            await module.DeviceRuntime._run_services(runtime)
        trace.append([scenario, events, binds, type(runtime.error).__name__ if runtime.error else None, runtime.dispatcher, runtime.oscquery])
    return trace


async def world_reader_trace(module):
    trace = []
    for disabled, fail_read in itertools.product((False, True), repeat=2):
        events = []
        runtime = SimpleNamespace(settings={'general': {'game_bridge_enabled': not disabled}}, router=SimpleNamespace(paused=False, device_states=lambda: []), handlers=[])
        bridge = module.WorldGameBridge(runtime)
        bridge.cancel = AsyncMock(side_effect=lambda: events.append('cancel'))
        bridge.interrupt = AsyncMock(side_effect=lambda: events.append('interrupt'))
        bridge._close_reader = lambda: events.append('reader-close')
        bridge.ingest = AsyncMock(side_effect=lambda line: events.append('ingest:' + line))
        def poll():
            events.append('poll')
            if fail_read: raise OSError('read')
            return False, ['line']
        bridge._poll_log = poll
        ticks = [0]
        async def sleep(delay):
            events.append(['sleep', delay])
            ticks[0] += 1
            if ticks[0] == 3: raise asyncio.CancelledError()
        async def to_thread(function): return function()
        with patch.object(module, 'asyncio', SimpleNamespace(to_thread=to_thread, sleep=sleep)):
            try:
                await bridge.run()
            except asyncio.CancelledError:
                pass
        trace.append([events, bridge.lease_until, bridge.connection_ids])
    return trace


# Kept separate from the basic traces so lifecycle failures remain identifiable.
async def lifecycle_traces(modules):
    result = await basic_traces(modules)
    result['service_lifecycle'] = await service_lifecycle_trace(modules['shocking_vrchat'])
    result['world_reader'] = await world_reader_trace(modules['srv.world_game_bridge'])
    return result


async def routing_trace(module):
    trace = []
    for failure in (None, ValueError, asyncio.CancelledError):
        router = module.DeviceRouter(runtime_settings())
        router.device_states = lambda: []
        channels = {('coyote', 'A'), ('opossum', 'B')}
        try:
            async with router.settings_update(channels):
                inside = [sorted(router._updating_channels), [router._output_lock(*key).locked() for key in sorted(channels)]]
                if failure: raise failure()
        except BaseException as exc:
            error = type(exc).__name__
        else:
            error = None
        trace.append([inside, error, router.paused, sorted(router._updating_channels), [router._output_lock(*key).locked() for key in sorted(channels)]])
    # Cancellation while another output owns the lock must leave that owner intact.
    router = module.DeviceRouter(runtime_settings())
    router.device_states = lambda: []
    lock = router._output_lock('coyote', 'A')
    await lock.acquire()
    async def update():
        async with router.settings_update({('coyote', 'A')}):
            pass
    task = asyncio.create_task(update())
    await asyncio.sleep(0)
    task.cancel()
    await asyncio.gather(task, return_exceptions=True)
    trace.append([router.paused, sorted(router._updating_channels), lock.locked()])
    lock.release()
    return trace


async def web_and_repeat_trace(core):
    trace = []
    class Bridge:
        def snapshot(self): return {'allowed': True}
    for state, bridge in itertools.product((None, 'stopped', 'running'), (False, True)):
        controller = SimpleNamespace(state=state, world_session_id='session', runtime=SimpleNamespace(game_bridge=Bridge() if bridge else None)) if state else None
        with core.app.app_context(), patch.object(core, 'ACTIVE_CONTROLLER', controller), patch.object(core, 'WorldGameBridge', Bridge), patch.object(core, 'build_legacy_status_response', lambda: {'status': 'test'}):
            response, code = core._world_response()
            trace.append([response.get_json(), code, response.headers['Cache-Control']])
    class Handler:
        def __init__(self, kind, channel):
            self.device_kind, self.channel = kind, channel
            self.trigger_wave_event = AsyncMock()
    async def sleep(delay): pass
    for mode, typed_handlers, runtime_available in itertools.product(('app', 'bluetooth'), (False, True), (False, True)):
        events = []
        async def send(*args, **kw): events.append([list(args), kw])
        handlers = [Handler('coyote', 'A'), Handler('coyote', 'B'), Handler('opossum', 'A'), object()] if typed_handlers else []
        router = SimpleNamespace(config=lambda kind: {'mode': mode}, broadcast_sources=Mock(), broadcast_wave=send)
        runtime = SimpleNamespace(handlers=handlers, router=router) if runtime_available else None
        with patch.object(core, 'ACTIVE_CONTROLLER', SimpleNamespace(runtime=runtime)), patch.object(core, 'ShockHandler', Handler), patch.object(core, 'DGConnection', SimpleNamespace(broadcast_wave=send)), patch.object(core, 'asyncio', SimpleNamespace(sleep=sleep)):
            await core.broadcast_repeated_wave(('A',), 2, '0A0A0A0A64646464')
        trace.append([events, [h.trigger_wave_event.await_args_list[0].args if h.trigger_wave_event.await_count else None for h in handlers if isinstance(h, Handler)]])
    return trace


async def ble_worker_trace(module):
    trace = []
    for model, outcome in itertools.product(('coyote2', 'coyote3', 'opossum'), ('done', 'error', 'cancel')):
        clock = [100.0]
        events = []
        async def sleep(delay):
            clock[0] += delay
            events.append(['sleep', round(delay, 8)])
        async def tick():
            events.append('tick')
            if outcome == 'error': raise OSError('tick')
            if outcome == 'cancel': raise asyncio.CancelledError()
            host.connected = False
        async def close():
            events.append('close')
            host.connected = False
        host = SimpleNamespace(model=model, kind='coyote', connected=True, tick=tick, close=close, error='')
        with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: clock[0])), patch.object(module, 'asyncio', SimpleNamespace(sleep=sleep, CancelledError=asyncio.CancelledError)):
            try:
                await module.BLEHost._run(host)
                error = None
            except asyncio.CancelledError:
                error = 'CancelledError'
        trace.append([events, host.connected, host.error, error])
    return trace


async def send_wave_trace(v3, v4):
    trace = []
    for module, cls in ((v3, v3.DGConnection), (v4, v4.DGV4Connection)):
        for initial, outcome, deadline in itertools.product((0, 100), ('ok', 'refused', 'error'), (99, 101)):
            events = []
            conn = cls.__new__(cls)
            conn.master_uuid, conn.uuid = 'master', 'connection'
            conn.strength = {'A': initial, 'B': 0}
            conn._active_outputs, conn._idle_outputs = set(), set()
            conn._output_epochs = {'A': 1, ('slot', 'A'): 1}
            conn._output_deadlines = {}
            conn.get_upper_strength = lambda *a, **kw: 80
            conn._wave_current = lambda *args: True
            async def set_strength(channel, mode='2', value=0, **kw):
                events.append(['strength', channel, value])
                conn.strength[channel] = value
            conn.set_strength = set_strength
            async def send(message, *args, **kw):
                events.append(['send', message, list(args)])
                if outcome == 'error': raise OSError('send')
                return outcome == 'ok'
            conn.send_text = send
            conn._send_request = send
            conn.device_states = {'slot': {'slot_id': 'slot', 'device_kind': 'coyote', 'device_type': 'COYOTE_030', 'strength': conn.strength}}
            try:
                with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: 100)):
                    result = await conn.send_wave('A', '["0A0A0A0A64646464"]', valid_until=deadline)
                error = None
            except OSError:
                result, error = None, 'OSError'
            trace.append([events, result, error, conn.strength, sorted(map(str, conn._active_outputs))])
    return trace


async def extended_traces(modules):
    result = await lifecycle_traces(modules)
    result['routing_locks'] = await routing_trace(modules['srv.device_router'])
    result['web_and_repeat'] = await web_and_repeat_trace(modules['shocking_vrchat'])
    result['ble_worker'] = await ble_worker_trace(modules['srv.connector.bluetooth'])
    result['send_wave'] = await send_wave_trace(modules['srv.connector.coyotev3ws'], modules['srv.connector.coyotev4ws'])
    return result


def winner_and_avatar_trace(module):
    trace = []
    for weight, enabled_extra, enabled_self, external, depth_only, contact_only in itertools.product((0, .5, 1), (False, True), (False, True), (False, True), (None, False, True), (None, False, True)):
        handler = module.ShockHandler(runtime_settings(), SimpleNamespace(), 'A')
        handler.depth_weight = weight
        handler.extra_config = {**handler.extra_config, 'enabled': enabled_extra}
        handler.extra_values = {'/avatar/parameters/Custom': (.4, 101, .4), '/avatar/parameters/Stale': (.9, 99, .9)}
        handler.lms_enabled = True
        handler.lms_value = (.6, 101, .6)
        handler.self_enabled = enabled_self
        handler.panel_enabled = True
        handler.panel.base = 20
        calc = module.SPSDepthCalculator(module.SPS_SOCKET)
        calc.values.update({'PenOthers': .3, 'PenSelf': .8})
        handler.calculators[(module.SPS_SOCKET, 'Z')] = calc
        trace.append(handler._winner(100, external=external, depth_only=depth_only, contact_only=contact_only))
    for positive, paths in itertools.product((False, True), (None, (), ('/avatar/parameters/Custom',), ('/avatar/parameters/OGB/Orf/Z/PenOthers',))):
        handler = module.ShockHandler(runtime_settings(), SimpleNamespace(), 'A')
        handler.extra_values = {'/avatar/parameters/Custom': (.5, 101, .5)}
        handler.query_input_expiries = {'/avatar/parameters/Custom': 101, 'stale': 99}
        handler.udp_input_times = {'/avatar/parameters/Custom': 100, 'stale': 99}
        handler._winner = lambda *args, **kw: (.5 if positive else 0, '', '', '', 0)
        handler._set_winner = Mock()
        tasks = []
        def track(coroutine):
            tasks.append(coroutine.cr_code.co_name)
            coroutine.close()
        handler._track_task = track
        handler.set_avatar_parameters(paths)
        trace.append([tasks, sorted(handler.avatar_parameter_paths) if handler.avatar_parameter_paths is not None else None, handler.extra_values, handler.query_input_expiries, handler.udp_input_times])
    return clean(trace)


def avatar_file_and_library_trace(sps, library_module):
    import tempfile
    trace = []
    with tempfile.TemporaryDirectory() as directory:
        path = Path(directory) / 'avtr_reference.json'
        for native, value_type in itertools.product((False, True), ('Float', 'Int', 'Bool', 'String')):
            addresses = ['/avatar/parameters/TPS_Internal/Orf/B/Depth_In']
            if native:
                addresses += ['/avatar/parameters/OGB/Orf/Z/PenOthers', '/avatar/parameters/OGB/Pen/A/PenSelf']
            document = {'id': 'avtr_reference', 'name': 'Reference', 'parameters': [{'name': address.removeprefix('/avatar/parameters/'), 'output': {'address': address, 'type': value_type}} for address in addresses]}
            path.write_text(json.dumps(document))
            avatar = sps.load_avatar_sps_config(path)
            trace.append([avatar.avatar_id, avatar.avatar_name, avatar.path.name, [[zone.kind, zone.zone_id, zone.label] for zone in avatar.sockets + avatar.plugs], avatar.numeric_parameter_paths])
        for kinds in ((), ('coyote',), ('opossum',), ('coyote', 'opossum')):
            library = library_module.WaveformLibrary(directory)
            for kind in kinds:
                frames = ['0A0A0A0A32323232']
                key = 'custom:' + library_module.fingerprint(kind, frames)
                library.data[kind]['custom'][key] = {'name': '自定义', 'frames': frames}
            trace.append(library.attach({'value': 1, '_waveform_frames': {'stale': []}, '_waveform_names': {'stale': 'old'}}))
    return clean(trace)


async def traces(modules):
    result = await extended_traces(modules)
    result['winner_and_avatar'] = winner_and_avatar_trace(modules['srv.handler.shock_handler'])
    result['avatar_file_and_library'] = avatar_file_and_library_trace(modules['srv.sps_depth'], modules['srv.waveform_library'])
    return result


class SourceContractTests(unittest.TestCase):
    def test_integer_fields_reject_booleans(self):
        from srv.config_manager import DEFAULT_SETTINGS, DEFAULT_BASIC_SETTINGS, validate_config
        settings, basic = copy.deepcopy(DEFAULT_SETTINGS), copy.deepcopy(DEFAULT_BASIC_SETTINGS)
        settings['ws']['master_uuid'] = '00000000-0000-0000-0000-000000000001'
        validate_config(settings, basic)
        basic['dglab3']['coyote']['channel_a']['strength_limit'] = True
        with self.assertRaises(ValueError):
            validate_config(settings, basic)
        basic['dglab3']['coyote']['channel_a']['strength_limit'] = 100
        settings['dglab3']['coyote']['channel_a']['depth']['freq_ms'] = True
        with self.assertRaises(ValueError):
            validate_config(settings, basic)

    def test_diagnostic_display_keeps_target_output_feedback(self):
        from collections import deque
        from datetime import datetime
        from threading import Lock
        from srv.desktop_backend import BackendAPI
        api = BackendAPI.__new__(BackendAPI)
        api.logs, api.log_lock, api._last_strength_display = deque(), Lock(), {}
        extra = {'strength_event': True, 'device_kind': 'coyote', 'channel': 'A', 'calculated': 35, 'actual': 12,
                 'strength_hosts': [{'calculated_strength': 35, 'actual_strength': 12, 'target_strength': 30, 'output_strength': 20}]}
        api._append_log(SimpleNamespace(record={'extra': extra, 'time': datetime(2026, 12, 3, 18, 0)}))
        self.assertIn('目标 30 / 输出 20 / 反馈 12', api.logs[-1])
