"""Exercise restored service lifetime without connecting to physical devices."""
import asyncio
import copy
import socket
import tempfile
import time
import unittest
from unittest.mock import patch

from srv.desktop_backend import BackendAPI
import neko_recovery_patch

neko_recovery_patch.install()


class RuntimeTests(unittest.TestCase):
    def test_start_background_services_and_clean_shutdown(self):
        with tempfile.TemporaryDirectory() as directory:
            api = BackendAPI(config_dir=directory)
            runtime = None
            try:
                settings = copy.deepcopy(api.settings)
                for section in ('osc', 'ws', 'web_server'):
                    with socket.socket() as sock:
                        sock.bind(('127.0.0.1', 0))
                        port = sock.getsockname()[1]
                    settings[section].update(listen_host='127.0.0.1', listen_port=port)
                # Network discovery is tested separately; no multicast/hardware required.
                with patch('srv.oscquery.OSCQueryService.start'), patch('srv.oscquery.OSCQueryService.stop'):
                    api.controller.start(settings, copy.deepcopy(api.basic))
                    runtime = api.controller.runtime
                    time.sleep(.3)
                    self.assertEqual(api.controller.state, 'running')
                    self.assertTrue(runtime.thread.is_alive())
                    async def inspect_tasks():
                        names = {task.get_coro().__qualname__ for task in asyncio.all_tasks() if not task.done()}
                        return names
                    names = asyncio.run_coroutine_threadsafe(inspect_tasks(), runtime.loop).result(3)
                    for expected in ('DeviceRouter.supervise_feedback', 'WorldGameBridge.run', 'DeviceRuntime._diagnostics_task'):
                        self.assertIn(expected, names)
                    api.close()
                    self.assertIsNone(runtime.thread)
            finally:
                api.close()
                from loguru import logger
                logger.remove()


class ValidationTests(unittest.TestCase):
    def test_invalid_onboarding_and_playlist_are_rejected(self):
        from srv.config_manager import validate_onboarding
        from srv.waveform_playback import validate_playback
        for item in (None, {}, {'device':'coyote','status':'pending','step':-1}, {'device':'bad','status':'pending','step':0}):
            with self.subTest(item=item), self.assertRaises(ValueError):
                validate_onboarding(item)
        for duration in (-1, 0, 9, 301, True, '30', float('nan'), float('inf'), 10.5):
            with self.subTest(duration=duration), self.assertRaises(ValueError):
                validate_playback({'duration_seconds':duration})

    def test_feedback_confirms_only_new_valid_observations(self):
        from srv.output_feedback import OutputFeedback
        guard = OutputFeedback()
        guard.observe(0, 1.0, 1)
        self.assertEqual(guard.reported, 0)
        guard.expect(30, 2.0, 3.0)
        guard.observe(30, 2.1, 2)
        self.assertTrue(guard.confirmed)
        guard.observe(60, 1.5, 1)
        self.assertEqual(guard.reported, 30)
        for value in (None, -1, 201, True, 2.5, '30'):
            guard.observe(value, 2.2, 3)
            self.assertEqual(guard.reported, 30)

    def test_playlist_and_depth_envelope(self):
        from srv.waveform_playback import WaveformPlayer
        from srv.depth_curve import map_depth_to_strength
        player = WaveformPlayer()
        player.configure({'mode':'playlist','items':[{'id':'a'}, {'id':'b'}], 'duration_seconds':10}, 'fixed')
        self.assertEqual(player.current, 'a')
        player.advance(15, False)
        self.assertEqual(player.current, 'a')
        player.advance(10, True)
        self.assertEqual(player.current, 'b')
        self.assertEqual(map_depth_to_strength(0, (100,100,100,100,100,100)), 0)
        self.assertAlmostEqual(map_depth_to_strength(.5), .5)

    def test_launcher_registration_rejects_corrupt_fields_preserving_file(self):
        from pathlib import Path
        from srv.steamvr_launcher import registration
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / 'steamvr/launcher-registration.json'
            path.parent.mkdir()
            for value in ('{}', '{"driver":1,"runtime":"a","executable":"b"}'):
                path.write_text(value)
                with self.assertRaises(ValueError):
                    registration(directory)
                self.assertEqual(path.read_text(), value)

    def test_legacy_missing_frequency_uses_device_default(self):
        from srv.config_manager import migrate_sps_schema, DEFAULT_SETTINGS
        settings, basic = migrate_sps_schema({}, {})
        for kind in ('coyote', 'opossum'):
            for channel in ('channel_a', 'channel_b'):
                self.assertEqual(settings['dglab3'][kind][channel]['depth'],
                                 DEFAULT_SETTINGS['dglab3'][kind][channel]['depth'])

    def test_source_launcher_selects_recovered_product(self):
        from pathlib import Path
        import shocking_vrchat as core
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            recovered = root / 'products/v2.0.3/Neko-VRC-WinUI-win-x64/Neko-VRC.exe'
            recovered.parent.mkdir(parents=True)
            recovered.touch()
            with patch.object(core, 'APP_DIR', root), patch('sys.argv', ['neko_vrc.py']), \
                    patch('subprocess.CREATE_NO_WINDOW', 0, create=True), patch('subprocess.Popen') as launch:
                core.main()
            self.assertEqual(launch.call_args.args[0], [str(recovered)])
