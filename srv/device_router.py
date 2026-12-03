"""Route each device kind to exactly one transport; retain legacy App APIs."""
import asyncio
import time
import json
from contextlib import asynccontextmanager
import srv
from loguru import logger
from srv.config_manager import DEFAULT_SETTINGS
from srv.connector.bluetooth import BLEHost, scan_hosts
from srv.strength_response import ResponseEnvelope
from srv.device_state import connection_device_states
from srv.output_control import advance_control
from srv.source_mixer import mix_sources, DIRECT_RESPONSE
from srv.channel_modulation import IntensityAdditions
from srv.output_feedback import OutputFeedback, OUTPUT_LEASE, constrain_frame

class DeviceRouter:

    def __init__(self, settings):
        self.settings = settings
        self.hosts = {}
        self.paused = False
        self.controls = {}
        self.modulations = {}
        self.feedback_guards = {}
        self._guard_clear_tasks = {}
        self._output_locks = {}
        self._output_generations = {}
        self._updating_channels = set()

    def _output_lock(self, device_kind, channel):
        return self._output_locks.setdefault((device_kind, channel), asyncio.Lock())

    @asynccontextmanager
    async def settings_update(self, channels):
        """Drain old plans, zero their carriers, then commit one settings epoch."""
        channels = set(channels)
        locks = []
        self._updating_channels.update(channels)
        for key in channels:
            self._output_generations[key] = self._output_generations.get(key, 0) + 1
        try:
            for (kind, channel) in sorted(channels):
                lock = self._output_lock(kind, channel)
                await lock.acquire()
                locks.append(lock)
            connected = {state['device_kind'] for state in self.device_states()}
            for (kind, channel) in sorted(channels):
                if kind in connected:
                    await self.broadcast_clear_wave(channel, kind)
            yield
        except BaseException:
            self.paused = True
            logger.error('配置切换未完成，已暂停输出。')
            raise
        finally:
            self._updating_channels.difference_update(channels)
            for lock in reversed(locks):
                lock.release()

    @staticmethod
    def _control_key(state, channel):
        return (state.get('transport', 'bluetooth'), state.get('connection_uuid', ''), state['slot_id'], state.get('generation', 0), channel)

    async def broadcast_control(self, channel, frame, ratio, gain, response, device_kind, now=None, source_limit=None, deadline=None, *, sources=None, attachment=True, replace=False):
        generation = self._output_generations.get((device_kind, channel), 0)
        if (device_kind, channel) in self._updating_channels:
            return False
        async with self._output_lock(device_kind, channel):
            if (device_kind, channel) in self._updating_channels or generation != self._output_generations.get((device_kind, channel), 0):
                return False
            return await self._broadcast_control(channel, frame, ratio, gain, response, device_kind, now, source_limit, deadline, sources=sources, attachment=attachment, replace=replace)

    async def _broadcast_control(self, channel, frame, ratio, gain, response, device_kind, now=None, source_limit=None, deadline=None, *, sources=None, attachment=True, replace=False):
        if self.paused or not self.settings['dglab3'][device_kind][f'channel_{channel.lower()}'].get('enabled', True):
            return False
        started = time.perf_counter()
        now = time.monotonic() if now is None else now
        if deadline is not None and now >= deadline:
            await self.broadcast_clear_wave(channel, device_kind)
            return False
        states = self.device_states()
        live = {self._control_key(s, c) for s in states for c in ('A', 'B')}
        self.controls = {key: value for (key, value) in self.controls.items() if key in live}
        sent = False
        connections = {connection.uuid: connection for connection in srv.get_ws_connections()}
        for state in states:
            if state['device_kind'] != device_kind:
                continue
            key = self._control_key(state, channel)
            guard = self.feedback_guards.get(key)
            if key in self._guard_clear_tasks or (guard is not None and guard.fault):
                continue
            record = self.controls.get(key)
            if record is None:
                self.controls[key] = (record := {'envelope': ResponseEnvelope(), 'time': now - 0.1})
            base = self.settings['dglab3'][device_kind][f'channel_{channel.lower()}']['strength_limit']
            modifiers = self.modulations.setdefault(key, IntensityAdditions())
            options = self.settings['dglab3'][device_kind][f'channel_{channel.lower()}'].get('modulation', {})
            addition = modifiers.advance(now, options)
            maximum = 200 if state['transport'] == 'bluetooth' else state['strength_max'][channel]
            (previous_source, previous_target) = (record.get('source_id'), record.get('target'))
            previous_waveform = record.get('waveform')
            if sources is not None:
                plan = mix_sources(record, sources, base, maximum, now, addition)
                if plan is None:
                    continue
            else:
                plan = advance_control(record, frame, ratio, gain if attachment else 1, response if attachment else DIRECT_RESPONSE, base, maximum, now, source_limit, addition if attachment else 0)
                plan['attachment'] = attachment
            (wave_frame, output) = (plan['frame'], plan['output'])
            selected_deadline = plan.get('deadline', deadline)
            replace_frame = output > 0 and (sources is not None and (previous_source != plan.get('source_id') or previous_waveform != plan.get('waveform')) or (replace and previous_target != plan['target']))
            try:
                if state['transport'] == 'bluetooth':
                    host = self.hosts[device_kind]
                    if replace_frame:
                        await host.clear(channel)
                    host.set_control_cap(channel, plan['cap'])
                    host.accept_frame(channel, json.dumps([wave_frame]))
                else:
                    guard = self.feedback_guards.setdefault(key, OutputFeedback())
                    guard.observe(state.get('reported_strength', {}).get(channel), state.get('reported_strength_at', {}).get(channel), state.get('reported_strength_revision', {}).get(channel))
                    (wave_frame, factor) = constrain_frame(wave_frame, plan['cap'], guard.reported)
                    record.update(frame=wave_frame, feedback_factor=factor, sent_calculated=plan['calculated'] * factor)
                    until = min(now + OUTPUT_LEASE, selected_deadline) if selected_deadline is not None else now + OUTPUT_LEASE
                    if not guard.expect(plan['cap'] if output > 0 else 0, now, until if output > 0 else None):
                        continue
                    connection = connections.get(state['connection_uuid'])
                    if connection is None:
                        continue
                    destination = {'slot_id': state['slot_id']} if connection.protocol_version == 'v4' else {}
                    if replace_frame:
                        await connection.clear_wave(channel, device_kind=device_kind, **destination)
                    connection.set_control_cap(channel, plan['cap'], state['slot_id'])
                    if output <= 0.0:
                        if not record.get('cleared'):
                            await connection.clear_wave(channel, device_kind=device_kind, **destination)
                            record['cleared'] = True
                    else:
                        record['cleared'] = False
                        delivered = await connection.send_wave(channel, wavestr=json.dumps([wave_frame]), device_kind=device_kind, valid_until=time.monotonic() + max(0, until - now), **destination)
                        if delivered is False:
                            modifiers.output_active = False
                            continue
                sent = True
                modifiers.output_active = plan['attachment'] and output > 0 and any(bytes.fromhex(wave_frame[8:]))
            except Exception as exc:
                modifiers.output_active = False
                self.controls.pop(key, None)
                logger.warning('通道 {} 主机 {} 输出未确认：{}', channel, state['slot_id'], exc)
        if sent:
            from srv.diagnostics import record_latency
            record_latency(f'output.{device_kind}.response_and_enqueue', started)
        return sent

    async def broadcast_sources(self, channel, sources, device_kind, *, now=None, replace=False):
        return await self.broadcast_control(channel, '0A0A0A0A00000000', 0, 1, DIRECT_RESPONSE, device_kind, now=now, sources=sources, replace=replace)

    def config(self, kind):
        return self.settings.get('connections', DEFAULT_SETTINGS['connections'])[kind]

    async def _app_send(self, method, **kwargs):
        sent = False
        for connection in srv.get_ws_connections():
            if not getattr(connection, 'is_device_ready', lambda *args: True)(kwargs.get('device_kind')):
                continue
            try:
                await getattr(connection, method)(**kwargs)
                sent = True
            except Exception as exc:
                logger.warning('App 输出失败：{}', exc)
                continue
        return sent

    async def broadcast_wave(self, channel='A', wavestr='[]', device_kind='coyote'):
        generation = self._output_generations.get((device_kind, channel), 0)
        if (device_kind, channel) in self._updating_channels:
            return False
        async with self._output_lock(device_kind, channel):
            if (device_kind, channel) in self._updating_channels or generation != self._output_generations.get((device_kind, channel), 0):
                return False
            return await self._broadcast_wave(channel, wavestr, device_kind)

    async def _broadcast_wave(self, channel='A', wavestr='[]', device_kind='coyote'):
        if self.paused or not self.settings['dglab3'][device_kind][f'channel_{channel.lower()}'].get('enabled', True):
            return False
        if self.config(device_kind)['mode'] == 'bluetooth':
            host = self.hosts.get(device_kind)
            if host and host.connected:
                host.accept_frame(channel, wavestr)
                return True
            return False
        duration = len(json.loads(wavestr)) * 0.1
        now = time.monotonic()
        connections = {connection.uuid: connection for connection in srv.get_ws_connections()}
        sent = False
        for state in self.device_states():
            if state['transport'] != 'app' or state['device_kind'] != device_kind:
                continue
            key = self._control_key(state, channel)
            guard = self.feedback_guards.setdefault(key, OutputFeedback())
            if key in self._guard_clear_tasks or guard.fault:
                continue
            guard.observe(state.get('reported_strength', {}).get(channel), state.get('reported_strength_at', {}).get(channel), state.get('reported_strength_revision', {}).get(channel))
            cap = state['upper_strength'][channel]
            if not guard.expect(cap, now, now + duration + 0.15):
                continue
            connection = connections[state['connection_uuid']]
            destination = {'slot_id': state['slot_id']} if connection.protocol_version == 'v4' else {}
            try:
                delivered = await connection.send_wave(channel, wavestr=wavestr, device_kind=device_kind, valid_until=now + duration + 0.15, **destination)
                sent = delivered is not False or sent
            except Exception as exc:
                logger.warning('App 波形发送失败：{}', exc)
                continue
        return sent

    async def broadcast_clear_wave(self, channel='A', device_kind='coyote'):
        states = self.device_states()
        for state in states:
            if state['device_kind'] == device_kind:
                key = self._control_key(state, channel)
                if state['transport'] == 'app':
                    guard = self.feedback_guards.setdefault(key, OutputFeedback())
                    guard.observe(state.get('reported_strength', {}).get(channel), state.get('reported_strength_at', {}).get(channel), state.get('reported_strength_revision', {}).get(channel))
                    guard.stop(time.monotonic())
                    guard.last_clear = time.monotonic()
                modifier = self.modulations.get(key)
                if modifier:
                    modifier.advance(time.monotonic(), self.settings['dglab3'][device_kind][f'channel_{channel.lower()}'].get('modulation', {}))
                    modifier.output_active = False
                self.controls.pop(self._control_key(state, channel), None)
        if self.config(device_kind)['mode'] == 'bluetooth':
            host = self.hosts.get(device_kind)
            if host:
                await host.clear(channel)
                return
            return
        await self._app_send('clear_wave', channel=channel, device_kind=device_kind)

    async def feedback_check(self, now=None):
        now = time.monotonic() if now is None else now
        connections = {connection.uuid: connection for connection in srv.get_ws_connections()}
        states = self.device_states()
        for state in states:
            if state['transport'] != 'app':
                continue
            connection = connections.get(state['connection_uuid'])
            if connection is None:
                continue
            for channel in ('A', 'B'):
                key = self._control_key(state, channel)
                guard = self.feedback_guards.get(key)
                if guard is None:
                    self.feedback_guards[key] = (guard := OutputFeedback())
                    if state.get('reported_strength', {}).get(channel, 0):
                        guard.stop(now)
                guard.observe(state.get('reported_strength', {}).get(channel), state.get('reported_strength_at', {}).get(channel), state.get('reported_strength_revision', {}).get(channel))
                (previous_fault, previous_target) = (guard.fault, guard.target)
                reason = guard.check(now)
                if guard.fault and (not previous_fault):
                    logger.error('输出反馈保护：主机 {} 通道 {}，目标 {}，反馈 {}：{}', state['slot_id'], channel, previous_target, guard.reported, guard.fault)
                if not reason:
                    continue
                if not guard.fault:
                    logger.debug('输出反馈归零：主机 {} 通道 {}：{}', state['slot_id'], channel, reason)
                control = self.controls.get(key)
                if control is not None and 'inputs' in control and (not guard.fault):
                    control.update(calculated=0, target=0, output=0, frame='0A0A0A0A00000000', cleared=True)
                else:
                    self.controls.pop(key, None)
                if key in self.modulations:
                    self.modulations[key].output_active = False
                destination = {'slot_id': state['slot_id']} if connection.protocol_version == 'v4' else {}
                if key not in self._guard_clear_tasks:
                    self._guard_clear_tasks[key] = asyncio.create_task(self._guard_clear(key, guard, connection, channel, state['device_kind'], destination))
        await asyncio.sleep(0)

    async def _guard_clear(self, key, guard, connection, channel, kind, destination):
        try:
            try:
                await asyncio.wait_for(connection.clear_wave(channel, device_kind=kind, **destination), 1)
            except Exception as exc:
                guard.fault = guard.fault or '归零发送失败，通道已锁定'
                logger.warning('输出反馈归零未确认：主机 {} 通道 {}：{}', key[2], channel, exc)
        finally:
            self._guard_clear_tasks.pop(key, None)

    async def supervise_feedback(self):
        while True:
            await asyncio.sleep(0.05)
            try:
                await self.feedback_check()
            except Exception as exc:
                self.paused = True
                logger.error('输出反馈监督异常，已暂停输出：{}', exc)
                try:
                    await self.emergency_stop()
                except Exception as stop_error:
                    logger.error('监督异常后的归零未确认：{}', stop_error)
                await asyncio.sleep(1)

    def reset_feedback_faults(self):
        states = self.device_states()
        for state in states:
            for channel in ('A', 'B'):
                guard = self.feedback_guards.get(self._control_key(state, channel))
                if guard:
                    guard.observe(state.get('reported_strength', {}).get(channel), state.get('reported_strength_at', {}).get(channel), state.get('reported_strength_revision', {}).get(channel))
        if self._guard_clear_tasks:
            raise RuntimeError('归零操作尚未完成，请稍后恢复。')
        for guard in self.feedback_guards.values():
            if guard.fault:
                if guard.reported != 0 or not guard.confirmed:
                    raise RuntimeError('设备反馈尚未归零，请先在 App 归零或重新连接。')
        self.feedback_guards.clear()

    async def connect(self, kind):
        config = self.config(kind)
        if config['mode'] != 'bluetooth' or not config['address']:
            raise ValueError('先选择蓝牙设备并保存配置。')
        await self.disconnect(kind)
        if any((host.address == config['address'] and host.connected for host in self.hosts.values())):
            raise ValueError('此蓝牙设备已被另一个通道占用。')
        host = BLEHost(kind, config['model'], config['address'], self.settings)
        self.hosts[kind] = host
        try:
            await host.connect()
        except Exception as exc:
            host.error = str(exc)
            raise

    async def disconnect(self, kind):
        for state in self.device_states():
            if state['device_kind'] == kind:
                for channel in ('A', 'B'):
                    self.controls.pop(self._control_key(state, channel), None)
        host = self.hosts.get(kind)
        if host:
            await host.close()

    async def apply_settings(self, settings):
        previous = self.settings
        for (kind, host) in tuple(self.hosts.items()):
            old = previous.get('connections', DEFAULT_SETTINGS['connections'])[kind]
            new = settings.get('connections', DEFAULT_SETTINGS['connections'])[kind]
            if old != new:
                await host.close()
                self.hosts.pop(kind, None)
            else:
                await host.apply_settings(settings)
        self.settings = settings

    async def emergency_stop(self):
        self.paused = True
        self.controls.clear()
        errors = []
        for kind in ('coyote', 'opossum'):
            for channel in ('A', 'B'):
                try:
                    await self.broadcast_clear_wave(channel, kind)
                except Exception as exc:
                    errors.append(str(exc))
                    continue
        for connection in srv.get_ws_connections():
            getter = getattr(connection, 'get_device_states', None)
            if getter:
                for state in getter():
                    if self.config(state['device_kind'])['mode'] != 'app':
                        continue
                    for channel in ('A', 'B'):
                        try:
                            await connection.set_strength(channel, value=0, slot_id=state['slot_id'])
                        except Exception as exc:
                            errors.append(str(exc))
                            continue
                continue
                continue
            if getattr(connection, 'bound', False) and self.config('coyote')['mode'] == 'app':
                for channel in ('A', 'B'):
                    try:
                        await connection.set_strength(channel, value=0)
                    except Exception as exc:
                        errors.append(str(exc))
                        continue
        if errors:
            raise RuntimeError('停止发送；部分设备归零未确认：' + '; '.join(errors))

    async def close(self):
        self.paused = True
        self.controls.clear()
        self.modulations.clear()
        self.feedback_guards.clear()
        pending = tuple(self._guard_clear_tasks.values())
        for task in pending:
            task.cancel()
        await asyncio.gather(*pending, return_exceptions=True)
        await asyncio.gather(*(host.close() for host in self.hosts.values()), return_exceptions=True)

    def device_states(self):
        result = []
        for connection in srv.get_ws_connections():
            states = connection_device_states(connection, default_name='郊狼') if hasattr(connection, 'get_device_states') or getattr(connection, 'bound', False) else ()
            result.extend(({**state, 'transport': 'app', 'connection_uuid': connection.uuid} for state in states if self.config(state['device_kind'])['mode'] == 'app'))
        result.extend(({**host.snapshot(), 'generation': id(host)} for (kind, host) in self.hosts.items() if host.connected if self.config(kind)['mode'] == 'bluetooth'))
        live = {self._control_key(state, channel) for state in result for channel in ('A', 'B')}
        self.controls = {key: record for (key, record) in self.controls.items() if key in live}
        self.modulations = {key: value for (key, value) in self.modulations.items() if key in live}
        self.feedback_guards = {key: value for (key, value) in self.feedback_guards.items() if key in live}
        for state in result:
            state['output_feedback'] = {channel: {'fault': guard.fault, 'expected_register': guard.target, 'reported_register': guard.reported, 'confirmed': guard.confirmed} for channel in ('A', 'B') if (guard := self.feedback_guards.get(self._control_key(state, channel))) is not None}
            state['control'] = {channel: {name: value for (name, value) in self.controls.get(self._control_key(state, channel), {}).items() if name not in ('envelope', 'time', 'inputs')} for channel in ('A', 'B')}
        return tuple(result)
    scan = staticmethod(scan_hosts)
