'''Transport-independent connection snapshots, including legacy App peers.'''

from srv.diagnostics import websocket_latency

def connection_device_states(connection, default_name=None):
    getter = getattr(connection, 'get_device_states', None)
    if getter is not None:
        return getter()
    device_type = getattr(connection, 'device_type', None) or 'COYOTE_030'
    strength = dict(connection.strength)
    maximum = dict(getattr(connection, 'strength_max', {'A': 200, 'B': 200}))
    get_upper = getattr(connection, 'get_upper_strength', None)
    return ({'slot_id': getattr(connection, 'slot_id', None) or connection.uuid, 'device_type': device_type, 'device_kind': 'opossum' if device_type == 'OVC_1' else 'coyote', 'device_name': getattr(connection, 'device_name', None) or default_name, 'strength': strength, 'reported_strength': dict(getattr(connection, 'reported_strength', strength)), 'reported_strength_at': dict(getattr(connection, 'reported_strength_at', {})), 'reported_strength_revision': dict(getattr(connection, 'reported_strength_revision', {})), 'strength_max': maximum, 'upper_strength': {channel: get_upper(channel) if get_upper else maximum[channel] for channel in ('A', 'B')}, 'communication_latency': websocket_latency(getattr(connection, 'ws_conn', None))},)

