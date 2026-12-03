"""SPS/OGB avatar discovery and normalized penetration depth calculation."""
from __future__ import annotations
import json
import math
import os
from dataclasses import dataclass
from pathlib import Path
from fnmatch import fnmatchcase
from .ogb_parameters import CONTACT_GATES, contact_signals, depth_signals, parse_ogb_parameter, zone_bindings, has_native_ogb_parameters
AVATAR_PARAMETER_PREFIX = '/avatar/parameters/'
OGB_PARAMETER_PREFIX = f'{AVATAR_PARAMETER_PREFIX}OGB/'
LMS_PROXIMITY_ADDRESS = f'{AVATAR_PARAMETER_PREFIX}lms/contact/proximity'
PCS_PROXIMITY_ADDRESS = f'{AVATAR_PARAMETER_PREFIX}pcs/contact/proximity'
SPS_SOCKET = 'sps_socket'
SPS_PLUG = 'sps_plug'
SPS_TRIGGER_TYPES = (SPS_SOCKET, SPS_PLUG)

@dataclass(frozen=True)
class SPSZone:
    kind: 'str'
    zone_id: 'str'
    label: 'str'

@dataclass(frozen=True)
class AvatarSPSConfig:
    avatar_id: 'str'
    avatar_name: 'str'
    path: 'Path'
    sockets: 'tuple[SPSZone, ...]'
    plugs: 'tuple[SPSZone, ...]'
    numeric_parameter_paths: 'tuple[str, ...]' = ()

def _zone_from_parameter(parameter):
    name = parameter.get('name')
    output = parameter.get('output') or {}
    address = output.get('address')
    parsed = parse_ogb_parameter(address)
    if parsed is None or parsed.canonical_kind not in ('Orf', 'Pen'):
        return
    named = parse_ogb_parameter(AVATAR_PARAMETER_PREFIX + name) if isinstance(name, str) else None
    label = named.zone if named and named.kind == parsed.kind else parsed.zone
    if parsed.namespace != 'OGB':
        label += ' · ' + ('TPS' if parsed.namespace == 'TPS_Internal' else 'VFH')
    if parsed.advanced_depth:
        label += ' · 新版'
    kind = SPS_SOCKET if parsed.canonical_kind == 'Orf' else SPS_PLUG
    return SPSZone(kind=kind, zone_id=parsed.zone_id, label=label)

def load_avatar_sps_config(path):
    """Read one VRChat avatar OSC JSON file and return its OGB zones."""
    path = Path(path)
    with path.open('r', encoding='utf-8-sig') as stream:
        document = json.load(stream)
    zones = {}
    numeric_paths = set()
    for parameter in document.get('parameters', []):
        output = parameter.get('output') or {}
        if output.get('type') in ('Float', 'Int', 'Bool') and isinstance(output.get('address'), str):
            numeric_paths.add(output['address'])
        zone = _zone_from_parameter(parameter)
        if zone is not None:
            zones[zone.kind, zone.zone_id] = zone
    depth_zones = discover_depth_zones(numeric_paths)
    sockets = tuple(sorted((zone for zone in zones.values() if zone.kind == SPS_SOCKET if zone.zone_id in depth_zones[SPS_SOCKET]), key=lambda item: item.label.casefold()))
    plugs = tuple(sorted((zone for zone in zones.values() if zone.kind == SPS_PLUG if zone.zone_id in depth_zones[SPS_PLUG]), key=lambda item: item.label.casefold()))
    return AvatarSPSConfig(avatar_id=str(document.get('id') or path.stem), avatar_name=str(document.get('name') or path.stem), path=path, sockets=sockets, plugs=plugs, numeric_parameter_paths=tuple(sorted(numeric_paths)))

def avatar_osc_search_roots(app_dir=None):
    roots = []
    local_app_data = os.environ.get('USERPROFILE')
    if local_app_data:
        roots.append(Path(local_app_data) / 'AppData' / 'LocalLow' / 'VRChat' / 'VRChat' / 'OSC')
    if app_dir is not None:
        roots.append(Path(app_dir))
    unique = []
    for root in roots:
        resolved = root.resolve()
        if resolved not in unique:
            unique.append(resolved)
    return tuple(unique)

