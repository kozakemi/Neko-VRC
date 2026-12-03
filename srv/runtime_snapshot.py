'''Read-only projection of runtime state for all desktop/API consumers.'''

import srv
from srv.handler.shock_handler import ShockHandler

def build_runtime_snapshot(runtime):
    connection = next(iter(srv.get_ws_connections()), None)
    device_states = runtime.router.device_states()
    device_ready = bool(device_states)
    device_channels = {'coyote': {}, 'opossum': {}}
    for handler in runtime.handlers:
        if not isinstance(handler, ShockHandler):
            continue
        info = handler.get_mode_info()
        host = runtime.router.hosts.get(handler.device_kind)
        if runtime.router.config(handler.device_kind)['mode'] == 'bluetooth':
            from srv.waveform import frame_amplitudes
            frame = host.sent_frames[handler.channel] if host and host.connected else '0A0A0A0A00000000'
            info['sent_frame'] = frame
            info['sent_strengths'] = frame_amplitudes(frame)
        if runtime.router.paused:
            info['sent_strengths'] = (0, 0, 0, 0)
        device_strengths = []
        projected = []
        for state in device_states:
            if state['device_kind'] != handler.device_kind:
                continue
            control = state.get('control', {}).get(handler.channel, {})
            if not device_strengths and state.get('transport') == 'app' and control.get('frame'):
                from srv.waveform import frame_amplitudes
                info['sent_frame'] = control['frame']
                info['sent_strengths'] = frame_amplitudes(control['frame'])
            base_limit = runtime.settings['dglab3'][handler.device_kind][f'channel_{handler.channel.lower()}']['strength_limit']
            hardware_limit = 200 if state.get('transport') == 'bluetooth' else int(state.get('strength_max', state['upper_strength']).get(handler.channel, 200))
            source_limit = info.get('source_strength_limit')
            calculation_limit = min(base_limit, hardware_limit, source_limit) if source_limit is not None else min(base_limit, hardware_limit)
            if control.get('source_type'):
                projected.append(control)
            feedback_fault = state.get('output_feedback', {}).get(handler.channel, {}).get('fault', '')
            device_strengths.append({'feedback_fault': feedback_fault, 'slot_id': state['slot_id'], 'device_name': state['device_name'], 'communication_latency': state.get('communication_latency'), 'actual_strength': state.get('reported_strength', state['strength']).get(handler.channel), 'upper_strength': int(state['upper_strength'].get(handler.channel, 0)), 'calculated_strength': 0.0 if runtime.router.paused or feedback_fault else round(control.get('calculated', info.get('uncapped_strength_percentage', info['strength_percentage']) * calculation_limit), 2), 'target_strength': 0.0 if runtime.router.paused or feedback_fault else round(control.get('target', 0.0), 2), 'output_strength': 0.0 if runtime.router.paused or feedback_fault else round(control.get('output', 0.0), 2)})
        if projected:
            selected = max(projected, key=(lambda item: item.get('output', 0)))
            info = {**info, 'trigger_type': selected['source_type'], 'mode': selected['source_type'], 'parameter': selected.get('parameter', ''), 'input_depth': selected.get('input_depth', 0), 'active_zone': selected.get('active_zone', ''), 'waveform': selected.get('waveform') or info['waveform']}
        primary = next(iter(device_strengths), {'actual_strength': None, 'upper_strength': 0})
        device_channels[handler.device_kind][handler.channel] = {**info, 'feedback_fault': '; '.join(dict.fromkeys((item['feedback_fault'] for item in device_strengths if item['feedback_fault']))), 'actual_strength': primary['actual_strength'], 'upper_strength': primary['upper_strength'], 'device_strengths': device_strengths, 'calculated_strength': max((item['calculated_strength'] for item in device_strengths), default=0.0), 'target_strength': max((item['target_strength'] for item in device_strengths), default=0.0), 'output_strength': max((item['output_strength'] for item in device_strengths), default=0.0)}
        continue
    channels = device_channels['coyote']
    return {'connected': device_ready, 'app_connected': connection is not None, 'protocol': getattr(connection, 'protocol_version', '') if connection else '', 'output_paused': runtime.router.paused, 'chatbox_enabled': getattr(getattr(runtime, 'chatbox_manager', None), 'enabled', False), 'panel_chatbox_revision': getattr(getattr(runtime, 'chatbox_manager', None), 'panel_revision', 0), 'bluetooth': {kind: host.snapshot() for kind, host in runtime.router.hosts.items()}, 'device_type': getattr(connection, 'device_type', '') if connection else '', 'device_name': getattr(connection, 'device_name', '') if connection else '', 'devices': list(device_states), 'device_id': device_states[0]['slot_id'] if device_ready else '', 'relay_packets': runtime.relay_packets, 'channels': channels, 'device_channels': device_channels}

