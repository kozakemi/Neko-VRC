'''Local VRChat log bridge. Never replays history or controls Opossum.'''

import asyncio
import json
import os
import time
import uuid
import math
import logging
import threading
from pathlib import Path
from srv.strength_response import validate_response
MARKER = 'COYOTE_GAME_V2 '
RESPONSE = validate_response(dict(rise_time=0, fall_time=0, boost_percent=0))

class WorldGameBridge:
    def __init__(self, runtime, log_dir=None, ledger_path=None):
        self.runtime = runtime
        self.log_dir = Path(log_dir or Path(os.environ.get('USERPROFILE', '~')).expanduser() / 'AppData/LocalLow/VRChat/VRChat')
        self.scope = ''
        self.context = ''
        self.revoked = set()
        self.lease_until = 0.0
        self.accepted = self.done_seq = 0
        self.reward = self.seconds = 0.0
        self.queue = asyncio.Queue(maxsize=16)
        self.worker = None
        self.generation = 0
        self.busy = False
        self.file = None
        self.path = None
        self.partial = ''
        self.ledger_path = Path(ledger_path) if ledger_path else None
        self.ledger_id = uuid.uuid4().hex
        self.accounts = {}
        self.wallet = ''
        if self.ledger_path and self.ledger_path.exists():
            try:
                saved = json.loads(self.ledger_path.read_text(encoding='utf-8'))
                if isinstance(saved.get('id'), str) and isinstance(saved.get('accounts'), dict):
                    self.ledger_id, self.accounts = saved['id'], saved['accounts']
            except (ValueError, OSError):
                pass
        self.receipt = '', '', self.ledger_id, 0, 0, 0
        self.interrupt_serial = 0
        self.connection_ids = None
        self._reader_lock = threading.Lock()

    async def interrupt(self):
        self.interrupt_serial += 1
        await self.cancel()

    def publish(self):
        self.receipt = self.scope, self.wallet, self.ledger_id, int(self.reward * 1000), int(self.seconds * 1000), self.done_seq

    def persist(self):
        if not self.wallet:
            return
        self.accounts[self.wallet] = [self.reward, self.seconds]
        if self.ledger_path:
            try:
                self.ledger_path.parent.mkdir(parents=True, exist_ok=True)
                tmp = self.ledger_path.with_suffix('.tmp')
                tmp.write_text(json.dumps(dict(id=self.ledger_id, accounts=self.accounts)), encoding='utf-8')
                tmp.replace(self.ledger_path)
            except OSError:
                logging.getLogger(__name__).exception('Could not persist executed world receipts; in-memory receipt remains available')

    def select_wallet(self, wallet):
        self.wallet = wallet
        values = self.accounts.get(wallet, [0, 0])
        if isinstance(values, list) and len(values) == 2:
            if any((v < 0 for v in values if type(v) in (int, float) if math.isfinite(v))):
                values = [0, 0]
        self.reward, self.seconds = values

    def allowed(self):
        return bool(self.runtime.settings.get('general', {}).get('game_bridge_enabled', True))

    def caps(self):
        cfg = self.runtime.settings['dglab3']['coyote']
        return [float(cfg['channel_' + c].get('strength_limit', 0)) if cfg['channel_' + c].get('enabled', True) and cfg['channel_' + c].get('map_enabled', False) else 0 for c in ('a', 'b')]

    def connected(self):
        return any((s['device_kind'] == 'coyote' for s in self.runtime.router.device_states()))

    def snapshot(self):
        a, b = self.caps()
        scope, wallet, ledger_id, reward, seconds, done = self.receipt
        return dict(version=2, allowed=self.allowed(), scope=scope, context=self.context, connected=self.connected(), paused=self.runtime.router.paused, a=a, b=b, interrupt_serial=self.interrupt_serial, wallet=wallet, ledger_id=ledger_id, reward_units=reward, seconds_ms=seconds, done_seq=done, busy=self.busy)

    @property
    def cooperative(self):
        handlers = self.handlers()
        return bool(handlers) and all((hasattr(h, 'set_world_input') for h in handlers))

    async def clear(self):
        if self.cooperative:
            for handler in self.handlers():
                await handler.clear_world_input()
            return
        for c in ('A', 'B'):
            await self.runtime.router.broadcast_clear_wave(c, device_kind='coyote')

    def handlers(self):
        return [h for h in self.runtime.handlers if getattr(h, 'device_kind', None) == 'coyote']

    async def cancel(self):
        owned = self.busy
        self.generation += 1
        while not self.queue.empty():
            self.queue.get_nowait()
        if self.worker:
            self.worker.cancel()
            await asyncio.gather(self.worker, return_exceptions=True)
            self.worker = None
        if self.busy:
            await self.clear()
        self.busy = False
        self.done_seq = self.accepted
        self.persist()
        self.publish()
        if owned:
            if not self.cooperative:
                for h in self.handlers():
                    h.world_exclusive = False
                    h.map_event_until = 0
                    h.depth_current_strength = 0

    async def ingest(self, line):
        if MARKER not in line or len(line) > 8192:
            return False
        try:
            p = json.loads(line.split(MARKER, 1)[1])
            if p.get('v') != 2 or p.get('service') != getattr(self.runtime, 'world_service_session', None):
                return False
            if type(p.get('ts')) not in (int, float) or not abs(time.time() * 1000 - p['ts']) < 4000:
                return False
            scope, context, kind = p['scope'], p['context'], p['kind']
            if isinstance(scope, str):
                if 8 <= len(scope) <= 100:
                    if not isinstance(context, str) or len(context) > 180:
                        return False
            if scope in self.revoked:
                return False
            if kind == 'cancel':
                if scope == self.scope:
                    self.lease_until = 0
                    await self.cancel()
                return True
            if not self.allowed() or self.runtime.router.paused:
                await self.cancel()
                return False
            if kind == 'lease':
                wallet = p.get('wallet')
                if isinstance(wallet, str):
                    if 8 <= len(wallet):
                        if not len(wallet) <= 100:
                            return False
                            len(scope)
                            return False
                if scope != self.scope or wallet != self.wallet:
                    await self.cancel()
                    if self.scope:
                        self.revoked.add(self.scope)
                    self.scope = scope
                    self.select_wallet(wallet)
                    self.accepted = self.done_seq = 0
                    self.publish()
                if context != self.context:
                    await self.cancel()
                    self.context = context
                self.lease_until = time.monotonic() + 2.5
                return True
            if kind != 'play' or scope != self.scope or context != self.context or time.monotonic() >= self.lease_until:
                return False
            seq, steps = p['seq'], p['steps']
            if type(seq) is int:
                if self.accepted < seq:
                    if not seq <= 2147483647:
                        return False
                        return False
            if isinstance(steps, list):
                if 1 <= len(steps) <= 5:
                    if self.queue.full():
                        return False
            for step in steps:
                if isinstance(step, list) and len(step) == 2:
                    if any((type(x) is not int for x in step)):
                        return False
                if 0 <= step[0] <= 10000:
                    if 0 <= step[1]:
                        if not step[1] <= 9000:
                            return False
                            return False
            if sum((s[1] for s in steps)) > 30000:
                return False
            self.accepted = seq
            if not self.connected():
                self.done_seq = seq
                self.publish()
                return True
            self.queue.put_nowait((seq, steps))
            if self.worker is None or self.worker.done():
                self.worker = asyncio.create_task(self.execute())
            return True
        except (ValueError, KeyError, TypeError, OverflowError):
            return False

    async def execute(self):
        self.busy = True
        if not self.cooperative:
            for h in self.handlers():
                h.world_exclusive = True
                h.map_event_until = 0
        try:
            await self.clear()
            while not self.queue.empty():
                seq, steps = self.queue.get_nowait()
                for scale, ms in steps:
                    await self.clear()
                    end = time.monotonic() + ms / 1000
                    while time.monotonic() < end:
                        if not self.allowed() or self.runtime.router.paused or time.monotonic() >= self.lease_until or not self.connected():
                            if not self.cooperative:
                                for h in self.handlers():
                                    h.world_exclusive = False
                                    h.depth_current_strength = 0
                                    h.map_event_until = 0
                                    try:
                                        await self.clear()
                                    finally:
                                        self.busy = False
                                        self.done_seq = self.accepted
                                        self.persist()
                                        self.publish()
                        outputs = []
                        caps = self.caps()
                        if scale:
                            for i, c in enumerate(('A', 'B')):
                                if self.cooperative:
                                    if caps[i] > 0:
                                        for handler in self.handlers():
                                            if handler.channel == c:
                                                await handler.set_world_input(scale / 10000, end)
                                    sent = caps[i] > 0
                                else:
                                    sent = caps[i] > 0 and await self.runtime.router.broadcast_control(c, '0A0A0A0A64646464', scale / 10000, 1.0, RESPONSE, 'coyote', deadline=end, attachment=False)
                                actual = 0.0
                                if sent:
                                    for state in self.runtime.router.device_states():
                                        if state['device_kind'] == 'coyote':
                                            control = state.get('control', {}).get(c, {})
                                            output = control.get('output', 0)
                                            frame = control.get('frame', '')
                                            if len(frame) == 16:
                                                output = control.get('cap', 0) * sum(bytes.fromhex(frame[8:])) / 400
                                            actual = max(actual, min(caps[i] * scale / 10000, output))
                                outputs.append(actual)
                        started = time.monotonic()
                        try:
                            await asyncio.sleep(max(0, min(0.1, end - started)))
                        finally:
                            dt = max(0, min(0.1, min(time.monotonic(), end) - started))
                            if sum(outputs) > 0:
                                self.reward += sum(outputs) * dt
                                self.seconds += dt
                                self.publish()
                    await self.clear()
                continue
                self.done_seq = seq
                self.publish()
        finally:
            if not self.cooperative:
                for h in self.handlers():
                    h.world_exclusive = False
                    h.depth_current_strength = 0
                    h.map_event_until = 0
                    try:
                        await self.clear()
                    finally:
                        self.busy = False
                        self.done_seq = self.accepted
                        self.persist()
                        self.publish()

    def _close_reader(self):
        with self._reader_lock:
            if self.file:
                self.file.close()
            self.file = self.path = None
            self.partial = ''

    def _poll_log(self):
        with self._reader_lock:
            paths = list(self.log_dir.glob('output_log_*.txt')) if self.log_dir.exists() else []
            newest = max(paths, key=(lambda p: p.stat().st_mtime), default=None)
            reset = newest != self.path
            if reset:
                if self.file:
                    self.file.close()
                self.path = newest
                self.file = newest.open('r', encoding='utf-8', errors='replace') if newest else None
                self.partial = ''
                if self.file:
                    self.file.seek(0, 2)
            lines = []
            if self.file:
                if self.path.stat().st_size < self.file.tell():
                    reset = True
                    self.file.seek(0, 2)
                    self.partial = ''
                chunk = self.file.read(65536)
                lines = (self.partial + chunk).split('\n')
                self.partial = lines.pop()[-8192:]
            return reset, lines

    async def run(self):
        suspended = False
        last_read_error = None
        try:
            while True:
                if not self.allowed():
                    if not suspended:
                        await self.cancel()
                        self.lease_until = 0
                        await asyncio.to_thread(self._close_reader)
                        self.connection_ids = None
                        suspended = True
                    await asyncio.sleep(0.1)
                    continue
                suspended = False
                try:
                    reset, lines = await asyncio.to_thread(self._poll_log)
                    last_read_error = None
                except OSError as exc:
                    await self.cancel()
                    self.lease_until = 0
                    await asyncio.to_thread(self._close_reader)
                    detail = f'{type(exc).__name__}: {exc}'
                    if detail != last_read_error:
                        logging.getLogger(__name__).warning('地图日志读取失败，将重试：%s', detail)
                        last_read_error = detail
                    await asyncio.sleep(1)
                else:
                    if reset:
                        await self.cancel()
                        self.lease_until = 0
                    for line in lines:
                        await self.ingest(line)
                    ids = tuple(sorted((str((s.get('transport'), s.get('connection_uuid'), s.get('slot_id'), s.get('generation'))) for s in self.runtime.router.device_states() if s['device_kind'] == 'coyote')))
                    if self.connection_ids is not None and ids != self.connection_ids:
                        await self.interrupt()
                    self.connection_ids = ids
                    if self.busy and (time.monotonic() >= self.lease_until or not self.allowed() or self.runtime.router.paused or not self.connected()):
                        await self.interrupt()
                    await asyncio.sleep(0.05)
        finally:
            try:
                await self.cancel()
            finally:
                await asyncio.to_thread(self._close_reader)
