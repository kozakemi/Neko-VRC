"""Reviewed source patches for the exact upstream v2.0.3 bytecode baseline.

The other upstream modules are preserved as bytecode, not replaced with the
older public source tree. install() is idempotent and does not start services.
"""

import functools
import inspect
import time

from srv.output_trace import (
    output_trace, configure_output_trace, close_output_trace, trace_status,
)

_installed = False
_originals = {}


def config_snapshot(settings):
    # Do not log API credentials or the whole settings document.
    return {key: settings.get(key) for key in ('dglab3', 'connections')}


def _replace(owner, name, replacement):
    original = getattr(owner, name)
    _originals[(owner, name)] = original
    setattr(owner, name, functools.wraps(original)(replacement))
    return original


def patch_ble():
    from srv.connector import bluetooth as module
    Host = module.BLEHost

    async def write_output(self, a, b, target, force=False):
        # limits() is the upstream effective carrier cap: it includes the
        # user's explicit modulation/response plan. Preserve that contract.
        limits = self.limits()
        requested = dict(target)
        target = {c: max(0, min(int(target[c]), limits[c])) for c in ('A', 'B')}
        if self.model == 'coyote3':
            now = time.monotonic()
            pending = self._coyote_pending
            needs_report = force or target != self.commanded or any(
                self.reported_strength[c] != target[c] for c in ('A', 'B'))
            decrease = any(target[c] < self.commanded[c] for c in ('A', 'B'))
            # v2.0.3 only bypassed a pending sequence when target == 0.
            # Every decrease (including a lowered live cap) must bypass it.
            request = needs_report and (
                pending is None or now - pending[1] >= 0.5 or decrease or force)
            sequence = 0
            change = pending is None or request
            if request:
                output_trace('ble.strength_request', host=self.address,
                             requested=requested, target=target,
                             commanded=self.commanded, reported=self.reported_strength,
                             limits=limits, hardware_limits=self.hardware_limits(),
                             decrease=decrease, force=force, previous_pending=pending)
                self._coyote_sequence = self._coyote_sequence % 15 + 1
                sequence = self._coyote_sequence
                self._coyote_pending = (sequence, now)
            if not change:
                target = dict(self.commanded)
            await self._write(module.coyote_packet(
                a, b, target['A'], target['B'], sequence, change))
        elif self.model == 'opossum':
            if force or target != self.commanded or self.feedback != target:
                await self._write(module.opossum_strength(target['A'], target['B']))
            await self._write(module.opossum_packet(a, b))
        else:
            # Preserve the v2.0.3 Coyote 2 feedback rule (unknown is not a mismatch).
            mismatch = any(self.reported_strength[c] is not None and
                           self.reported_strength[c] != target[c] for c in ('A', 'B'))
            if force or target != self.commanded or mismatch:
                await self._write(module.v2_strength(target['A'], target['B']), module.V2_STRENGTH_UUID)
            await self._write(module.v2_wave(a), module.V2_WAVE_UUID['A'])
            await self._write(module.v2_wave(b), module.V2_WAVE_UUID['B'])
        self.commanded = dict(target)
        self.sent_frames = {'A': a, 'B': b}

    _replace(Host, '_write_output', write_output)

    original_write = Host._write
    @functools.wraps(original_write)
    async def write(self, data, *args, **kwargs):
        started = time.perf_counter()
        output_trace('ble.tx', key=(self.address, bytes(data[:1])), interval=1,
                     change=bytes(data[:4]), host=self.address, model=self.model,
                     raw=bytes(data).hex(), characteristic=args[0] if args else kwargs.get('characteristic', module.WRITE_UUID),
                     commanded=self.commanded)
        try:
            return await original_write(self, data, *args, **kwargs)
        except Exception as exc:
            output_trace('ble.write_error', host=self.address, raw=bytes(data).hex(), error=repr(exc))
            raise
        finally:
            output_trace('ble.write_completed', key=self.address, interval=1,
                         host=self.address, elapsed_ms=(time.perf_counter() - started) * 1000)
    _replace(Host, '_write', write)

    original_notify = Host._notify
    def notify(self, sender, data):
        output_trace('ble.rx', key=self.address, interval=1, change=bytes(data[:20]),
                     host=self.address, model=self.model, raw=bytes(data[:40]).hex(), length=len(data))
        result = original_notify(self, sender, data)
        limits = self.limits()
        output_trace('ble.feedback', key=self.address, interval=1,
                     change=tuple(self.reported_strength.values()), host=self.address,
                     reported=self.reported_strength, commanded=self.commanded,
                     limits=limits, hardware_limits=self.hardware_limits(),
                     over_limit=any(v is not None and v > limits[c]
                                    for c, v in self.reported_strength.items()))
        return result
    _replace(Host, '_notify', notify)

    original_apply = Host.apply_settings
    async def apply(self, settings):
        before = self.limits()
        output_trace('ble.limits_change_requested', host=self.address, before=before,
                     settings=config_snapshot(settings), pending=self._coyote_pending)
        result = await original_apply(self, settings)
        output_trace('ble.limits_changed', host=self.address, before=before,
                     after=self.limits(), hardware_limits=self.hardware_limits(), commanded=self.commanded)
        return result
    _replace(Host, 'apply_settings', apply)

    original_tick = Host.tick
    async def tick(self, *args, **kwargs):
        result = await original_tick(self, *args, **kwargs)
        output_trace('ble.output', key=self.address, interval=1,
                     host=self.address, limits=self.limits(), commanded=self.commanded,
                     reported=self.reported_strength, frames=self.frames)
        return result
    _replace(Host, 'tick', tick)


