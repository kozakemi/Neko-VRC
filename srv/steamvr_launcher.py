'''Offline registration and per-user preferences for our launch-only driver.'''

import configparser
import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
from srv.persistence import atomic_write_bytes, atomic_write_text
from srv.app_paths import config_directory, local_directory
DRIVER_NAME = 'neko_vrc_launcher'
LAUNCH_INI = 'launch.ini'
REGISTRATION = 'launcher-registration.json'

def default_config_dir():
    return config_directory()

def launch_path(config_dir):
    return Path(config_dir) / 'steamvr' / LAUNCH_INI

def read_launch(config_dir):
    path = launch_path(config_dir)
    if not path.exists():
        return {}
    parser = configparser.ConfigParser(interpolation=None)
    try:
        parser.read_string(path.read_text(encoding='utf-16'))
        data = dict(parser['launch'])
        if data.get('owner') != 'Neko-VRC' or data.get('enabled') not in ('0', '1') or not data.get('executable'):
            raise ValueError('missing launch fields')
        return data
    except (UnicodeError, configparser.Error, KeyError, ValueError) as exc:
        raise ValueError(f'SteamVR 启动配置损坏，原文件已保留，请修复后重试：{path}') from exc

def write_launch(config_dir, enabled, executable, arguments=''):
    executable = str(Path(executable).resolve())
    if any((c in executable + arguments for c in '\r\n\x00')):
        raise ValueError('SteamVR 启动路径或参数无效。')
    parser = configparser.ConfigParser(interpolation=None)
    parser['launch'] = {'owner': 'Neko-VRC', 'enabled': '1' if enabled else '0', 'executable': executable, 'arguments': arguments}
    stream = io.StringIO()
    parser.write(stream, space_around_delimiters=False)
    atomic_write_text(launch_path(config_dir), stream.getvalue(), encoding='utf-16')

def find_steamvr_root(root=None):
    if root:
        candidates = [Path(root)]
    else:
        candidates = []
        paths = local_directory() / 'openvr/openvrpaths.vrpath'
        try:
            document = json.loads(paths.read_text(encoding='utf-8-sig'))
            runtimes = document.get('runtime', []) if isinstance(document, dict) else []
            if isinstance(runtimes, list):
                candidates.extend((Path(p) for p in runtimes if isinstance(p, str)))
        except (OSError, ValueError, TypeError):
            pass
        if os.name == 'nt':
            import winreg
            try:
                with winreg.OpenKey(winreg.HKEY_CURRENT_USER, 'Software\\Valve\\Steam') as key:
                    candidates.append(Path(winreg.QueryValueEx(key, 'SteamPath')[0]) / 'steamapps/common/SteamVR')
            except OSError:
                pass
    for candidate in candidates:
        if (candidate / 'bin/win64/vrpathreg.exe').is_file():
            return candidate.resolve()
    raise RuntimeError('未找到 SteamVR，请在安装程序中选择包含 bin\\win64\\vrpathreg.exe 的 SteamVR 目录。')

def driver_payload(executable):
    folder = Path(executable).resolve().parent
    metadata = json.loads((folder / 'steamvr-launcher.json').read_text(encoding='utf-8-sig'))
    relative = Path(metadata['driver_path'])
    target = (folder / relative).resolve()
    if relative.is_absolute() or not target.is_relative_to(folder / 'steamvr-driver') or target.name != DRIVER_NAME:
        raise ValueError('SteamVR 启动驱动路径无效。')
    binary = target / f'bin/win64/driver_{DRIVER_NAME}.dll'
    if not (binary.is_file() and (target / 'driver.vrdrivermanifest').is_file()):
        raise RuntimeError('SteamVR 启动支持文件不完整，请重新安装程序。')
    if hashlib.sha256(binary.read_bytes()).hexdigest() != metadata['sha256']:
        raise RuntimeError('SteamVR 启动驱动校验失败，请重新安装程序。')
    if json.loads((target / 'driver.vrdrivermanifest').read_text(encoding='utf-8'))['name'] != DRIVER_NAME:
        raise ValueError('SteamVR 启动驱动清单名称无效。')
    return target

