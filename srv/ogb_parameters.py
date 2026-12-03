"""OGB's avatar wire formats, independent of the avatar's shader system.

Reference: OscToys/OscGoesBrrr, src/main/bridge.ts and GameDevice.ts.
Keep wire addresses intact; namespace-qualified selection IDs prevent an old
TPS receiver and a new VFH receiver with the same name sharing calibration.
"""
from dataclasses import dataclass
from fnmatch import fnmatchcase
from functools import lru_cache
from urllib.parse import quote, unquote
AVATAR_PARAMETER_PREFIX = '/avatar/parameters/'
EYE_HEIGHT_ADDRESS = AVATAR_PARAMETER_PREFIX + 'EyeHeightAsMeters'
NAMESPACES = ('OGB', 'VFH', 'TPS_Internal')
DEPTH_SIGNALS = {'Orf': ('PenSelfNewRoot', 'PenSelfNewTip', 'PenOthersNewRoot', 'PenOthersNewTip', 'PenSelf', 'PenOthers', 'PenOthersClose'), 'Pen': ('PenSelf', 'PenOthers'), 'Touch': ()}
CONTACT_GATES = {'Orf': {'TouchSelf': 'TouchSelfClose', 'TouchOthers': 'TouchOthersClose', 'FrotOthers': None}, 'Pen': {'TouchSelf': 'TouchSelfClose', 'TouchOthers': 'TouchOthersClose', 'FrotOthers': 'FrotOthersClose'}, 'Touch': {'Self': None, 'Others': None}}
TPS_DEPTH_SIGNALS = {'Orf': ('Depth_In',), 'Pen': ('RootRoot',)}
ADVANCED_KINDS = {'Socket': 'Orf', 'Plug': 'Pen'}
for _kind in ADVANCED_KINDS:
    DEPTH_SIGNALS[_kind] = tuple((signal for owner in ('Self', 'Others') for signal in (f'Depth{owner}', f'Depth{owner}_PointSeparation', f'Depth{owner}_SenderVelocityMagnitude', f'Depth{owner}_SenderLossyScaleZ', f'Depth{owner}_CollisionTag_SPS/Plug/*'))) + (('LengthMult1', 'LengthMult2') if _kind == 'Plug' else ('DepthRadius',))
    CONTACT_GATES[_kind] = dict.fromkeys(('TouchSelf', 'TouchOthers', 'FrotOthers'))

def depth_signals(kind, namespace='OGB'):
    if namespace == 'TPS_Internal':
        return TPS_DEPTH_SIGNALS.get(ADVANCED_KINDS.get(kind, kind), ())
    return DEPTH_SIGNALS[kind]

def contact_signals(kind):
    gates = CONTACT_GATES[kind]
    return (*gates, *(gate for gate in gates.values() if gate), *(signal + '_SenderVelocityMagnitude' for signal in gates))

def contact_parameter_patterns():
    return tuple((parameter_address(namespace, kind, '*', signal) for namespace in ('OGB', 'VFH') for (kind, signals) in CONTACT_GATES.items() for signal in signals))

def custom_parameter_patterns(extra):
    if extra.get('contacts', {}).get('enabled', False):
        return tuple(dict.fromkeys((tuple(extra['paths']) if extra['enabled'] else ()) + contact_parameter_patterns()))
    return tuple(dict.fromkeys((tuple(extra['paths']) if extra['enabled'] else ()) + ()))

def contact_strength_limit(extra, channel_limit):
    percent = extra.get('contacts', {}).get('strength_percent')
    if percent is not None:
        return channel_limit * max(0, min(100, float(percent))) / 100
    selected = extra.get('contacts', {}).get('strength_limit')
    if selected is not None:
        return max(0.0, min(float(channel_limit), float(selected)))
    return max(0.0, min(float(channel_limit), channel_limit / 2))

