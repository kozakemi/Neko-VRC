"""Compare scenario traces against trusted Python 3.10 modules extracted from the EXE."""
import argparse
import asyncio
import importlib
import importlib.machinery
import importlib.util
import json
from pathlib import Path
import sys

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root))
from tests.test_recovered_feature_parity import (
    MODULES, soundpad_trace, depth_trace, playlist_trace, integration_trace, digest,
)


async def traces(modules):
    return {'soundpad': soundpad_trace(modules['srv.soundpad']),
            'depth_and_ogb': depth_trace(modules['srv.sps_depth'], modules['srv.ogb_parameters']),
            'playlist': playlist_trace(modules['srv.waveform_playback']),
            'integration': await integration_trace(modules)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--reference', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--suite', choices=('features', 'objects'), default='features')
    args = parser.parse_args()
    if args.suite == 'objects':
        from tests.test_recovered_object_review import MODULES as modules_to_check, traces as run_scenarios
    else:
        modules_to_check, run_scenarios = MODULES, traces
    if sys.version_info[:2] != (3, 10):
        parser.error('Use Python 3.10 for the release modules')
    source, original = {}, {}
    for name in modules_to_check:
        source[name] = importlib.import_module(name)
        path = args.reference / Path(*name.split('.')).with_suffix('.pyc')
        parent, _, leaf = name.rpartition('.')
        alias = (parent + '.' if parent else '') + 'release_' + leaf
        loader = importlib.machinery.SourcelessFileLoader(alias, str(path))
        spec = importlib.util.spec_from_loader(alias, loader)
        module = importlib.util.module_from_spec(spec)
        sys.modules[alias] = module
        loader.exec_module(module)
        original[name] = module
    expected, actual = asyncio.run(run_scenarios(original)), asyncio.run(run_scenarios(source))
    report = {}
    for feature in expected:
        if expected[feature] != actual[feature]:
            raise SystemExit('Release behavior differs: ' + feature)
        report[feature] = {'samples': len(expected[feature]), 'sha256': digest(expected[feature])}
        print('Matched', feature, report[feature])
    args.output.write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