def find_avatar_sps_config(avatar_id, app_dir=None):
    """Load the OSC JSON matching an avatar ID reported by ``/avatar/change``."""
    avatar_id = str(avatar_id).strip()
    if not avatar_id.startswith('avtr_') or any((char in avatar_id for char in ('/', '\\'))):
        return None
    filename = f'{avatar_id}.json'
    candidates = []
    app_root = Path(app_dir).resolve() if app_dir is not None else None
    for root in avatar_osc_search_roots(app_dir):
        try:
            if not root.exists():
                continue
            paths = root.glob(filename) if root == app_root else root.rglob(filename)
            for path in paths:
                candidates.append((path.stat().st_mtime, path))
        except OSError:
            continue
    for (_mtime, path) in sorted(candidates, reverse=True):
        try:
            return load_avatar_sps_config(path)
        except (OSError, ValueError, TypeError, json.JSONDecodeError):
            continue
    return None

def discover_depth_zones(parameter_paths):
    parameters = tuple(filter(None, map(parse_ogb_parameter, parameter_paths)))
    native = has_native_ogb_parameters(param.address() for param in parameters)
    (sockets, plugs, tps_sockets, advanced) = ({}, set(), set(), {})
    advanced_sockets = set()
    for param in parameters:
        if param.namespace == 'TPS_Internal':
            if not native and param.is_depth:
                (tps_sockets if param.canonical_kind == 'Orf' else plugs).add(param.zone_id)
        elif param.advanced_depth:
            advanced.setdefault((param.kind, param.zone_id), set()).add(param.signal)
        elif param.kind == 'Orf':
            sockets.setdefault(param.zone_id, set()).add(param.signal)
        elif param.kind == 'Pen' and param.signal in ('PenSelf', 'PenOthers'):
            plugs.add(param.zone_id)
    for (kind, zone), signals in advanced.items():
        for owner in ('Self', 'Others'):
            contact = f'Depth{owner}'
            if not {contact, contact + '_PointSeparation'} <= signals:
                continue
            length_available = {'LengthMult1', 'LengthMult2'} <= signals if kind == 'Plug' else 'DepthRadius' in signals or (contact + '_SenderLossyScaleZ' in signals and any((signal.startswith(contact + '_CollisionTag_SPS/Plug/') for signal in signals)))
            if length_available:
                if kind == 'Plug':
                    plugs.add(zone)
                    break
                else:
                    advanced_sockets.add(zone)
                break
            else:
                continue
    return {SPS_SOCKET: {zone for (zone, signals) in sockets.items() if any((signal in signals or {f'Pen{owner}NewRoot', f'Pen{owner}NewTip'} <= signals for (owner, signal) in (('Self', 'PenSelf'), ('Others', 'PenOthers'))))} | tps_sockets | advanced_sockets, SPS_PLUG: plugs}

def has_socket_depth_parameters(parameter_paths, zone_id='*'):
    """A direct depth or same-zone, same-owner Root/Tip pair is sufficient.

    Zero values remain valid. Touch/Frot signals and unmatched Root/Tip
    halves cannot stand in for insertion depth.
    """
    zones = discover_depth_zones(parameter_paths)[SPS_SOCKET]
    if zone_id == '*':
        return bool(zones)
    return zone_id in zones

def sps_osc_bindings(trigger_type, zone_id):
    """Return ``(OSC address, signal name)`` pairs for one selected SPS zone."""
    if trigger_type not in SPS_TRIGGER_TYPES:
        raise ValueError(f'不支持的 SPS 触发类型：{trigger_type}')
    zone_id = str(zone_id).strip()
    if not zone_id or '/' in zone_id:
        raise ValueError('SPS 部位 ID 无效。')
    return zone_bindings(trigger_type, zone_id)

def has_plug_depth_parameters(parameter_paths, zone_id='*'):
    zones = discover_depth_zones(parameter_paths)[SPS_PLUG]
    if zone_id == '*':
        return bool(zones)
    return zone_id in zones

class _PenetratorLengthDetector:
    """Port of OGB's stable root/tip length estimator."""

    def __init__(self):
        self.length = None
        self.recent_samples = []
        self.penetrating_sample = None

    def _recalculate(self):
        if len(self.recent_samples) < 4:
            self.length = self.penetrating_sample
            return
        samples = sorted(self.recent_samples)
        closest_index = min(range(1, len(samples)), key=lambda index: abs(samples[index] - samples[index - 1]))
        self.length = samples[closest_index]

    def update(self, root_proximity, tip_proximity):
        if root_proximity is None or tip_proximity is None:
            self.recent_samples.clear()
            self.penetrating_sample = self.length = None
            return
        if root_proximity < 0.01 or tip_proximity < 0.01:
            self.recent_samples.clear()
            self.penetrating_sample = None
            self.length = None
            return
        if root_proximity > 0.95:
            return
        length = tip_proximity - root_proximity
        if length < 0.02:
            return
        if tip_proximity > 0.99:
            if self.penetrating_sample is None or length > self.penetrating_sample:
                self.penetrating_sample = length
                self._recalculate()
            return
        self.recent_samples.insert(0, length)
        del self.recent_samples[8:]
        self._recalculate()