def selection_id(namespace, zone, kind=None):
    if kind in ADVANCED_KINDS:
        return f"@{namespace}.{kind}:{quote(zone, safe='')}"
    if namespace == 'OGB' and (not zone.startswith('@')) and (zone == zone.strip()):
        return zone
    return f"@{namespace}:{quote(zone, safe='')}"

def split_selection(zone):
    (namespace, _kind, name) = selection_details(zone)
    return (namespace, name)

def selection_details(zone):
    if zone.startswith('@') and ':' in zone:
        (protocol, encoded) = zone[1:].split(':', 1)
        (namespace, _, kind) = protocol.partition('.')
        if namespace in NAMESPACES:
            return (namespace, kind if kind in ADVANCED_KINDS else None, unquote(encoded))
    return ('OGB', None, zone)

def zone_label(zone_id):
    (namespace, kind, zone) = selection_details(zone_id)
    suffix = ['新版'] if kind else []
    if namespace != 'OGB':
        suffix.append('TPS' if namespace == 'TPS_Internal' else namespace)
    return ' · '.join((zone, *suffix))

def parameter_address(namespace, kind, zone, signal):
    prefix = 'VFH/Zone' if namespace == 'VFH' else namespace
    return f'{AVATAR_PARAMETER_PREFIX}{prefix}/{kind}/{zone}/{signal}'

@dataclass(frozen=True)
class OGBParameter:
    namespace: str
    kind: str
    zone: str
    signal: str

    @property
    def zone_id(self):
        return selection_id(self.namespace, self.zone, self.kind)

    @property
    def canonical_kind(self):
        return ADVANCED_KINDS.get(self.kind, self.kind)

    @property
    def advanced_depth(self):
        return self.kind in ADVANCED_KINDS and self.namespace != 'TPS_Internal'

    @property
    def physical_value(self):
        return self.signal.endswith('_SenderVelocityMagnitude') or (self.advanced_depth and self.signal in ('LengthMult1', 'LengthMult2', 'DepthRadius', 'DepthSelf_PointSeparation', 'DepthOthers_PointSeparation', 'DepthSelf_SenderLossyScaleZ', 'DepthOthers_SenderLossyScaleZ'))

    def address(self, signal=None):
        if signal is None:
            return parameter_address(self.namespace, self.kind, self.zone, self.signal)
        return parameter_address(self.namespace, self.kind, self.zone, signal)

    @property
    def is_depth(self):
        return any((fnmatchcase(self.signal, pattern) for pattern in depth_signals(self.kind, self.namespace)))

def parse_ogb_parameter(address):
    if not (isinstance(address, str) and address.startswith(AVATAR_PARAMETER_PREFIX)):
        return
    if type(address) is str and len(address) <= 1024:
        return _cached_ogb_parameter(address)
    return _parse_ogb_parameter(address)

@lru_cache(maxsize=8192)
def _cached_ogb_parameter(address):
    return _parse_ogb_parameter(address)

def _parse_ogb_parameter(address):
    parts = address[len(AVATAR_PARAMETER_PREFIX):].split('/')
    if len(parts) >= 5 and parts[:2] == ['VFH', 'Zone']:
        (namespace, kind, zone) = ('VFH', parts[2], parts[3])
        signal = '/'.join(parts[4:])
    elif len(parts) >= 4 and parts[0] in ('OGB', 'TPS_Internal'):
        (namespace, kind, zone) = parts[:3]
        signal = '/'.join(parts[3:])
    else:
        return
    if kind not in CONTACT_GATES or not zone or (not signal):
        return
    return OGBParameter(namespace, kind, zone, signal)

def is_ogb_address(address):
    if not (isinstance(address, str) and address.startswith(AVATAR_PARAMETER_PREFIX)):
        return False
    name = address[len(AVATAR_PARAMETER_PREFIX):]
    return name == 'OGB_ENABLED' or name.split('/')[0] in NAMESPACES

