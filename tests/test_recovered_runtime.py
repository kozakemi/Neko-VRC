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
