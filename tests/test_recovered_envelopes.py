"""Deterministic output-planning trace compared with the original v2.0.3 release."""
import hashlib
import json
import random
import unittest


def output_trace_digest():
    from srv.source_mixer import mix_sources
    from srv.strength_response import validate_response
    rng = random.Random(203)
    record = {}
    trace = []
    now = 10.0
    for step in range(300):
        now += rng.choice((.05, .1, .2, .5))
        sources = []
        for index in range(3):
            if rng.random() < .25:
                continue
            response = validate_response({'rise_time':rng.choice((0,.3,1)), 'fall_time':rng.choice((0,.3,1)), 'boost_percent':rng.choice((0,10,50))})
            sources.append(dict(id=str(index), source_type='sps_socket' if index == 0 else 'panel',
                                attachment=index == 0, frame='0A0A0A0A64646464', ratio=rng.random(),
                                gain=rng.choice((1,1.1,1.5)), response=response,
                                source_limit=rng.choice((None,30,100)), deadline=now + rng.choice((-.1,.1,1))))
        plan = mix_sources(record, sources, rng.choice((20,50,100)), 200, now, rng.choice((0,5,10)))
        trace.append(plan)
    from srv.channel_modulation import IntensityAdditions, DepthSpeed, validate_modulation
    from srv.strength_response import MotionTracker
    import math
    additions = IntensityAdditions(random.Random(203))
    modulation = validate_modulation({'random':{'enabled':True,'interval':[1,2],'duration':[1,2]},
                                      'increment':{'enabled':True,'interval':[1,2],'restore':1}})
    motion, speed = MotionTracker(), DepthSpeed()
    response = validate_response({})
    for step in range(600):
        now = step * .05
        depth = .5 + .4 * math.sin(now * 12)
        motion.observe('zone', depth, now, response)
        speed.sample('zone', depth, now)
        additions.output_active = step % 80 < 50
        trace.append([additions.advance(now, modulation), speed.level('zone', now), motion.state(now, response)])
    # Normalize floats across platforms without losing meaningful output differences.
    def normalize(value):
        if isinstance(value, float):
            return round(value, 8)
        if isinstance(value, dict):
            return {key:normalize(item) for key,item in value.items()}
        if isinstance(value, (list, tuple)):
            return [normalize(item) for item in value]
        return value
    payload = json.dumps(normalize(trace), sort_keys=True, separators=(',', ':')).encode()
    return hashlib.sha256(payload).hexdigest()


class OriginalOutputOracleTests(unittest.TestCase):
    def test_output_plans_and_motion_match_original_release(self):
        self.assertEqual(output_trace_digest(), 'e4888ac33f63f77d91335344646b3a11d5337a84e799c36923cc609e7751c8b2')
