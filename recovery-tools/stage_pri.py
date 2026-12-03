"""Stage dependency PRI files once, without also indexing their loose resource copies."""
import hashlib
import json
from pathlib import Path
import shutil
import sys

assets, output, stage = map(Path, sys.argv[1:])
document = json.loads(assets.read_text())
package_roots = [Path(path) for path in document['packageFolders']]
selected = {}

def include(path):
    if path.name.lower() == 'neko-vrc.pri':
        return
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    key = path.name.lower()
    if key in selected:
        if selected[key][0] != digest:
            raise ValueError(f'Conflicting dependency PRI: {path}, {selected[key][1]}')
        return
    selected[key] = (digest, path)

for path in output.rglob('*.pri'):
    include(path)
for name, library in document['libraries'].items():
    if library.get('type') != 'package':
        continue
    package = next((root / library['path'] for root in package_roots if (root / library['path']).is_dir()), None)
    if package is None:
        raise FileNotFoundError(name)
    for path in (package / 'runtimes-framework/win-x64/native').glob('*.pri'):
        include(path)
    for target in document['targets'].values():
        for relative in target.get(name, {}).get('runtime', {}):
            adjacent = (package / relative).with_suffix('.pri')
            if adjacent.is_file():
                include(adjacent)
for _, path in selected.values():
    shutil.copy2(path, stage / path.name)
    print('Indexed dependency PRI:', path.name)
if not any('microsoft.ui.xaml' in name for name in selected):
    raise ValueError('WinUI theme PRI missing')
if not any('settingscontrols' in name for name in selected):
    raise ValueError('SettingsControls PRI missing')