def has_native_ogb_parameters(paths):
    groups = {}
    for param in map(parse_ogb_parameter, paths):
        if param is not None and param.namespace != 'TPS_Internal':
            groups.setdefault((param.namespace, param.kind, param.zone), set()).add(param.signal)
    for (_namespace, kind, _zone), signals in groups.items():
        if kind in ('Pen', 'Orf') and signals.intersection(('PenSelf', 'PenOthers')):
            return True
        if kind == 'Orf' and any({f'Pen{owner}NewRoot', f'Pen{owner}NewTip'} <= signals for owner in ('Self', 'Others')):
            return True
        if kind in ADVANCED_KINDS:
            for owner in ('Self', 'Others'):
                contact = f'Depth{owner}'
                if not {contact, contact + '_PointSeparation'} <= signals:
                    continue
                if kind == 'Plug' and {'LengthMult1', 'LengthMult2'} <= signals:
                    return True
                if kind == 'Socket' and ('DepthRadius' in signals or contact + '_SenderLossyScaleZ' in signals and any(signal.startswith(contact + '_CollisionTag_SPS/Plug/') for signal in signals)):
                    return True
    return False

def zone_address(trigger_type, zone_id, signal):
    (namespace, kind, zone) = selection_details(zone_id)
    kind = kind or ('Orf' if trigger_type == 'sps_socket' else 'Pen')
    return parameter_address(namespace, kind, zone, signal)

def zone_bindings(trigger_type, zone_id):
    kind = 'Orf' if trigger_type == 'sps_socket' else 'Pen'
    advanced = 'Socket' if kind == 'Orf' else 'Plug'
    choices = [(namespace, wire_kind, '*') for namespace in NAMESPACES for wire_kind in (kind, advanced)] if zone_id == '*' else [selection_details(zone_id)]
    return tuple(((parameter_address(namespace, wire_kind or kind, zone, signal), signal) for (namespace, wire_kind, zone) in choices for signal in depth_signals(wire_kind or kind, namespace)))

def extra_ogb_bindings(patterns):
    """Subscribe to the full receiver behind explicit custom OGB selections.

    Close gates and Root/Tip dependencies are read even if the user selected
    only the value. Metadata and gates never become independent output values.
    Generic non-OGB custom paths keep their existing distance calculation.
    """
    bindings = set()
    for pattern in patterns:
        if not pattern.startswith(AVATAR_PARAMETER_PREFIX):
            continue
        parts = pattern[len(AVATAR_PARAMETER_PREFIX):].split('/')
        for namespace in NAMESPACES:
            prefix = ['VFH', 'Zone'] if namespace == 'VFH' else [namespace]
            if len(parts) <= len(prefix):
                if not fnmatchcase('/'.join(prefix) + '/Pen/*/PenSelf', '/'.join(parts)):
                    continue
                (kind_pattern, zone) = ('*', '*')
            else:
                if any((not fnmatchcase(value, part) for (value, part) in zip(prefix, parts))):
                    continue
                tail = parts[len(prefix):]
                kind_pattern = tail[0]
                zone = tail[1] if len(tail) >= 2 else '*'
            for kind in CONTACT_GATES:
                if not fnmatchcase(kind, kind_pattern):
                    continue
                if namespace == 'TPS_Internal':
                    signals = depth_signals(kind, namespace)
                else:
                    signals = (*DEPTH_SIGNALS[kind], *contact_signals(kind))
                bindings.update((parameter_address(namespace, kind, zone, signal) for signal in signals))
    return tuple(sorted(bindings))

def source_selected(patterns, parameter, signal):
    aliases = [signal]
    if signal.endswith('_PointSeparation'):
        aliases.append(signal.removesuffix('_PointSeparation'))
    if signal in CONTACT_GATES[parameter.kind]:
        aliases.append(signal + '_SenderVelocityMagnitude')
    if signal in ('PenSelfNewTip', 'PenOthersNewTip'):
        aliases.append(signal[:-3] + 'Root')
        aliases.append(signal[:-6])
    return any((fnmatchcase(parameter.address(alias), pattern) for alias in aliases for pattern in patterns))