def patch_app():
    from srv.connector.coyotev4ws import DGV4Connection as Connection
    original_strength = Connection.set_strength

    async def strength(self, channel='A', mode='2', value=0, force=False, slot_id=None, valid=None):
        channel = self._validate_channel(channel)
        state = self.device_states.get(slot_id) if slot_id is not None else None
        if state is not None:
            upper = self.get_upper_strength(channel, slot_id=slot_id)
            previous = state['strength'][channel]
            output_trace('app.strength_decision', connection=self.uuid, slot=slot_id,
                         channel=channel, mode=mode, requested=value, previous_target=previous,
                         reported=state['reported_strength'].get(channel),
                         previous_pending=state['pending_strength'].get(channel), upper=upper,
                         control_cap=self.control_caps.get((slot_id, channel)),
                         control_gain=self.control_gains.get((slot_id, channel), 1), force=force)
        # Retain upstream pending-target, send-epoch and deadline checks.
        return await original_strength(self, channel, mode, value, force, slot_id, valid)
    _replace(Connection, 'set_strength', strength)

    original_send = Connection._send_frame
    async def send(self, frame, valid=None):
        data = frame.get('data', {}) if isinstance(frame, dict) else {}
        request_id = data.get('reqId') if isinstance(data, dict) else None
        operation = data.get('data') if isinstance(data, dict) else None
        history = getattr(self, '_trace_requests', None)
        if history is None:
            history = self._trace_requests = {}
        if request_id:
            if len(history) >= 256:
                history.pop(next(iter(history)))
            history[request_id] = (time.perf_counter(), operation)
        output_trace('app.tx_attempt', connection=self.uuid, request_id=request_id, frame=frame)
        try:
            result = await original_send(self, frame, valid)
        except Exception as exc:
            output_trace('app.send_error', connection=self.uuid, request_id=request_id, error=repr(exc))
            raise
        output_trace('app.tx_result', connection=self.uuid, request_id=request_id, result=result)
        return result
    _replace(Connection, '_send_frame', send)

    original_data = Connection._handle_data
    def handle(self, data):
        if isinstance(data, dict) and data.get('t') == 'resp':
            request_id = data.get('reqId')
            pending = getattr(self, '_trace_requests', {}).pop(request_id, None) if isinstance(request_id, str) else None
            output_trace('app.response', connection=self.uuid, response=data,
                         operation=pending[1] if pending else None,
                         elapsed_ms=(time.perf_counter() - pending[0]) * 1000 if pending else None)
        else:
            output_trace('app.rx', key=self.uuid, interval=1, connection=self.uuid, data=data)
        return original_data(self, data)
    _replace(Connection, '_handle_data', handle)

    original_update = Connection._update_device_state
    def update(self, state, device, feedback_channels):
        result = original_update(self, state, device, feedback_channels)
        for channel in ('A', 'B'):
            upper = self.get_upper_strength(channel, slot_id=state['slot_id'])
            reported = state['reported_strength'].get(channel)
            channel_state = (device.get('slotState') or {}).get('channel' + channel) or {}
            output_trace('app.channel_feedback', key=(self.uuid, state['slot_id'], channel),
                         interval=1, change=(reported, upper, repr(channel_state)),
                         connection=self.uuid, slot=state['slot_id'], channel=channel,
                         observed=channel in feedback_channels, reported=reported, upper=upper,
                         pending=state['pending_strength'].get(channel),
                         channel_state=channel_state, over_limit=reported is not None and reported > upper)
        return result
    _replace(Connection, '_update_device_state', update)

    from srv.connector.coyotev3ws import DGConnection
    original_v3 = DGConnection.set_strength
    async def v3(self, channel='A', mode='2', value=0, force=False, valid=None):
        channel = self._validate_channel(channel)
        upper = self.get_upper_strength(channel)
        # force is still allowed to send absolute zero, never a value above cap.
        if mode == '2':
            if not force and not 0 <= int(value) <= 200:
                raise ValueError('Strength must be between 0 and 200.')
            value = max(0, min(int(value), upper))
        output_trace('app.v3.strength_decision', connection=self.uuid, channel=channel,
                     mode=mode, requested=value, upper=upper, previous=self.strength.get(channel), force=force)
        return await original_v3(self, channel, mode, value, force, valid)
    _replace(DGConnection, 'set_strength', v3)