class SPSDepthCalculator:
    """Collect a selected OGB zone's signals and expose a 0..1 depth."""

    def __init__(self, trigger_type, is_tps=False, advanced_depth=False):
        if trigger_type not in SPS_TRIGGER_TYPES:
            raise ValueError(f'不支持的 SPS 触发类型：{trigger_type}')
        self.trigger_type = trigger_type
        self.is_tps = is_tps
        self.advanced_depth = advanced_depth and (not is_tps)
        self.legacy_lengths = {}
        self.values = {}
        self.has_close_gate = False
        self.allow_self = True
        self.detectors = {'Self': _PenetratorLengthDetector(), 'Others': _PenetratorLengthDetector()}

    @staticmethod
    def _clamp(value):
        return min(max(float(value), 0.0), 1.0)

    def update(self, signal, value):
        kind = 'Orf' if self.trigger_type == SPS_SOCKET else 'Pen'
        if self.advanced_depth:
            kind = 'Socket' if self.trigger_type == SPS_SOCKET else 'Plug'
        if not any((fnmatchcase(signal, pattern) for pattern in depth_signals(kind, 'TPS_Internal' if self.is_tps else 'OGB'))):
            return self.depth
        if not math.isfinite(float(value)):
            return self.depth
        if signal == 'PenOthersClose':
            self.has_close_gate = True
        self.values[signal] = float(value) if self.advanced_depth else self._clamp(value)
        if self.advanced_depth and self.trigger_type == SPS_SOCKET:
            for owner in ('Self', 'Others'):
                contact = f'Depth{owner}'
                if signal == 'DepthRadius' or signal.startswith(contact):
                    self._socket_plug_length(contact)
        if self.trigger_type == SPS_SOCKET:
            if not self.is_tps:
                for owner in ('Self', 'Others'):
                    if signal in (f'Pen{owner}NewRoot', f'Pen{owner}NewTip'):
                        self.detectors[owner].update(self.values.get(f'Pen{owner}NewRoot'), self.values.get(f'Pen{owner}NewTip'))
        return self.depth

    def forget(self, signal):
        """Drop an expired HTTP reading without discarding another live signal."""
        self.values.pop(signal, None)
        if self.advanced_depth:
            for owner in ('Self', 'Others'):
                if signal == 'DepthRadius' or signal.startswith(f'Depth{owner}'):
                    self.legacy_lengths.pop(f'Depth{owner}', None)
        for owner in ('Self', 'Others'):
            if signal in (f'Pen{owner}NewRoot', f'Pen{owner}NewTip'):
                self.detectors[owner] = _PenetratorLengthDetector()

    def _socket_plug_length(self, contact):
        proximity = self.values.get(contact, 0)
        separation = self.values.get(contact + '_PointSeparation', -1)
        if proximity <= 0 or separation < 0:
            self.legacy_lengths.pop(contact, None)
            return None
        prefix = contact + '_CollisionTag_SPS/Plug/'
        if any((key.startswith(prefix) and value > 0 for (key, value) in self.values.items())):
            self.legacy_lengths.pop(contact, None)
            length = self.values.get(contact + '_SenderLossyScaleZ', 0)
            if length > 0:
                return length
            return None
        cached = self.legacy_lengths.get(contact)
        if proximity >= 1 and cached is not None:
            return cached
        radius = self.values.get('DepthRadius', 0)
        if radius <= 0:
            return cached
        estimate = separation - radius * (1 - proximity)
        if 0 < estimate:
            if estimate <= 3:
                self.legacy_lengths[contact] = estimate
                return estimate
        else:
            estimate
        self.legacy_lengths.pop(contact, None)
        return None

    def _advanced_depth(self, owner):
        contact = f'Depth{owner}'
        if self.values.get(contact, 0) <= 0:
            self.legacy_lengths.pop(contact, None)
            return 0.0
        separation = self.values.get(contact + '_PointSeparation')
        if separation is None or separation < 0:
            return 0.0
        length = self.values.get('LengthMult1', 0) * self.values.get('LengthMult2', 0) if self.trigger_type == SPS_PLUG else self._socket_plug_length(contact)
        if length is None or not math.isfinite(length) or length <= 0:
            return 0.0
        return self._clamp(1 - separation / length)

    def native_speed(self, signal, eye_height=None):
        """OGB v2.1.40: native m/s, normalized to a 1.5 m eye height.

        None means this receiver has no native speed: use legacy depth deltas.
        A present zero/invalid speed must never fall back to depth movement.
        The caller must additionally gate this by the same owner's channel depth.
        """
        if not self.advanced_depth:
            return
        owner = 'Self' if signal.startswith('DepthSelf') else 'Others' if signal.startswith('DepthOthers') else None
        if owner is None:
            return
        key = f'Depth{owner}_SenderVelocityMagnitude'
        if key not in self.values:
            return
        depth = self._advanced_depth(owner)
        speed = self.values[key]
        if depth <= 0 or not math.isfinite(speed) or speed <= 0:
            return 0.0
        scale = 1.5 / eye_height if eye_height is not None and math.isfinite(eye_height) and (eye_height > 0) else 1.0
        return min(1.0, max(0.0, speed) * scale)

    def _new_socket_depth(self, owner):
        root = self.values.get(f'Pen{owner}NewRoot')
        tip = self.values.get(f'Pen{owner}NewTip')
        if root is None or tip is None or (root <= 0 and tip <= 0):
            return None
        length = self.detectors[owner].length
        if length and tip > 0.99:
            exposed_ratio = (1 - root) / length
            return self._clamp(1 - exposed_ratio)
        return 0.0

    def _socket_depth(self, owner):
        new_depth = self._new_socket_depth(owner)
        if new_depth is not None:
            return new_depth
        if owner == 'Others' and self.has_close_gate and (not self.values.get('PenOthersClose', 0)):
            return 0.0
        return self.values.get(f'Pen{owner}', 0.0)

    @property
    def _all_depth_sources(self):
        if self.is_tps:
            signal = 'Depth_In' if self.trigger_type == SPS_SOCKET else 'RootRoot'
            return ((self.values.get(signal, 0.0), signal),)
        if self.advanced_depth:
            return tuple(((self._advanced_depth(owner), f'Depth{owner}_PointSeparation') for owner in ('Self', 'Others')))
        if self.trigger_type == SPS_SOCKET:
            return tuple(((self._socket_depth(owner), f'Pen{owner}NewTip' if self._new_socket_depth(owner) is not None else f'Pen{owner}') for owner in ('Self', 'Others')))
        return tuple(((self.values.get(signal, 0.0), signal) for signal in ('PenSelf', 'PenOthers')))

    @property
    def depth_sources(self):
        return tuple((item for item in self._all_depth_sources if self.allow_self or 'Self' not in item[1]))

    @property
    def depth_source(self):
        """Return the depth and its contributing signal, not the latest packet.

        Self/Others arrive independently. A zero update from Others must not
        hide the fact that an earlier Self value is still driving the output.
        """
        return max(self.depth_sources, key=lambda item: item[0])

    @property
    def depth(self):
        return self.depth_source[0]