def run_pathreg(root, action, path):
    result = subprocess.run([str(root / 'bin/win64/vrpathreg.exe'), action, str(path)], capture_output=True, timeout=15, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    if result.returncode:
        raise RuntimeError(f'SteamVR 驱动{action}失败（{result.returncode}），请检查目录和写入权限。')

def registration(config_dir):
    path = Path(config_dir) / 'steamvr' / REGISTRATION
    try:
        record = json.loads(path.read_text(encoding='utf-8-sig'))
        def valid(item):
            return isinstance(item, dict) and all(isinstance(item.get(key), str) and item[key] for key in ('driver', 'runtime', 'executable'))

        if not valid(record) or not isinstance(record.get('retired', []), list) or not all(valid(item) for item in record.get('retired', [])):
            raise ValueError('invalid registration record')
        return record
    except FileNotFoundError:
        return {}
    except (UnicodeError, ValueError) as exc:
        raise ValueError(f'SteamVR 启动登记损坏，原文件已保留，请修复后重试：{path}') from exc

def owned_driver(record, executable):
    """Never remove another application or another installation's driver."""

    try:
        folder = Path(executable).resolve().parent
        target = Path(record['driver']).resolve()
        return Path(record['executable']).resolve() == Path(executable).resolve() and target.name == DRIVER_NAME and target.is_relative_to(folder / 'steamvr-driver')
    except (KeyError, TypeError, ValueError):
        return False

def install_launcher(config_dir, executable, *, root=None, runner=run_pathreg):
    executable = Path(executable).resolve()
    if not executable.is_file():
        raise RuntimeError('Neko-VRC 程序不存在。')
    target = driver_payload(executable)
    old = registration(config_dir)
    if root is None and old.get('runtime'):
        try:
            runtime = find_steamvr_root(old['runtime'])
        except RuntimeError:
            runtime = find_steamvr_root()
    else:
        runtime = find_steamvr_root(root)
    if old.get('driver') == str(target) and old.get('runtime') == str(runtime):
        runner(runtime, 'adddriver', target)
    else:
        write_launch(config_dir, False, executable, '--steamvr-launch')
        runner(runtime, 'adddriver', target)
    retired = list(old.get('retired', []))
    if old.get('driver') != str(target) and owned_driver(old, old.get('executable', executable)):
        retired.append({key: old[key] for key in ('driver', 'runtime', 'executable')})
    try:
        document = {'driver': str(target), 'runtime': str(runtime), 'executable': str(executable), 'version': 1, 'retired': retired}
        atomic_write_text(Path(config_dir) / 'steamvr' / REGISTRATION, json.dumps(document, ensure_ascii=False) + '\n')
    except Exception:
        if old.get('driver') != str(target):
            runner(runtime, 'removedriver', target)
        raise
    for item in retired:
        if owned_driver(item, item.get('executable', executable)):
            runner(find_steamvr_root(item['runtime']), 'removedriver', Path(item['driver']))
    if retired:
        document['retired'] = []
        atomic_write_text(Path(config_dir) / 'steamvr' / REGISTRATION, json.dumps(document, ensure_ascii=False) + '\n')
    disable_legacy_autostart(runtime)
    return runtime

def disable_legacy_autostart(runtime):
    '''Migrate only our old API autostart flag; never edit other apps.'''

    paths = local_directory() / 'openvr/openvrpaths.vrpath'
    folders = []
    try:
        document = json.loads(paths.read_text(encoding='utf-8-sig'))
        if isinstance(document, dict) and isinstance(document.get('runtime'), list) and isinstance(document.get('config'), list):
            if any((Path(p).resolve() == runtime for p in document['runtime'] if isinstance(p, str))):
                folders = [Path(p) for p in document['config'] if isinstance(p, str)]
    except (OSError, ValueError, TypeError):
        pass
    if not folders:
        if len(runtime.parents) >= 3:
            folders = [runtime.parents[2] / 'config']
    for folder in folders:
        path = folder / 'vrappconfig/org.vrchatnext.shocking-vrchat.vrappconfig'
        if not path.is_file():
            continue
        try:
            document = json.loads(path.read_text(encoding='utf-8-sig'))
            if not isinstance(document, dict):
                raise ValueError('invalid legacy app metadata')
        except (UnicodeError, ValueError) as exc:
            raise ValueError(f'SteamVR 旧启动配置损坏，原文件已保留，请修复后重试：{path}') from exc
        if document.get('autolaunch') is True:
            document['autolaunch'] = False
            atomic_write_text(path, json.dumps(document, ensure_ascii=False, indent=2) + '\n')

def configure_launcher(config_dir, enabled, executable, arguments='--steamvr-launch', *, root=None, runner=run_pathreg):
    path = launch_path(config_dir)
    read_launch(config_dir)
    previous = path.read_bytes() if path.exists() else None
    try:
        if enabled:
            install_launcher(config_dir, executable, root=root, runner=runner)
        write_launch(config_dir, enabled, executable, arguments)
        return
    except Exception:
        if previous is not None:
            atomic_write_bytes(path, previous)
            raise
        if path.exists():
            path.unlink()
        raise

def uninstall_launcher(config_dir, executable, *, runner=run_pathreg):
    record = registration(config_dir)
    if not owned_driver(record, executable):
        return False
    launch = read_launch(config_dir)
    if launch.get('executable') and Path(launch['executable']).resolve() == Path(executable).resolve():
        write_launch(config_dir, False, executable, launch.get('arguments', '--steamvr-launch'))
    runner(find_steamvr_root(record['runtime']), 'removedriver', Path(record['driver']))
    for item in record.get('retired', []):
        if owned_driver(item, item.get('executable', executable)):
            runner(find_steamvr_root(item['runtime']), 'removedriver', Path(item['driver']))
    (Path(config_dir) / 'steamvr' / REGISTRATION).unlink(missing_ok=True)
    return True

def setup_main(argv=None):
    '''Compatibility entry point; installer transactions are a separate module.'''

    from srv.steamvr_setup import main
    return main(argv)

