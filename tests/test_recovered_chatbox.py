"""Release-oracle coverage for Chatbox text, independent of legacy 2.0.1 expectations."""
import hashlib
import itertools
import json
import random
import unittest
from srv import advanced_chatbox_manager as chatbox


def formatting_samples(module):
    rng = random.Random(203)
    result = []
    for index in range(1024):
        flags = dict(zip(('show_strength_animation', 'show_channel_limits', 'show_waveform_name', 'show_when_idle', 'show_panel_buttons'), (bool(index & (1 << n)) for n in range(5))))
        manager = module.AdvancedChatboxManager({'chatbox': {'enable': False, **flags}, '_waveform_names': {'coyote': {'custom:test': '中文波形 with spaces'}, 'opossum': {'custom:test': '负鼠波形'}}})
        states = []
        for slot, kind in enumerate(('coyote', 'opossum', 'coyote')[:index % 4]):
            state = {'slot_id': str(slot), 'device_kind': kind, 'upper_strength': {}, 'control': {}, 'channel_output_ready': {}}
            for channel in ('A', 'B'):
                cap = rng.choice((0, 20, 80, 200, -1, float('inf')))
                output = rng.choice((0, -3, 1, 10, 99, 220, float('nan')))
                state['upper_strength'][channel] = cap
                state['control'][channel] = {'cap': cap, 'output': output, 'waveform': 'custom:test'}
                state['channel_output_ready'][channel] = rng.choice((None, True, False))
                manager.channel_enabled[kind][channel] = rng.choice((True, False))
                manager.channel_modes[kind][channel]['strength_percentage'] = rng.choice((0, .25, .75, 1))
                manager.channel_waveforms[kind][channel] = 'custom:test'
            if index % 3 == 0:
                del state['control']
            states.append(state)
        if index % 2:
            manager.panel_displays['A'] = {'channel': 'A', 'visible': True, 'enabled': bool(index % 3), 'sync': bool(index % 5), 'bindings': [{'action': action, 'waveform': 'custom:test'} for action in itertools.islice(itertools.cycle(('none', 'increase', 'decrease', 'reset', 'fire', 'chatbox', 'toggle', 'waveform')), 15)]}
        result.append(manager.format_device_status((), device_states=states))
        result.append(manager._format_limits(states, char_limit=(20, 50, 100, 144)[index % 4], line_limit=index % 10))
    return result


class RecoveredChatboxTests(unittest.TestCase):
    def test_release_formatting_oracle(self):
        samples = formatting_samples(chatbox)
        digest = hashlib.sha256(json.dumps(samples, ensure_ascii=False, allow_nan=False).encode()).hexdigest()
        self.assertEqual(digest, 'f92bf9d1dad8d19264b94b814ed779fb0728e918127d108ad9bd7bdc23fae1c6')

    def test_active_channel_is_not_silently_omitted(self):
        manager = chatbox.AdvancedChatboxManager({'chatbox': {'enable': False}})
        text = manager.format_device_status((), device_states=({'device_kind': 'coyote', 'upper_strength': {'A': 80, 'B': 80}, 'control': {'A': {'output': 40, 'cap': 80}, 'B': {'output': 0, 'cap': 80}}},))
        self.assertEqual(text, '郊狼 A [███\u3000\u3000] 80')


async def delivery_samples(module):
    from types import SimpleNamespace
    from unittest.mock import patch
    manager = module.AdvancedChatboxManager({'chatbox': {'enable': False, 'set_avatar_parameter': False}})
    events = []
    failures = [False]

    def send(address, payload):
        if failures[0]:
            failures[0] = False
            raise OSError('simulated OSC failure')
        events.append((address, payload))

    manager.enabled = True
    manager.osc_client = SimpleNamespace(send_message=send, _sock=SimpleNamespace(close=lambda: events.append(('close', None))))
    state = {'device_kind': 'coyote', 'slot_id': '1', 'upper_strength': {'A': 80, 'B': 80}, 'control': {'A': {'output': 40, 'cap': 80}, 'B': {'output': 0, 'cap': 80}}}
    for now, states in ((100, (state,)), (100.5, (state,)), (102, (state,)), (111, (state,)), (111.1, ())):
        with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: now)):
            await manager.update_chatbox((), device_states=states)
    with patch.object(module, 'time', SimpleNamespace(monotonic=lambda: 112)):
        await manager.update_chatbox((), device_states=(state,))
        failures[0] = True
        await manager.update_chatbox((), device_states=())
        await manager.update_chatbox((), device_states=())
    manager.cleanup()
    return events


class RecoveredChatboxDeliveryTests(unittest.IsolatedAsyncioTestCase):
    async def test_osc_refresh_disconnect_and_failed_clear_retry(self):
        text = '郊狼 A [███\u3000\u3000] 80'
        self.assertEqual(await delivery_samples(chatbox), [
            ('/chatbox/input', [text, True, False]),
            ('/chatbox/input', [text, True, False]),
            ('/chatbox/input', ['', True, False]),
            ('/chatbox/input', [text, True, False]),
            ('/chatbox/input', ['', True, False]),
            ('close', None),
        ])
