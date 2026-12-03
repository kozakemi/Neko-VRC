'''SteamVR offline launcher preference and dashboard manifest compatibility.'''

import json
import sys
from dataclasses import dataclass
from pathlib import Path
APPLICATION_KEY = 'org.vrchatnext.shocking-vrchat'
MANIFEST_FILENAME = 'shocking-vrchat.vrmanifest'

class SteamVRAutoStartError(RuntimeError):
    '''Raised when SteamVR cannot confirm an auto-start change.'''

@dataclass(frozen=True)
class SteamVRAutoStartResult:
    enabled: bool
    pending_restart: bool
    message: str

def current_launch_target():
    '''Return the binary and optional argument SteamVR should launch.'''

    executable = Path(sys.executable).resolve()
    if getattr(sys, 'frozen', False):
        return executable, ''
    windowed = executable.with_name('pythonw.exe')
    if windowed.exists():
        executable = windowed
    script = Path(__file__).resolve().parents[1] / 'neko_vrc.py'
    return executable, f'"{script}"'

def build_manifest(executable, arguments=''):
    application = {'app_key': APPLICATION_KEY, 'launch_type': 'binary', 'binary_path_windows': str(Path(executable).resolve()), 'is_dashboard_overlay': True, 'strings': {'en_us': {'name': 'Neko-VRC', 'description': 'VRChat OSC controller for DG-LAB Coyote and Opossum devices'}, 'zh_cn': {'name': 'Neko-VRC', 'description': '用于 DG-LAB 郊狼和负鼠设备的 VRChat OSC 控制程序'}}}
    if arguments:
        application['arguments'] = str(arguments)
    return {'source': 'builtin', 'applications': [application]}

def write_manifest(config_dir, executable=None, arguments=None):
    manifest_dir = Path(config_dir) / 'steamvr'
    manifest_dir.mkdir(parents=True, exist_ok=True)
    manifest_path = manifest_dir / MANIFEST_FILENAME
    if executable is None:
        executable, detected_arguments = current_launch_target()
        if arguments is None:
            arguments = detected_arguments
    if arguments is None:
        arguments = ''
    document = build_manifest(executable, arguments)
    from srv.persistence import atomic_write_text
    atomic_write_text(manifest_path, json.dumps(document, ensure_ascii=False, indent=2) + '\n')
    return manifest_path

def configure_steamvr_autostart(config_dir, enabled, *, executable=None, arguments=None):
    '''Persist a verified local launch preference; no active OpenVR connection.'''

    from srv.steamvr_launcher import configure_launcher
    if executable is None:
        executable, detected = current_launch_target()
        if arguments is None:
            arguments = detected
    if arguments is None:
        arguments = '--steamvr-launch'
    try:
        configure_launcher(config_dir, bool(enabled), executable, arguments)
    except Exception as exc:
        raise SteamVRAutoStartError(str(exc)) from exc
    if enabled:
        return SteamVRAutoStartResult(bool(enabled), False, 'SteamVR 跟随启动已启用。')
    return SteamVRAutoStartResult(bool(enabled), False, 'SteamVR 跟随启动已关闭。')

# WARNING: Decompyle incomplete
