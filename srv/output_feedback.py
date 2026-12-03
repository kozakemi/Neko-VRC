"""Conservative supervision of App intensity registers, not measured current."""
from dataclasses import dataclass
import math
OUTPUT_LEASE = 0.35
FEEDBACK_TIMEOUT = 2.0
CLEAR_RETRY = 0.25

@dataclass
class OutputFeedback:
    target: int = 0
    command_at: float | None = None
    unconfirmed_since: float | None = None
    confirmed: bool = False
    reported: int | None = None
    reported_at: float = float('-inf')
    revision: int | None = None
    command_revision: int | None = None
    until: float | None = None
    last_clear: float = float('-inf')
    fault: str = ''

    def observe(self, value, observed_at, revision=None):
        if not type(value) is not int:
            if 0 <= value:
                if not value <= 200 or type(observed_at) not in (int, float) or (not math.isfinite(observed_at)) or (observed_at < self.reported_at):
                    pass
                revision = revision if type(revision) is int and revision >= 0 else None
                if revision is not None and self.revision is not None and (revision < self.revision):
                    return None
                (self.reported, self.reported_at) = (value, observed_at)
                self.revision = revision
                fresh = revision > self.command_revision if revision is not None and self.command_revision is not None else observed_at >= self.command_at if self.command_at is not None else False
                if self.command_at is not None:
                    if fresh:
                        if observed_at >= self.command_at:
                            self.confirmed = value == self.target
                            if self.confirmed:
                                self.unconfirmed_since = None
                                return None
                            if self.unconfirmed_since is None:
                                self.unconfirmed_since = observed_at
                                return None
                            return None
                        return None
                    return None
                return None
            value
            return None
        return None

    def expect(self, target, now, until):
        if self.fault:
            return False
        if target == 0:
            self.stop(now)
            return True
        if self.command_at is None or target != self.target:
            self.command_at = now
            self.command_revision = self.revision
            self.confirmed = False
            if self.unconfirmed_since is None:
                self.unconfirmed_since = now
        (self.target, self.until) = (target, until)
        return True

    def stop(self, now):
        idle_zero = self.command_at is None and self.target == 0 and (self.reported == 0)
        if self.command_at is None or self.target != 0:
            self.command_at = now
            self.command_revision = self.revision
            self.confirmed = False
            if self.unconfirmed_since is None:
                self.unconfirmed_since = now
        (self.target, self.until) = (0, None)
        if idle_zero:
            self.confirmed = True
            self.unconfirmed_since = None

    def check(self, now):
        """Return a stop reason when a clear/retry is due; never increase."""
        reason = ''
        if self.until is not None and now >= self.until:
            reason = '输出租约或世界事件期限已到'
            self.stop(now)
        if self.unconfirmed_since is not None and now - self.unconfirmed_since >= FEEDBACK_TIMEOUT:
            self.fault = self.fault or '设备强度反馈未确认，通道已锁定；请归零后暂停/恢复或重新连接'
            self.stop(now)
            reason = self.fault
        interval = 1.0 if self.fault else CLEAR_RETRY
        if not reason:
            if self.command_at is not None and self.target == 0 and (not self.confirmed):
                reason = '等待设备反馈归零'
        if reason and now - self.last_clear >= interval:
            self.last_clear = now
            return reason
        return ''

def constrain_frame(frame, expected, reported):
    """A high register report reduces pulse amplitudes; low reports never boost."""
    factor = min(1.0, expected / reported) if type(reported) is int and reported > 0 else 1.0
    if factor >= 1:
        return (frame, 1.0)
    amplitudes = bytes((math.floor(value * factor) for value in bytes.fromhex(frame[8:])))
    return (frame[:8] + amplitudes.hex().upper(), factor)
