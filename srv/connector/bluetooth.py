"""Async BLE lifecycle with per-host scheduling, zero-on-connect and expiry."""

import asyncio
import json
import time

from loguru import logger
from srv.output_trace import output_trace

from .ble_protocol import (
    BATTERY_UUID, MODELS, NOTIFY_UUID, V2_STRENGTH_UUID, V2_WAVE_UUID,
    WRITE_UUID, ZERO_FRAME, coyote_limits, coyote_packet, frame_bytes,
    opossum_display, opossum_packet, opossum_strength, v2_strength, v2_uuid, v2_wave,
)


class BLEHost:
    """One physical host; only its scheduler writes paired A/B samples."""

    def __init__(self, kind, model, address, settings, client_factory=None):
        self.kind, self.model, self.address = kind, model, address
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

    def limits(self):
        return {channel: self.settings['dglab3'][self.kind][f'channel_{channel.lower()}']['strength_limit']
                for channel in ('A', 'B')}

    def _disconnected(self, _client):
        output_trace('ble.disconnected', host=self.address, kind=self.kind, model=self.model,
                     commanded=self.commanded, reported=self.reported_strength, closing=self._closing)
        self.connected = False
        self.communication_latency = None
        self.reported_strength = {'A': None, 'B': None}
        self._coyote_pending = None
        self.frames = {'A': (ZERO_FRAME, 0), 'B': (ZERO_FRAME, 0)}
        self.commanded = {'A': 0, 'B': 0}
        self.sent_frames = {'A': ZERO_FRAME, 'B': ZERO_FRAME}
        if not self._closing:
            self.error = '蓝牙已断开，请重新连接。'

    def _battery(self, _sender, data):
        if len(data) == 1 and data[0] <= 100:
            self.battery = int(data[0])

    def _notify(self, _sender, data):
        output_trace('ble.rx', key=self.address, interval=1, change=bytes(data[:20]),
                     host=self.address, kind=self.kind, model=self.model, raw=bytes(data[:40]).hex(),
                     length=len(data), commanded=self.commanded, pending=self._coyote_pending)
        if self.model == 'coyote3' and len(data) == 4 and data[0] == 0xB1:
            a, b = data[2:]
        elif self.model == 'opossum' and len(data) == 3 and data[0] == 0xB3:
            a, b = data[1:]
        elif self.model == 'coyote2' and len(data) == 3:
            value = int.from_bytes(data, 'little')
            a, b = (value >> 11 & 2047) // 7, (value & 2047) // 7
        else:
            return
        if a <= 200 and b <= 200:
            self.feedback = {'A': a, 'B': b}
            self.reported_strength = dict(self.feedback)
            limits = self.limits()
            output_trace('ble.feedback', key=self.address, interval=1, change=(a, b),
                         host=self.address, reported=self.feedback, commanded=self.commanded,
                         limits=limits, pending=self._coyote_pending,
                         over_limit=any(self.feedback[c] > limits[c] for c in ('A', 'B')))
            if self.model == 'coyote3' and self._coyote_pending and data[1] == self._coyote_pending[0]:
                self._coyote_pending = None
            if self.model == 'opossum' and self.display_supported and self.connected:
                asyncio.create_task(self._update_display())

    async def _write(self, data, characteristic=WRITE_UUID):
        started = time.perf_counter()
        # Write-with-response gives bounded flow control on Windows.
        response = True
        services = getattr(self.client, 'services', None)
        if services is not None:
            char = services.get_characteristic(characteristic)
            if char is None:
                raise ValueError('蓝牙设备缺少所需特征。')
            response = 'write' in char.properties
            if not response and ('write-without-response' not in char.properties
                                 or len(data) > char.max_write_without_response_size):
                raise ValueError('设备不支持此蓝牙写入长度。')
        output_trace('ble.tx', key=(self.address, characteristic, data[0] if data else None),
                     interval=1, change=bytes(data[:4]) if characteristic in (WRITE_UUID, V2_STRENGTH_UUID) else None,
                     host=self.address, model=self.model, characteristic=characteristic,
                     response=response, raw=bytes(data).hex(), commanded=self.commanded)
        try:
            await asyncio.wait_for(self.client.write_gatt_char(characteristic, data, response=response), 2)
        except Exception as exc:
            output_trace('ble.write_error', host=self.address, characteristic=characteristic,
                         raw=bytes(data).hex(), error=repr(exc))
            raise
        from srv.diagnostics import record_latency
        milliseconds = record_latency(f'ble.{self.kind}.gatt_write', started)
        self.communication_latency = {
            'kind': 'ble_write_response' if response else 'ble_write_enqueue',
            'milliseconds': round(milliseconds, 2),
        }

    async def _update_display(self):
        try:
            async with self.lock:
                if self.connected and self.display_supported:
                    await self._write(opossum_display(self.feedback['A'], self.feedback['B']))
        except Exception as exc:
            self.display_supported = False
            logger.warning('负鼠屏幕更新不可用：{}', exc)

    async def connect(self):
        output_trace('ble.connecting', host=self.address, kind=self.kind,
                     model=self.model, limits=self.limits())
        started = time.perf_counter()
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
            device = await BleakScanner.find_device_by_filter(
                lambda d, a: d.address.casefold() == self.address.casefold()
                and MODELS.get(a.local_name or d.name or '') == self.model,
                timeout=8,
            )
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
            notify = V2_STRENGTH_UUID if self.model == 'coyote2' else NOTIFY_UUID
            await self.client.start_notify(notify, self._notify)
            async with self.lock:
                # Explicit zero BEFORE arming any waveform, including stale
                # hardware strength left behind by a previous application.
                await self._write_output(ZERO_FRAME, ZERO_FRAME, {'A': 0, 'B': 0}, force=True)
                if self.model == 'coyote3':
                    limits = self.limits()
                    await self._write(coyote_limits(limits['A'], limits['B']))
            battery = v2_uuid(0x1500) if self.model == 'coyote2' else BATTERY_UUID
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
            output_trace('ble.connected', host=self.address, kind=self.kind,
                         model=self.model, limits=self.limits())
        except BaseException as exc:
            output_trace('ble.connect_failed', host=self.address, model=self.model, error=repr(exc))
            await self.close()
            raise

    async def _write_output(self, a, b, target, force=False):
        limits = self.limits()
        target = {c: min(target[c], limits[c]) for c in ('A', 'B')}
        if self.model == 'coyote3':
            now = time.monotonic()
            needs_report = force or target != self.commanded or any(self.reported_strength[c] != target[c] for c in ('A', 'B'))
            pending = self._coyote_pending
            decrease = any(target[c] < self.commanded[c] for c in ('A', 'B'))
            request = needs_report and (pending is None or now - pending[1] >= 0.5 or decrease or force)
            sequence = 0
            change = pending is None or request
            if request:
                output_trace('ble.strength_request', host=self.address, target=target,
                             commanded=self.commanded, reported=self.reported_strength,
                             limits=limits, force=force, decrease=decrease,
                             previous_pending=pending,
                             pending_age_ms=round((now - pending[1]) * 1000, 2) if pending else None)
                self._coyote_sequence = self._coyote_sequence % 15 + 1
                sequence = self._coyote_sequence
                self._coyote_pending = (sequence, now)
            # Keep delivering waveforms while waiting for B1, but don't queue
            # another positive strength change until acknowledged or timed out.
            # Decreases, including a newly lowered cap, must take effect now.
            if not change:
                target = dict(self.commanded)
            await self._write(coyote_packet(a, b, target['A'], target['B'], sequence, change))
        elif self.model == 'opossum':
            if force or target != self.commanded or self.feedback != target:
                await self._write(opossum_strength(target['A'], target['B']))
            await self._write(opossum_packet(a, b))
        else:
            await self._write(v2_strength(target['A'], target['B']), V2_STRENGTH_UUID)
            await self._write(v2_wave(a), V2_WAVE_UUID['A'])
            await self._write(v2_wave(b), V2_WAVE_UUID['B'])
        self.commanded = dict(target)
        self.sent_frames = {'A': a, 'B': b}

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
            frames = {c: f if 0 <= now - stamp <= 0.35 else ZERO_FRAME
                      for c, (f, stamp) in self.frames.items()}
            limits = self.limits()
            target = {c: limits[c] if any(frame_bytes(frames[c])[4:]) else 0 for c in ('A', 'B')}
            output_trace('ble.output', key=self.address, interval=1,
                         change=(target['A'], target['B'], limits['A'], limits['B']),
                         host=self.address, target=target, limits=limits,
                         commanded=self.commanded, reported=self.reported_strength,
                         frame_age_ms={c: round((now - stamp) * 1000, 1) if stamp else None
                                       for c, (_, stamp) in self.frames.items()}, frames=frames)
            await self._write_output(frames['A'], frames['B'], target)

    async def _run(self):
        try:
            while self.connected:
                await asyncio.sleep(0.1)
                await self.tick()
        except asyncio.CancelledError:
            raise
        except Exception as exc:
            self.error = str(exc)
            output_trace('ble.output_error', host=self.address, error=repr(exc),
                         commanded=self.commanded, reported=self.reported_strength)
            logger.warning('蓝牙 {} 输出失败：{}', self.kind, exc)
            await self.close()

    async def clear(self, channel=None):
        channels = (channel,) if channel else ('A', 'B')
        for c in channels:
            self.frames[c] = (ZERO_FRAME, 0)
        if self.connected:
            await self.tick()

    async def apply_settings(self, settings):
        old_limits = self.limits()
        self.settings = settings
        if old_limits == self.limits():
            return
        output_trace('ble.limits_changed', host=self.address, kind=self.kind,
                     previous=old_limits, current=self.limits(), commanded=self.commanded)
        if self.connected and self.model == 'coyote3':
            limits = self.limits()
            async with self.lock:
                await self._write(coyote_limits(limits['A'], limits['B']))
        await self.tick()

    async def close(self):
        self._closing = True
        if self.task and self.task is not asyncio.current_task():
            self.task.cancel()
            await asyncio.gather(self.task, return_exceptions=True)
        self.task = None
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
        return {
            'slot_id': self.address, 'device_kind': self.kind,
            'device_type': {'coyote2': 'COYOTE_020', 'coyote3': 'COYOTE_030', 'opossum': 'OVC_1'}[self.model],
            'device_name': self.model, 'transport': 'bluetooth', 'connected': self.connected,
            'strength': dict(self.feedback), 'sent_strength': dict(self.commanded),
            'reported_strength': dict(self.reported_strength),
            'sent_frames': dict(self.sent_frames),
            'communication_latency': self.communication_latency if self.connected else None,
            'strength_max': self.limits(), 'upper_strength': self.limits(),
            'battery': self.battery, 'error': self.error, 'display_supported': self.display_supported,
        }


async def scan_hosts(timeout=5):
    from bleak import BleakScanner
    discoveries = await BleakScanner.discover(timeout=timeout, return_adv=True)
    hosts = []
    for device, advertisement in discoveries.values():
        name = advertisement.local_name or device.name or ''
        model = MODELS.get(name)
        if model:
            hosts.append({'address': device.address, 'name': name, 'model': model,
                          'device_kind': 'opossum' if model == 'opossum' else 'coyote',
                          'rssi': advertisement.rssi})
    return hosts
