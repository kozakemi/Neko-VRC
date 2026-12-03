"""Desktop business API and backend composition for Windows frontends.

WPF creates a CurrentUserOnly named pipe and starts this process with its
random pipe name. Transport lives in desktop_ipc; no public control port is added.
"""
import argparse
import copy
import re
import threading
import time
from collections import deque
from pathlib import Path
from loguru import logger
import shocking_vrchat as core
from srv.desktop_ipc import PipeStream, serve_stream, watch_stop_event
from srv.config_manager import validate_config, synchronize_channels, validate_onboarding
from srv.steamvr_autostart import configure_steamvr_autostart, SteamVRAutoStartError

class BackendAPI:

    def __init__(self, config_dir=None, launch_executable=None):
        log_dir = Path(launch_executable).resolve().parent / 'log' if launch_executable and config_dir is None else None
        core.config_init(config_dir, log_dir=log_dir)
        self.manager = core.CONFIG_MANAGER
        self.log_path = str(core.RUN_LOG_PATH)
        (self.settings, self.basic) = (copy.deepcopy(core.SETTINGS), copy.deepcopy(core.SETTINGS_BASIC))
        self.controller = core.ServiceController(event_callback=self.on_event)
        self.avatar = {}
        self.logs = deque(maxlen=100)
        self._last_strength_display = {}
        self.log_lock = threading.Lock()
        self._close_lock = threading.Lock()
        self._closed = False
        self.launch_executable = launch_executable
        self.log_sink = logger.add(self._append_log, level='INFO')
        logger.info('运行日志：{}', self.log_path)

    def _append_log(self, message):
        record = message.record
        extra = record['extra']
        if not extra.get('strength_event'):
            return
        name = '郊狼' if extra['device_kind'] == 'coyote' else '负鼠'

        def pair(calculated, actual, output=0, target=None):
            if actual is not None:
                return f'目标 {(target if target is not None else calculated):g} / 输出 {output:g} / 反馈 {actual}'
            return f"目标 {(target if target is not None else calculated):g} / 输出 {output:g} / 反馈 {'未反馈'}"
        hosts = extra.get('strength_hosts') or ()
        values = '；'.join((pair(item['calculated_strength'], item['actual_strength'], item.get('output_strength', 0), item.get('target_strength')) for item in hosts))
        if not values:
            values = pair(extra['calculated'], extra['actual'])
        line = f"{record['time']:%H:%M:%S}  {name} {extra['channel']}：{values}"
        with self.log_lock:
            key = (extra['device_kind'], extra['channel'])
            if self._last_strength_display.get(key) == values:
                return
            self._last_strength_display[key] = values
            self.logs.append(line)

    def on_event(self, event):
        if event.get('type') == 'avatar':
            self.avatar = event

    def state(self):
        with self.log_lock:
            logs = list(self.logs)
        return {'service': self.controller.state, 'runtime': self.controller.snapshot(), 'avatar': self.avatar, 'logs': logs, 'log_path': self.log_path}

    def initial(self):
        settings = copy.deepcopy(self.settings)
        settings.pop('_waveform_frames', None)
        settings.pop('_waveform_names', None)
        catalog = self.manager.waveform_library.catalog()
        return {'settings': settings, 'basic': copy.deepcopy(self.basic), 'waveforms': {kind: item['enabled'] for (kind, item) in catalog.items()}, 'waveform_catalog': catalog, 'config_path': str(self.manager.path), **self.state()}

    def save(self, settings, basic):
        started = time.perf_counter()
        settings = self.manager.waveform_library.attach(settings)
        basic = copy.deepcopy(basic)
        synchronize_channels(settings, basic)
        validate_config(settings, basic)
        if settings == self.settings and basic == self.basic:
            return self.initial()
        (previous_settings, previous_basic) = (self.settings, self.basic)
        steamvr_applied = False
        try:
            self.controller.apply_settings(settings, basic)
            if settings['general']['steamvr_auto_start'] != previous_settings['general']['steamvr_auto_start']:
                result = configure_steamvr_autostart(self.manager.config_dir, settings['general']['steamvr_auto_start'], executable=self.launch_executable)
                if getattr(result, 'pending_restart', False) is True:
                    raise SteamVRAutoStartError('清单已注册，但 SteamVR 尚未确认；请重启 SteamVR 后重新开启此选项。')
                steamvr_applied = True
            self.manager.save(settings, basic)
        except Exception:
            try:
                self.controller.apply_settings(previous_settings, previous_basic)
            except Exception as rollback_error:
                logger.error('实时配置回退失败：{}', rollback_error)
                if self.controller.runtime is not None:
                    try:
                        self.controller.runtime.device_action('stop')
                    except Exception as stop_error:
                        logger.error('配置回退失败后的暂停未确认：{}', stop_error)
            if steamvr_applied:
                try:
                    configure_steamvr_autostart(self.manager.config_dir, previous_settings['general']['steamvr_auto_start'], executable=self.launch_executable)
                except Exception as rollback_error:
                    logger.warning('SteamVR 自动启动回退未确认：{}', rollback_error)
            raise
        else:
            (self.settings, self.basic) = (copy.deepcopy(settings), copy.deepcopy(basic))
            from srv.diagnostics import record_latency
            record_latency('config.hot_apply_and_persist', started)
            return self.initial()

    def dispatch(self, method, data=None):
        data = data or {}
        if method == 'init':
            return self.initial()
        if method == 'snapshot':
            return self.state()
        if method == 'waveforms':
            return {'catalog': self.manager.waveform_library.catalog()}
        if method == 'waveform_preview':
            return self.manager.waveform_library.preview(data['kind'], data['id'])
        if method == 'play_waveform':
            kind = data.get('kind')
            if kind not in ('coyote', 'opossum') or data.get('id') not in self.manager.waveform_library.catalog()[kind]['enabled']:
                raise ValueError('请选择本设备普通选择框中的波形。')
            if self.controller.runtime is None:
                raise RuntimeError('后台服务未运行。')
            return self.controller.runtime.play_waveform(kind, data.get('channel'), data['id'])
        if method == 'waveform_import':
            report = self.manager.waveform_library.import_paths(data['kind'], data['paths'])
            return {'catalog': self.manager.waveform_library.catalog(), 'report': report}
        if method == 'waveform_select':
            kind = data['kind']
            active = [self.settings['dglab3'][kind][channel]['depth']['waveform'] for channel in ('channel_a', 'channel_b') if self.basic['dglab3'][kind][channel].get('waveform_playback', {}).get('mode', 'fixed') == 'fixed']
            self.manager.waveform_library.select(kind, data['enabled'], active)
            return {'catalog': self.manager.waveform_library.catalog()}
        if method == 'bluetooth_check':
            from bleak.backends.winrt.client import BleakClientWinRT
            from bleak.backends.winrt.scanner import BleakScannerWinRT
            return {'client': BleakClientWinRT.__name__, 'scanner': BleakScannerWinRT.__name__}
        if method == 'save':
            return self.save(data['settings'], data['basic'])
        if method == 'set_theme':
            theme = data.get('theme')
            if theme not in ('system', 'light', 'dark'):
                raise ValueError('无效的主题。')
            settings = copy.deepcopy(self.settings)
            settings['general']['theme'] = theme
            self.manager.save(settings, self.basic)
            self.settings = settings
            return {'theme': theme}
        if method == 'set_onboarding':
            state = validate_onboarding(data)
            settings = copy.deepcopy(self.settings)
            settings['general']['onboarding'] = state
            self.manager.save(settings, self.basic)
            self.settings = settings
            return {'onboarding': state}
        if method == 'start':
            if self.settings['general']['steamvr_auto_start']:
                try:
                    result = configure_steamvr_autostart(self.manager.config_dir, True, executable=self.launch_executable)
                    logger.info(result.message)
                except Exception as exc:
                    logger.warning('SteamVR 自动启动尚未确认：{}', exc)
            self.controller.start(self.settings, self.basic)
            return self.state()
        if method == 'shutdown':
            self.controller.stop()
            return self.state()
        if method == 'qr':
            import qrcode
            code = qrcode.QRCode(border=4)
            content = core.build_qr_content(self.settings)
            code.add_data(content)
            code.make(fit=True)
            return {'matrix': code.get_matrix(), 'content': content, 'url': core.build_websocket_url(self.settings)}
        if method in ('scan', 'connect', 'disconnect', 'stop', 'resume'):
            if self.controller.runtime is None:
                raise RuntimeError('先启动服务。')
            result = self.controller.runtime.device_action(method, data.get('kind'))
            if method == 'scan':
                return result
            return self.state()
        raise ValueError('未知操作。')

    def close(self):
        with self._close_lock:
            if self._closed:
                return
            try:
                self.controller.stop()
            finally:
                self._closed = True
                logger.remove(self.log_sink)

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--pipe', required=True)
    parser.add_argument('--config-dir')
    parser.add_argument('--frontend')
    parser.add_argument('--stop-event')
    parser.add_argument('--isolated-test', action='store_true')
    args = parser.parse_args()
    if not re.fullmatch('NekoVRC-[a-f0-9]{32}', args.pipe):
        raise ValueError('私有管道名称无效。')
    if args.isolated_test:
        if not args.config_dir:
            raise ValueError('隔离测试需要独立配置目录。')
        from srv.oscquery import OSCQueryService, VRChatOSCQueryClient
        OSCQueryService.start = lambda self: None
        VRChatOSCQueryClient.start = lambda self: None
    api = BackendAPI(args.config_dir, args.frontend)
    stop_monitor = threading.Event()
    monitor = None
    if args.stop_event:
        if args.stop_event != 'Local\\' + args.pipe + '-Stop':
            api.close()
            raise ValueError('急停事件名称无效。')
        monitor = threading.Thread(target=watch_stop_event, args=(args.stop_event, api, stop_monitor), daemon=True, name='wpf-emergency-stop')
        monitor.start()
    deadline = time.monotonic() + 15
    while True:
        try:
            stream = PipeStream(args.pipe)
            break
        except OSError:
            if time.monotonic() >= deadline:
                api.close()
                raise
            time.sleep(0.1)
    try:
        serve_stream(stream, api)
    finally:
        stream.close()
        stop_monitor.set()
        if monitor:
            monitor.join(timeout=1)
if __name__ == '__main__':
    main()
