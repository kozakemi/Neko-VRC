"""DG-LAB Socket V4 adapter for all supported slots reported by one App.

The desktop application acts as the V4 controller and relay endpoint.  One
App connection can expose multiple Coyote and Opossum hosts; every host keeps
independent strength state and receives operations addressed to its slot ID.
"""
import asyncio
import json
import secrets
import time
from loguru import logger
from srv import add_ws_connection, remove_ws_connection
from srv.waveform import normalize_socket_frame
COYOTE_DEVICE_TYPES = {'COYOTE_020', 'COYOTE_030'}
OPOSSUM_DEVICE_TYPES = {'OVC_1'}
SUPPORTED_DEVICE_TYPES = COYOTE_DEVICE_TYPES | OPOSSUM_DEVICE_TYPES

def _device_kind(device_type):
    if device_type in COYOTE_DEVICE_TYPES:
        return 'coyote'
    if device_type in OPOSSUM_DEVICE_TYPES:
        return 'opossum'

def _merge_dict(current, patch):
    if not (isinstance(current, dict) and isinstance(patch, dict)):
        return patch
    merged = dict(current)
    for (key, value) in patch.items():
        merged[key] = _merge_dict(current.get(key), value)
    return merged

class DGV4Connection:
    protocol_version = 'v4'

    def __init__(self, ws_connection, settings):
        self.ws_conn = ws_connection
        self.SETTINGS = settings
        self.master_uuid = str(settings['ws']['master_uuid'])
        self.uuid = secrets.token_hex(4)
        self.strength = {'A': 0, 'B': 0}
        self.strength_max = {'A': 200, 'B': 200}
        self.strength_limits = {'coyote': {'A': settings['dglab3']['coyote']['channel_a']['strength_limit'], 'B': settings['dglab3']['coyote']['channel_b']['strength_limit']}, 'opossum': {'A': settings['dglab3']['opossum']['channel_a']['strength_limit'], 'B': settings['dglab3']['opossum']['channel_b']['strength_limit']}}
        self.strength_limit = self.strength_limits['coyote']
        self.devices = {}
        self.device_states = {}
        self.slot_id = None
        self.device_type = None
        self.device_name = None
        self._request_counter = 0
        self._send_lock = asyncio.Lock()
        self._pending_requests = {}
        self._last_request_ack = None
        self._active_outputs = set()
        self._output_epochs = {}
        self._output_epoch_serial = 0
        self._output_deadlines = {}
        self._idle_outputs = set()
        self.control_gains = {}
        self.control_caps = {}
        self._attached_at = time.perf_counter()
        add_ws_connection(self)

    @staticmethod
    def _validate_channel(channel):
        channel = str(channel).upper()
        if channel not in ('A', 'B'):
            raise ValueError(f'Invalid channel: {channel}')
        return channel

    def is_device_ready(self, device_kind=None):
        if device_kind is None:
            return bool(self.device_states)
        return any((state['device_kind'] == device_kind for state in self.device_states.values()))

    def get_upper_strength(self, channel='A', slot_id=None, device_kind=None):
        channel = self._validate_channel(channel)
        state = self.device_states.get(slot_id) if slot_id else None
        if state is None:
            state = next((item for item in self.device_states.values() if device_kind is None or item['device_kind'] == device_kind), None)
        if state is None:
            return 0
        limit = self.strength_limits[state['device_kind']][channel]
        gain = getattr(self, 'control_gains', {}).get((state['slot_id'], channel), 1.0)
        return min(200, state['strength_max'][channel], round(limit * gain), getattr(self, 'control_caps', {}).get((state['slot_id'], channel), 200))

    def set_control_gain(self, channel, gain, slot_id=None):
        self.control_gains[slot_id, channel] = min(2.0, max(1.0, gain))
        state = self.device_states[slot_id]
        self.control_caps[slot_id, channel] = round(self.strength_limits[state['device_kind']][channel] * self.control_gains[slot_id, channel])

    def set_control_cap(self, channel, cap, slot_id=None):
        state = self.device_states[slot_id]
        base = self.strength_limits[state['device_kind']][channel]
        self.control_caps[slot_id, channel] = min(200, state['strength_max'][channel], max(0, round(cap)))
        self.control_gains[slot_id, channel] = self.control_caps[slot_id, channel] / base if base else 1.0

    def get_device_states(self):
        from srv.diagnostics import websocket_latency
        latency = websocket_latency(self.ws_conn, self._last_request_ack)
        result = []
        for state in self.device_states.values():
            result.append({**state, 'strength': dict(state['strength']), 'reported_strength': dict(state['reported_strength']), 'reported_strength_at': dict(state['reported_strength_at']), 'reported_strength_revision': dict(state['reported_strength_revision']), 'pending_strength': dict(state['pending_strength']), 'channel_output_ready': dict(state['channel_output_ready']), 'strength_max': dict(state['strength_max']), 'communication_latency': latency, 'upper_strength': {channel: self.get_upper_strength(channel, slot_id=state['slot_id']) for channel in ('A', 'B')}})
        return tuple(result)

    async def _send_frame(self, frame, valid=None):
        started = time.perf_counter()
        message = json.dumps(frame, ensure_ascii=False, separators=(',', ':'))
        logger.debug('V4 ID {}, SENDING {}', self.uuid, message)
        async with self._send_lock:
            if valid is not None and (not valid()):
                return False
            await asyncio.wait_for(self.ws_conn.send(message), 0.5)
        from srv.diagnostics import record_latency
        record_latency('app.websocket_send', started)
        return True

    async def _send_request(self, method, data=None, valid=None):
        if method == 'device.op' and (not isinstance(data, dict) or data.get('s') not in self.device_states):
            return False
        if method == 'device.op.clear' and isinstance(data, dict) and (data.get('s') not in self.device_states):
            return False
        self._request_counter += 1
        request = {'t': 'req', 'reqId': f'{self.uuid}-{self._request_counter}', 'm': method}
        if data is not None:
            request['data'] = data
        now = time.perf_counter()
        self._pending_requests = {key: value for (key, value) in self._pending_requests.items() if now - value[0] < 60}
        if len(self._pending_requests) >= 256:
            self._pending_requests.pop(next(iter(self._pending_requests)))
        self._pending_requests[request['reqId']] = (now, method)
        try:
            sent = await self._send_frame({'type': 'message', 'data': request}, valid=valid)
        except BaseException:
            self._pending_requests.pop(request['reqId'], None)
            raise
        if not sent:
            self._pending_requests.pop(request['reqId'], None)
        return sent

    def _replace_devices(self, devices):
        was_empty = not self.device_states
        self.devices = {device['slotId']: dict(device) for device in devices if isinstance(device, dict) if isinstance(device.get('slotId'), str)}
        self._refresh_device_states(reset_all=True)
        if was_empty and self.device_states:
            from srv.diagnostics import record_latency
            record_latency('app.attach_to_device_snapshot', self._attached_at)

    def _patch_devices(self, added, removed):
        reset_slots = set()
        for device in added:
            if isinstance(device, dict) and isinstance(device.get('slotId'), str):
                self.devices[device['slotId']] = dict(device)
                reset_slots.add(device['slotId'])
        for slot_id in removed:
            if isinstance(slot_id, str):
                self.devices.pop(slot_id, None)
        self._refresh_device_states(reset_slots=reset_slots)

    def _patch_slots(self, slots):
        strength_updates = {}
        for patch in slots:
            if not isinstance(patch, dict):
                continue
            slot_id = patch.get('slotId')
            if slot_id not in self.devices:
                continue
            self.devices[slot_id] = _merge_dict(self.devices[slot_id], patch)
            props = patch.get('props') or {}
            if isinstance(props, dict):
                strength_updates.setdefault(slot_id, set()).update((channel for channel in ('A', 'B') if f'intensity{channel}' in props))
        self._refresh_device_states(strength_updates=strength_updates)

    def _refresh_device_states(self, reset_all=False, reset_slots=None, strength_updates=None):
        reset_slots = set(reset_slots or ())
        previous = self.device_states
        current = {}
        for (slot_id, device) in self.devices.items():
            device_type = device.get('type')
            device_kind = _device_kind(device_type)
            if device_kind is None or not (device.get('slotState') or {}).get('hasDevice', True):
                continue
            else:
                old_state = previous.get(slot_id)
                reset = reset_all or slot_id in reset_slots or old_state is None or (old_state['device_type'] != device_type)
                if reset:
                    state = {'slot_id': slot_id, 'device_type': device_type, 'device_kind': device_kind, 'device_name': device.get('name'), 'strength': {'A': 0, 'B': 0}, 'reported_strength': {'A': None, 'B': None}, 'reported_strength_at': {}, 'reported_strength_revision': {'A': 0, 'B': 0}, 'pending_strength': {'A': None, 'B': None}, 'strength_max': {'A': 200, 'B': 200}, 'channel_output_ready': {'A': None, 'B': None}, 'generation': getattr(self, '_state_generation', 0) + 1}
                    self._state_generation = state['generation']
                    for channel in ('A', 'B'):
                        self._active_outputs.discard((slot_id, channel))
                        self._output_epoch_serial += 1
                        self._output_epochs[slot_id, channel] = self._output_epoch_serial
                        self._output_deadlines.pop((slot_id, channel), None)
                        getattr(self, 'control_gains', {}).pop((slot_id, channel), None)
                        getattr(self, 'control_caps', {}).pop((slot_id, channel), None)
                else:
                    state = old_state
                    state['device_name'] = device.get('name')
                self._update_device_state(state, device, feedback_channels=('A', 'B') if reset else (strength_updates or {}).get(slot_id, ()))
                current[slot_id] = state
        previous_ids = {(slot, state['device_type']) for (slot, state) in previous.items()}
        current_ids = {(slot, state['device_type']) for (slot, state) in current.items()}
        self.device_states = current
        for slot in current:
            if slot in previous and current[slot].get('generation') != previous[slot].get('generation'):
                for channel in ('A', 'B'):
                    self._active_outputs.discard((slot, channel))
                    getattr(self, 'control_gains', {}).pop((slot, channel), None)
                    getattr(self, 'control_caps', {}).pop((slot, channel), None)
        self._output_epochs = {key: value for (key, value) in self._output_epochs.items() if key[0] in current}
        self._output_deadlines = {key: value for (key, value) in self._output_deadlines.items() if key[0] in current}
        self._active_outputs.intersection_update(((slot, channel) for slot in current for channel in ('A', 'B')))
        self._idle_outputs.intersection_update(((slot, channel) for slot in current for channel in ('A', 'B')))
        if reset_all:
            self._idle_outputs.clear()
        self._sync_primary_device()
        for (slot_id, device_type) in current_ids - previous_ids:
            state = current[slot_id]
            logger.info('V4 设备已就绪：{} ({}, {})', slot_id, device_type, state['device_name'] or '未命名')
        for (slot_id, _device_type) in previous_ids - current_ids:
            logger.warning('V4 设备已断开：{}', slot_id)
        return None

    def _sync_primary_device(self):
        primary = next((state for state in self.device_states.values() if state['device_kind'] == 'coyote'), next(iter(self.device_states.values()), None))
        if primary is None:
            self.slot_id = None
            self.device_type = None
            self.device_name = None
            self.strength = {'A': 0, 'B': 0}
            self.strength_max = {'A': 200, 'B': 200}
            return
        self.slot_id = primary['slot_id']
        self.device_type = primary['device_type']
        self.device_name = primary['device_name']
        self.strength = primary['strength']
        self.strength_max = primary['strength_max']

    def _update_device_state(self, state, device, feedback_channels=('A', 'B')):
        props = device.get('props') or {}
        slot_state = device.get('slotState') or {}
        for channel in ('A', 'B'):
            strength = props.get(f'intensity{channel}')
            if channel in feedback_channels and isinstance(strength, (int, float)):
                reported = max(0, min(200, int(strength)))
                state['reported_strength'][channel] = reported
                state['reported_strength_at'][channel] = time.monotonic()
                state['reported_strength_revision'][channel] += 1
                pending = state['pending_strength'][channel]
                if pending is None or reported == pending:
                    state['strength'][channel] = reported
                    state['pending_strength'][channel] = None
            channel_state = slot_state.get(f'channel{channel}') or {}
            status = props.get(f'channel{channel}Status')
            output_ready = None
            if state['device_type'] == 'COYOTE_030' and type(status) is int:
                if 0 <= status <= 4:
                    output_ready = status == 2
                elif state['device_kind'] == 'opossum' and type(status) is bool:
                    output_ready = status
            if channel_state.get('isMuted') is True:
                output_ready = False
            state['channel_output_ready'][channel] = output_ready
            maximum = channel_state.get('intensityMax')
            if state['device_kind'] == 'coyote' and isinstance(maximum, (int, float)):
                state['strength_max'][channel] = max(0, min(200, int(maximum)))

    def _handle_data(self, data):
        if not isinstance(data, dict):
            return False
        if data.get('t') == 'ev':
            event = data.get('ev')
            if event == 'devices.snapshot':
                self._replace_devices(data.get('devices') or [])
                return True
            if event == 'devices.patch':
                self._patch_devices(data.get('added') or [], data.get('removed') or [])
                return True
            if event == 'slots.patch':
                self._patch_slots(data.get('slots') or [])
                return True
            return False
        if data.get('t') == 'resp':
            request_id = data.get('reqId')
            pending = self._pending_requests.pop(request_id, None) if isinstance(request_id, str) else None
            if pending:
                from srv.diagnostics import record_latency
                milliseconds = record_latency('app.request_ack.' + pending[1], pending[0])
                self._last_request_ack = (milliseconds, time.perf_counter())
            result = data.get('result')
            if isinstance(result, dict) and isinstance(result.get('devices'), list):
                self._replace_devices(result['devices'])
                return True
        return False

    async def _sync_strength_limits(self):
        for (slot_id, state) in tuple(self.device_states.items()):
            if state['device_kind'] != 'coyote':
                continue
            for channel in ('A', 'B'):
                if (slot_id, channel) not in self._active_outputs:
                    if (slot_id, channel) not in self._idle_outputs or state['strength'][channel] != 0:
                        await self.clear_wave(channel, slot_id=slot_id)
                    continue
                await self.set_strength(channel, mode='2', value=self.get_upper_strength(channel, slot_id=slot_id), slot_id=slot_id, valid=lambda s=slot_id, c=channel, e=self._output_epochs.get((slot_id, channel), 0): self._wave_current(s, c, e))

    async def _handle_message(self, raw_message):
        if isinstance(raw_message, bytes):
            raw_message = raw_message.decode('utf-8')
        try:
            frame = json.loads(raw_message)
        except (UnicodeDecodeError, json.JSONDecodeError):
            logger.warning('V4 忽略无法解析的 WebSocket 消息。')
            return
        if not isinstance(frame, dict):
            return
        frame_type = frame.get('type')
        if frame_type == 'message':
            if self._handle_data(frame.get('data')):
                await self._sync_strength_limits()
                return
            return
        if frame_type == 'ping':
            await self._send_frame({'type': 'pong', 'ts': int(time.time() * 1000)})
            return
        if frame_type not in ('pong', 'heartbeat'):
            logger.debug('V4 忽略未知帧类型：{}', frame_type)

    async def _heartbeat(self):
        while True:
            await asyncio.sleep(30)
            await self._send_frame({'type': 'heartbeat'})

    async def serve(self):
        self._attached_at = time.perf_counter()
        logger.info('V4 App 已连接，连接 ID：{}', self.uuid)
        heartbeat_task = None
        try:
            await self._send_frame({'type': 'hello', 'clientId': self.uuid})
            await self._send_frame({'type': 'controller_attached', 'clientId': self.master_uuid})
            await self._send_request('devices.get')
            heartbeat_task = asyncio.create_task(self._heartbeat())
            async for message in self.ws_conn:
                await self._handle_message(message)
        finally:
            if heartbeat_task is not None:
                heartbeat_task.cancel()
                await asyncio.gather(heartbeat_task, return_exceptions=True)
            self._pending_requests.clear()
            remove_ws_connection(self)
            logger.info('V4 App 已断开，连接 ID：{}', self.uuid)

    async def set_strength(self, channel='A', mode='2', value=0, force=False, slot_id=None, valid=None):
        channel = self._validate_channel(channel)
        if valid is not None and (not valid()):
            return False
        if slot_id is None:
            for target_slot in tuple(self.device_states):
                await self.set_strength(channel, mode=mode, value=value, force=force, slot_id=target_slot)
            return
        state = self.device_states.get(slot_id)
        if state is None:
            return
        value = int(value)
        if not force:
            if not 0 <= value <= 200:
                raise ValueError('Strength must be between 0 and 200.')
        upper = self.get_upper_strength(channel, slot_id=slot_id)
        channel_index = 0 if channel == 'A' else 1
        if mode == '2':
            target = max(0, min(value, upper))
            delta = target - state['strength'][channel]
        elif mode == '1':
            delta = abs(value)
            target = min(upper, state['strength'][channel] + delta)
            delta = target - state['strength'][channel]
        elif mode == '0':
            delta = -abs(value)
            target = max(0, state['strength'][channel] + delta)
            delta = target - state['strength'][channel]
        else:
            raise ValueError(f'Invalid strength mode: {mode}')
        if delta == 0 and (not force or not mode == '2' or (not target == 0)):
            return
        previous = state['strength'][channel]
        state['strength'][channel] = target
        state['pending_strength'][channel] = target
        if target == 0 and mode == '2':
            operation = {'s': slot_id, 't': 7, 'c': channel_index, 'p': 1, 'v': 0}
        else:
            operation = {'s': slot_id, 't': 3, 'c': channel_index, 'p': 1, 'v': delta}
        if await self._send_request('device.op', operation, valid=valid):
            logger.info('V4 强度指令：主机 {}，通道 {}，反馈 {}，已发送目标 {} -> {}，类型 {}，数值 {}。', slot_id, channel, state['reported_strength'][channel], previous, target, operation['t'], operation['v'])

    async def set_strength_0_to_1(self, channel='A', value=0):
        value = float(value)
        if not 0 <= value <= 1:
            raise ValueError('Normalized strength must be between 0 and 1.')
        channel = self._validate_channel(channel)
        for slot_id in tuple(self.device_states):
            await self.set_strength(channel, mode='2', value=int(self.get_upper_strength(channel, slot_id=slot_id) * value), slot_id=slot_id)

    async def apply_settings(self, settings):
        """Update per-device caps while preserving the Socket connection."""
        previous_limits = self.strength_limits
        self.SETTINGS = settings
        self.strength_limits = {device_kind: {'A': settings['dglab3'][device_kind]['channel_a']['strength_limit'], 'B': settings['dglab3'][device_kind]['channel_b']['strength_limit']} for device_kind in ('coyote', 'opossum')}
        self.strength_limit = self.strength_limits['coyote']
        for (slot_id, state) in tuple(self.device_states.items()):
            for channel in ('A', 'B'):
                if previous_limits[state['device_kind']][channel] != self.strength_limits[state['device_kind']][channel] and (slot_id, channel) in self._active_outputs:
                    await self.set_strength(channel, value=self.get_upper_strength(channel, slot_id=slot_id), slot_id=slot_id, valid=lambda s=slot_id, c=channel, e=self._output_epochs.get((slot_id, channel), 0): self._wave_current(s, c, e))

    def _wave_current(self, slot, channel, epoch=None):
        key = (slot, channel)
        return key in self._active_outputs and (epoch is None or self._output_epochs.get(key, 0) == epoch) and (time.monotonic() < self._output_deadlines.get(key, float('-inf')))

    async def send_wave(self, channel='A', wavestr='[]', device_kind=None, slot_id=None, valid_until=None):
        channel = self._validate_channel(channel)
        if valid_until is not None and time.monotonic() >= valid_until:
            return False
        try:
            frames = json.loads(wavestr)
        except (TypeError, json.JSONDecodeError) as exc:
            raise ValueError('Invalid V4 waveform JSON.') from exc
        if frames:
            if not all((isinstance(frame, str) for frame in frames)):
                raise ValueError('V4 waveform must contain hexadecimal string frames.')
        sent = False
        for state in tuple(self.device_states.values()):
            if slot_id is not None and state['slot_id'] != slot_id:
                continue
            if device_kind is not None and state['device_kind'] != device_kind:
                continue
            key = (state['slot_id'], channel)
            epoch = self._output_epochs.get(key, 0)
            self._output_deadlines[key] = valid_until if valid_until is not None else time.monotonic() + max(0.35, len(frames) * 0.1 + 0.15)
            self._active_outputs.add(key)
            valid = lambda s=state['slot_id'], e=epoch: self._wave_current(s, channel, e)
            device_frames = [normalize_socket_frame(frame, state['device_type']) for frame in frames]
            if state['strength'][channel] > self.get_upper_strength(channel, slot_id=state['slot_id']):
                await self.set_strength(channel, mode='2', value=self.get_upper_strength(channel, slot_id=state['slot_id']), slot_id=state['slot_id'], valid=valid)
            operation = {'s': state['slot_id'], 't': 0, 'c': 0 if channel == 'A' else 1, 'p': 1, 'd': min(len(device_frames) * 100, max(0, int((valid_until - time.monotonic()) * 1000))) if valid_until is not None else len(device_frames) * 100, 'im': True, 'v': device_frames}
            self._active_outputs.add((state['slot_id'], channel))
            self._idle_outputs.discard((state['slot_id'], channel))
            try:
                if not await self._send_request('device.op', operation, valid=valid):
                    pass
                else:
                    await self.set_strength(channel, mode='2', value=self.get_upper_strength(channel, slot_id=state['slot_id']), slot_id=state['slot_id'], valid=valid)
                    sent = sent or valid()
                continue
            except Exception:
                self._active_outputs.discard((state['slot_id'], channel))
                raise
        return sent

    async def clear_wave(self, channel='A', device_kind=None, slot_id=None):
        channel = self._validate_channel(channel)
        for (target_slot, state) in tuple(self.device_states.items()):
            if slot_id is not None and target_slot != slot_id:
                continue
            if device_kind is not None and state['device_kind'] != device_kind:
                continue
            key = (target_slot, channel)
            self._output_epoch_serial += 1
            self._output_epochs[key] = self._output_epoch_serial
            self._output_deadlines.pop(key, None)
            self._active_outputs.discard((target_slot, channel))
            getattr(self, 'control_gains', {}).pop((target_slot, channel), None)
            getattr(self, 'control_caps', {}).pop((target_slot, channel), None)
            if state['device_kind'] == 'coyote':
                await self.set_strength(channel, mode='2', value=0, force=True, slot_id=target_slot)
            await self._send_request('device.op.clear', {'s': target_slot, 'c': 0 if channel == 'A' else 1})
            if state['device_kind'] == 'opossum':
                await self.set_strength(channel, mode='2', value=0, force=True, slot_id=target_slot)
            self._idle_outputs.add((target_slot, channel))
