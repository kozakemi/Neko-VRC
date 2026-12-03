'''Independent source envelopes, followed by one per-host maximum. No I/O.'''

from srv.output_control import advance_control
from srv.strength_response import ResponseEnvelope, validate_response
DIRECT_RESPONSE = validate_response(dict(rise_time=0, fall_time=0, boost_percent=0))

def mix_sources(record, sources, base, maximum, now, addition):
    inputs = record.setdefault('inputs', {})
    live = set()
    plans = []
    for source in sources:
        if source.get('deadline') is not None and now >= source['deadline']:
            continue
        key = source['id']
        live.add(key)
        attachment = source.get('attachment', False)
        previous = inputs.get(key)
        if previous is None or previous.get('attachment') != attachment:
            inputs[key] = (previous := dict(envelope=ResponseEnvelope(), time=now - 0.1, attachment=attachment))
        plan = advance_control(previous, source['frame'], source['ratio'], source.get('gain', 1) if attachment else 1, source['response'] if attachment else DIRECT_RESPONSE, base, maximum, now, source.get('source_limit'), addition if attachment else 0)
        plan.update(source_type=source['source_type'], source_id=key, attachment=attachment, parameter=source.get('parameter', ''), active_zone=source.get('zone', ''), input_depth=source.get('depth', source['ratio']), waveform=source.get('waveform', ''), deadline=source.get('deadline'))
        plans.append(plan)
    record['inputs'] = {key: value for key, value in inputs.items() if key in live}
    if not plans:
        return
    winner = max(plans, key=(lambda plan: (plan['output'], plan['calculated'])))
    record.update(winner)
    if winner['output'] <= 0 and winner['calculated'] <= 0:
        record['source_type'] = ''
    record['sources'] = {plan['source_id']: {key: plan[key] for key in ('calculated', 'target', 'output', 'addition', 'attachment', 'source_type')} for plan in plans}
    return winner