def patch_lifecycle():
    import shocking_vrchat as core
    original_config = core.config_init
    def config(*args, **kwargs):
        result = original_config(*args, **kwargs)
        if core.RUN_LOG_PATH is not None:
            configure_output_trace(core.RUN_LOG_PATH.parent)
            output_trace('config.initial', settings=config_snapshot(core.SETTINGS),
                         recovery_baseline='upstream-v2.0.3-0a528b28')
        return result
    _replace(core, 'config_init', config)

    from srv.desktop_backend import BackendAPI
    original_save = BackendAPI.save
    def save(self, settings, basic):
        output_trace('config.apply_requested', settings=config_snapshot(settings))
        try:
            result = original_save(self, settings, basic)
        except Exception as exc:
            output_trace('config.apply_failed', error=repr(exc))
            raise
        output_trace('config.applied', settings=config_snapshot(core.SETTINGS))
        return result
    _replace(BackendAPI, 'save', save)
    original_state = BackendAPI.state
    def state(self):
        result = original_state(self)
        result['output_trace'] = trace_status()
        return result
    _replace(BackendAPI, 'state', state)
    original_close = BackendAPI.close
    def close(self):
        try:
            return original_close(self)
        finally:
            close_output_trace()
    _replace(BackendAPI, 'close', close)

    from srv.device_router import DeviceRouter
    original_control = DeviceRouter._broadcast_control
    signature = inspect.signature(original_control)
    async def control(self, *args, **kwargs):
        fields = signature.bind(self, *args, **kwargs).arguments
        output_trace('output.envelope', key=(fields.get('device_kind'), fields.get('channel')),
                     interval=0.5, **{k: v for k, v in fields.items() if k != 'self'})
        return await original_control(self, *args, **kwargs)
    _replace(DeviceRouter, '_broadcast_control', control)
    original_stop = DeviceRouter.emergency_stop
    async def stop(self):
        output_trace('output.emergency_stop')
        try:
            result = await original_stop(self)
        except Exception as exc:
            output_trace('output.emergency_stop_failed', error=repr(exc))
            raise
        output_trace('output.emergency_stop_completed')
        return result
    _replace(DeviceRouter, 'emergency_stop', stop)


def install():
    global _installed
    if _installed:
        return
    patch_ble()
    patch_app()
    patch_lifecycle()
    _installed = True
