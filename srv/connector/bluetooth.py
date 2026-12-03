"""Async BLE lifecycle with per-host scheduling, zero-on-connect and expiry."""
import asyncio
import json
import time
from loguru import logger
from .ble_protocol import BATTERY_UUID, MODELS, NOTIFY_UUID, V2_STRENGTH_UUID, V2_WAVE_UUID, WRITE_UUID, ZERO_FRAME, coyote_limits, coyote_packet, frame_bytes, opossum_display, opossum_packet, opossum_strength, v2_strength, v2_uuid, v2_wave

class BLEHost:
    """One physical host; only its scheduler writes paired A/B samples."""

    def __init__(self, kind, model, address, settings, client_factory=None):
        (self.kind, self.model, self.address) = (kind, model, address)
        self.settings = settings
        self.client_factory = client_factory
        self.client = None
        self.task = None
        self.lock = asyncio.Lock()
        self.connected = False
        self.error = ''
        self.battery = None
        self.feedback = {'A': 0, 'B': 0}
        self.reported_strength = {'A': None, 'B': None}
        self._coyote_sequence = 0
        self._coyote_pending = None
        self.commanded = {'A': 0, 'B': 0}
        self.sent_frames = {'A': ZERO_FRAME, 'B': ZERO_FRAME}
        self.frames = {'A': (ZERO_FRAME, 0), 'B': (ZERO_FRAME, 0)}
        self.display_supported = True
        self._closing = False
        self.communication_latency = None
        self.control_gains = {'A': 1.0, 'B': 1.0}
        self.control_caps = {}
        self._write_in_flight = None
        self._waveform_write_times = {}
        self._last_timing_warning = float('-inf')
        self._display_task = None
        self._display_dirty = False
        self._display_last_sent = None

    def limits(self):
        return {channel: min(200, self.control_caps.get(channel, 200), round(self.settings['dglab3'][self.kind][f'channel_{channel.lower()}']['strength_limit'] * self.control_gains[channel])) for channel in ('A', 'B')}

    def set_control_gain(self, channel, gain, slot_id=None):
        self.control_gains[channel] = min(2.0, max(1.0, gain))
        self.control_caps[channel] = round(self.settings['dglab3'][self.kind][f'channel_{channel.lower()}']['strength_limit'] * self.control_gains[channel])

    def set_control_cap(self, channel, cap, slot_id=None):
        base = self.settings['dglab3'][self.kind][f'channel_{channel.lower()}']['strength_limit']
        self.control_caps[channel] = min(200, max(0, round(cap)))
        self.control_gains[channel] = self.control_caps[channel] / base if base else 1.0

    def hardware_limits(self):
        from srv.channel_modulation import maximum_addition
        return {c: min(200, round(self.settings['dglab3'][self.kind][f'channel_{c.lower()}']['strength_limit'] * (1 + self.settings['dglab3'][self.kind][f'channel_{c.lower()}'].get('response', {}).get('boost_percent', 10) / 100)) + maximum_addition(self.settings['dglab3'][self.kind][f'channel_{c.lower()}'].get('modulation', {}))) for c in ('A', 'B')}

    def _disconnected(self, _client):
        self.connected = False
        self._display_dirty = False
        self._display_last_sent = None
        if self._display_task is not None:
            self._display_task.cancel()
        self.control_caps.clear()
        self.control_gains = {'A': 1.0, 'B': 1.0}
        self.communication_latency = None
        self.reported_strength = {'A': None, 'B': None}
        self._coyote_pending = None
        self.frames = {'A': (ZERO_FRAME, 0), 'B': (ZERO_FRAME, 0)}
        self.commanded = {'A': 0, 'B': 0}
        self.sent_frames = {'A': ZERO_FRAME, 'B': ZERO_FRAME}
        if not self._closing:
            self.error = '蓝牙已断开，请重新连接。'
            logger.warning('蓝牙连接断开：{} {} {}，待完成写入 {}。', self.kind, self.model, self.address, self._write_in_flight)

    def _battery(self, _sender, data):
        if len(data) == 1 and data[0] <= 100:
            self.battery = int(data[0])

    def _notify(self, _sender, data):
        if self.model == 'coyote3' and len(data) == 4 and (data[0] == 177):
            (a, b) = data[2:]
        elif self.model == 'opossum' and len(data) == 3 and (data[0] == 179):
            (a, b) = data[1:]
        elif self.model == 'coyote2' and len(data) == 3:
            value = int.from_bytes(data, 'little')
            (a, b) = ((value >> 11 & 2047) // 7, (value & 2047) // 7)
        else:
            return
        if a <= 200 and b <= 200:
            changed = self.feedback != {'A': a, 'B': b}
            self.feedback = {'A': a, 'B': b}
            self.reported_strength = dict(self.feedback)
            if self.model == 'coyote3' and self._coyote_pending and (data[1] == self._coyote_pending[0]):
                self._coyote_pending = None
            if changed:
                if self.model == 'opossum' and self.display_supported:
                    if self.connected:
                        if not self._closing:
                            self._display_dirty = True
                            if self._display_task is None or self._display_task.done():
                                self._display_task = asyncio.create_task(self._display_updates())

    async def _write(self, data, characteristic=WRITE_UUID):
        started = time.perf_counter()
        response = True
        services = getattr(self.client, 'services', None)
        if services is not None:
            char = services.get_characteristic(characteristic)
            if char is None:
                raise ValueError('蓝牙设备缺少所需特征。')
            response = 'write' in char.properties
            if not response:
                if 'write-without-response' not in char.properties or len(data) > char.max_write_without_response_size:
                    raise ValueError('设备不支持此蓝牙写入长度。')
        self._write_in_flight = {'characteristic': characteristic, 'bytes': len(data), 'response': response}
        try:
            try:
                await asyncio.wait_for(self.client.write_gatt_char(characteristic, data, response=response), 2)
            except Exception as exc:
                raise RuntimeError(f"{self.model} GATT {characteristic} ({len(data)}B, response={response}, timeout=2s): {type(exc).__name__}: {str(exc) or '无详细信息'}") from exc
        finally:
            self._write_in_flight = None
        from srv.diagnostics import record_latency
        milliseconds = record_latency(f'ble.{self.kind}.gatt_write', started)
        record_latency(f'ble.{self.kind}.{self.model}.{characteristic}.write', started)
        now = time.perf_counter()
        gap_ms = None
        if self.model == 'coyote2' and characteristic in V2_WAVE_UUID.values():
            previous = self._waveform_write_times.get(characteristic)
            self._waveform_write_times[characteristic] = now
            if previous is not None:
                gap_ms = (now - previous) * 1000
        if (milliseconds > 100 or (gap_ms is not None and gap_ms > 150)) and now - self._last_timing_warning >= 5:
            self._last_timing_warning = now
            logger.warning('蓝牙发送延迟：{} {}，特征 {}，response={}，本机写入 {:.1f}ms，同通道完成间隔 {}ms。', self.kind, self.model, characteristic, response, milliseconds, round(gap_ms, 1) if gap_ms is not None else '未知')
        self.communication_latency = {'kind': 'ble_write_response' if response else 'ble_write_enqueue', 'milliseconds': round(milliseconds, 2)}

    async def _update_display(self):
        try:
            async with self.lock:
                if self.connected and self.display_supported and (not self._closing):
                    latest = (self.feedback['A'], self.feedback['B'])
                    if latest != self._display_last_sent:
                        await self._write(opossum_display(*latest))
                        self._display_last_sent = latest
                return
        except Exception as exc:
            self.display_supported = False
            logger.warning('负鼠屏幕更新不可用：{}', exc)
            return

    async def _display_updates(self):
        """Coalesce feedback into one pending display write, never a task queue."""
        try:
            while self._display_dirty and self.connected and (not self._closing):
                self._display_dirty = False
                await self._update_display()
        finally:
            self._display_task = None

    async def connect(self):
        started = time.perf_counter()
        self._closing = False
        self._display_last_sent = None
        self.communication_latency = None
        self.reported_strength = {'A': None, 'B': None}
        self._coyote_pending = None
        if self.model not in ('coyote2', 'coyote3', 'opossum'):
            raise ValueError('蓝牙型号无效。')
        expected_kind = 'opossum' if self.model == 'opossum' else 'coyote'
        if self.kind != expected_kind:
            raise ValueError('蓝牙型号与通道不匹配。')
        if self.client_factory is None:
            from bleak import BleakClient, BleakScanner
            device = await BleakScanner.find_device_by_filter(lambda d, a: d.address.casefold() == self.address.casefold() and MODELS.get(a.local_name or d.name or '') == self.model, timeout=8)
            if device is None:
                raise RuntimeError('设备未广播或型号不匹配，请释放手机连接后重新扫描。')
            self.client_factory = BleakClient
            target = device
        else:
            target = self.address
        self.client = self.client_factory(target, disconnected_callback=self._disconnected, timeout=12)
        try:
            await self.client.connect()
            self.connected = True
            if self.model == 'opossum':
                self.display_supported = self.client.mtu_size >= len(opossum_display(0, 0)) + 3
            notify = V2_STRENGTH_UUID if self.model == 'coyote2' else NOTIFY_UUID
            await self.client.start_notify(notify, self._notify)
            async with self.lock:
                await self._write_output(ZERO_FRAME, ZERO_FRAME, {'A': 0, 'B': 0}, force=True)
                if self.model == 'coyote3':
                    limits = self.hardware_limits()
                    await self._write(coyote_limits(limits['A'], limits['B']))
            battery = v2_uuid(5376) if self.model == 'coyote2' else BATTERY_UUID
            try:
                self._battery(None, await self.client.read_gatt_char(battery))
                await self.client.start_notify(battery, self._battery)
            except Exception as exc:
                logger.debug('读取蓝牙电量失败：{}', exc)
            if self.model == 'opossum':
                self.display_supported = self.client.mtu_size >= len(opossum_display(0, 0)) + 3
                if self.display_supported:
                    await self._update_display()
            self.task = asyncio.create_task(self._run())
            from srv.diagnostics import record_latency
            record_latency(f'ble.{self.kind}.connect_and_initialize', started)
            logger.info('蓝牙连接就绪：{} {}，通道上限 {}，无需 App。', self.kind, self.model, self.limits())
            return
        except BaseException:
            await self.close()
            raise

    async def _write_output(self, a, b, target, force=False):
        if self.model == 'coyote3':
            (now, needs_report) = (time.monotonic(), force or target != self.commanded or any((self.reported_strength[c] != target[c] for c in ('A', 'B'))))
            (pending, zero_override) = (self._coyote_pending, any((target[c] == 0 and self.commanded[c] != 0 for c in ('A', 'B'))))
            request = needs_report and (pending is None or now - pending[1] >= 0.5 or zero_override or force)
            sequence = 0
            change = pending is None or request
            if request:
                self._coyote_sequence = self._coyote_sequence % 15 + 1
                sequence = self._coyote_sequence
                self._coyote_pending = (sequence, now)
            if not change:
                target = dict(self.commanded)
            await self._write(coyote_packet(a, b, target['A'], target['B'], sequence, change))
        elif self.model == 'opossum':
            if force or target != self.commanded or self.feedback != target:
                await self._write(opossum_strength(target['A'], target['B']))
            await self._write(opossum_packet(a, b))
        else:
            mismatch = any((self.reported_strength[c] is not None and self.reported_strength[c] != target[c] for c in ('A', 'B')))
            if force or target != self.commanded or mismatch:
                await self._write(v2_strength(target['A'], target['B']), V2_STRENGTH_UUID)
            await self._write(v2_wave(a), V2_WAVE_UUID['A'])
            await self._write(v2_wave(b), V2_WAVE_UUID['B'])
        self.commanded = dict(target)
        self.sent_frames = {'A': a, 'B': b}
        return None

    def accept_frame(self, channel, wavestr):
        frames = json.loads(wavestr)
        if channel not in ('A', 'B') or not isinstance(frames, list) or len(frames) != 1:
            raise ValueError('蓝牙输出需要单个 100ms 波形帧。')
        frame_bytes(frames[0])
        self.frames[channel] = (frames[0], time.monotonic())

    async def tick(self, now=None):
        now = time.monotonic() if now is None else now
        async with self.lock:
            if not self.connected:
                return
            frames = {c: f if 0 <= now - stamp <= 0.35 else ZERO_FRAME for (c, (f, stamp)) in self.frames.items()}
            limits = self.limits()
            target = {c: limits[c] if any(frame_bytes(frames[c])[4:]) else 0 for c in ('A', 'B')}
            await self._write_output(frames['A'], frames['B'], target)

    async def _run(self):
        try:
            next_tick = time.monotonic() + 0.1
            while self.connected:
                await asyncio.sleep(max(0, next_tick - time.monotonic()) if self.model == 'coyote2' else 0.1)
                await self.tick()
                if self.model == 'coyote2':
                    next_tick += 0.1
                    now = time.monotonic()
                    if next_tick <= now:
                        next_tick = now + 0.1
            return
        except asyncio.CancelledError:
            raise
        except Exception as exc:
            self.error = str(exc)
            logger.warning('蓝牙 {} ({}) 输出失败 [{}]：{}', self.kind, self.model, type(exc).__name__, exc)
            await self.close()
            return

    async def clear(self, channel=None):
        channels = (channel,) if channel else ('A', 'B')
        for c in channels:
            self.frames[c] = (ZERO_FRAME, 0)
            self.control_gains[c] = 1.0
            self.control_caps.pop(c, None)
        if self.connected:
            await self.tick()

    async def apply_settings(self, settings):
        old_limits = self.limits()
        old_hardware_limits = self.hardware_limits()
        self.settings = settings
        if old_limits == self.limits() and old_hardware_limits == self.hardware_limits():
            return
        await self.tick()
        if self.connected and self.model == 'coyote3':
            limits = self.hardware_limits()
            async with self.lock:
                await self._write(coyote_limits(limits['A'], limits['B']))

    async def close(self):
        self._closing = True
        self._display_dirty = False
        display_task = self._display_task
        if display_task is not None and display_task is not asyncio.current_task():
            display_task.cancel()
            await asyncio.gather(display_task, return_exceptions=True)
        if self.task and self.task is not asyncio.current_task():
            self.task.cancel()
            await asyncio.gather(self.task, return_exceptions=True)
        self.task = None
        try:
            try:
                if self.connected:
                    await self.clear()
            except Exception as exc:
                logger.warning('蓝牙归零失败：{}', exc)
        finally:
            self.connected = False
            self.communication_latency = None
            self.reported_strength = {'A': None, 'B': None}
            self._coyote_pending = None
            if self.client:
                try:
                    await asyncio.wait_for(self.client.disconnect(), 3)
                except Exception as exc:
                    logger.warning('蓝牙断开失败：{}', exc)
            self.frames = {'A': (ZERO_FRAME, 0), 'B': (ZERO_FRAME, 0)}
            self.commanded = {'A': 0, 'B': 0}

    def snapshot(self):
        return {'slot_id': self.address, 'device_kind': self.kind, 'device_type': {'coyote2': 'COYOTE_020', 'coyote3': 'COYOTE_030', 'opossum': 'OVC_1'}[self.model], 'device_name': self.model, 'transport': 'bluetooth', 'connected': self.connected, 'strength': dict(self.feedback), 'sent_strength': dict(self.commanded), 'reported_strength': dict(self.reported_strength), 'sent_frames': dict(self.sent_frames), 'communication_latency': self.communication_latency if self.connected else None, 'strength_max': self.limits(), 'upper_strength': self.limits(), 'battery': self.battery, 'error': self.error, 'display_supported': self.display_supported}

async def scan_hosts(timeout=10):
    from bleak import BleakScanner
    discoveries = await BleakScanner.discover(timeout=min(10, max(0.1, timeout)), return_adv=True)
    hosts = []
    for (device, advertisement) in discoveries.values():
        name = advertisement.local_name or device.name or ''
        model = MODELS.get(name)
        if model:
            hosts.append({'address': device.address, 'name': name, 'model': model, 'device_kind': 'opossum' if model == 'opossum' else 'coyote', 'rssi': advertisement.rssi})
    return hosts