class OGBZoneCalculator:
    """All OGB contact sources for explicitly selected custom parameters.

    Depth stays separate from touch/frot; gate booleans and version markers
    cannot drive output. Socket frot is deliberately ungated, as in OGB.
    """

    def __init__(self, parameter):
        self.parameter = parameter
        self.values = {}
        if parameter.kind == 'Touch':
            self.depth_calculator = None
            return None
        self.depth_calculator = SPSDepthCalculator(SPS_SOCKET if parameter.canonical_kind == 'Orf' else SPS_PLUG, is_tps=parameter.namespace == 'TPS_Internal', advanced_depth=parameter.advanced_depth)
        return None

    def update(self, signal, value):
        numeric = float(value)
        if not math.isfinite(numeric):
            return
        if signal in contact_signals(self.parameter.kind) and self.parameter.namespace != 'TPS_Internal':
            self.values[signal] = numeric if signal.endswith('_SenderVelocityMagnitude') else min(max(numeric, 0.0), 1.0)
        if self.depth_calculator:
            self.depth_calculator.update(signal, value)
            self.values.update(self.depth_calculator.values)

    def forget(self, signal):
        self.values.pop(signal, None)
        if self.depth_calculator:
            self.depth_calculator.forget(signal)

    @property
    def sources(self):
        result = list(self.depth_calculator.depth_sources) if self.depth_calculator else []
        if self.parameter.namespace != 'TPS_Internal':
            for (signal, gate) in CONTACT_GATES[self.parameter.kind].items():
                level = self.values.get(signal, 0.0)
                speed = self.values.get(signal + '_SenderVelocityMagnitude')
                if speed is not None:
                    level = max(0, speed) if level > 0 else 0.0
                elif gate and (not self.values.get(gate, 0.0)):
                    level = 0.0
                result.append((level, signal))
        return result
