'''Installer transactions, isolated from device services and runtime startup.'''

import argparse
from dataclasses import dataclass
from pathlib import Path
from srv.app_paths import CONFIG_FILENAME
from srv.persistence import atomic_write_bytes, atomic_write_text
from srv import steamvr_launcher as launcher

@dataclass(frozen=True)
class FileSnapshot:
    path: Path
    contents: bytes | None
    @classmethod
    def capture(cls, path):
        try:
            return cls(path, path.read_bytes())
        except FileNotFoundError:
            return cls(path, None)

    def restore(self):
        current = self.capture(self.path).contents
        if current == self.contents:
            return
        if self.contents is None:
            self.path.unlink(missing_ok=True)
            return
        atomic_write_bytes(self.path, self.contents)


def _read_settings(path):
    if not path.exists():
        return
    import yaml
    try:
        document = yaml.safe_load(path.read_text(encoding='utf-8-sig'))
        if not (isinstance(document, dict) and isinstance(document.get('settings'), dict)):
            raise ValueError('invalid settings document')
        general = document['settings'].get('general', {})
        if not isinstance(general, dict) or type(general.get('steamvr_auto_start', False)) is not bool:
            raise ValueError('invalid SteamVR preference')
        return document
    except (UnicodeError, yaml.YAMLError, ValueError) as exc:
        raise ValueError(f'配置文件损坏，原文件已保留，请修复后重试：{path}') from exc

def _install(config_dir, executable, root, enabled):
    path = config_dir / CONFIG_FILENAME
    document = _read_settings(path)
    launcher.read_launch(config_dir)
    launcher.install_launcher(config_dir, executable, root=root)
    if document is not None:
        general = document['settings'].setdefault('general', {})
        if general.get('steamvr_auto_start', False) != enabled:
            import yaml
            general['steamvr_auto_start'] = enabled
            atomic_write_text(path, yaml.safe_dump(document, allow_unicode=True, sort_keys=False))
    elif enabled:
        from srv.config_manager import ConfigManager
        manager = ConfigManager(config_dir=config_dir)
        settings, basic = manager.load()
        settings['general']['steamvr_auto_start'] = True
        manager.save(settings, basic)
    launcher.write_launch(config_dir, enabled, executable, '--steamvr-launch')

def main(argv=None):
    parser = argparse.ArgumentParser()
    parser.add_argument('--steamvr-setup', choices=('install', 'uninstall'), required=True)
    parser.add_argument('--frontend', required=True)
    parser.add_argument('--steamvr-root')
    parser.add_argument('--config-dir')
    parser.add_argument('--enabled', choices=('0', '1'), default='0')
    parser.add_argument('--result-file')
    args = parser.parse_args(argv)
    config_dir = Path(args.config_dir) if args.config_dir else launcher.default_config_dir()
    snapshots = ()
    try:
        if args.steamvr_setup == 'uninstall':
            launcher.uninstall_launcher(config_dir, args.frontend)
        else:
            snapshots = tuple((FileSnapshot.capture(path) for path in (launcher.launch_path(config_dir), config_dir / CONFIG_FILENAME)))
            _install(config_dir, args.frontend, args.steamvr_root, args.enabled == '1')
        if args.result_file:
            atomic_write_text(args.result_file, 'OK\n')
        return 0
    except Exception as exc:
        errors = [str(exc)]
        for snapshot in snapshots:
            try:
                snapshot.restore()
            except Exception as rollback_error:
                errors.append(f'回退未完成：{snapshot.path}: {rollback_error}')
                continue
            if args.result_file:
                try:
                    atomic_write_text(args.result_file, '\n'.join(errors) + '\n')
                except OSError:
                    pass
            return 1

