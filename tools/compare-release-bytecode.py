"""Inventory restored Python against trusted EXE-extracted .pyc files using Python 3.10.

This is an instruction comparison, not proof of complete runtime equivalence.
Unmatched symbols must be reviewed or covered by behavior oracles. No reference
code is executed. Keep the extracted release outside the source/build payload.
"""
import argparse
import dis
import hashlib
import json
import marshal
from pathlib import Path
import sys
import types


def symbols(code, parent=''):
    counts = {}
    for item in code.co_consts:
        if isinstance(item, types.CodeType):
            counts[item.co_name] = counts.get(item.co_name, 0) + 1
            suffix = '' if counts[item.co_name] == 1 else '#' + str(counts[item.co_name])
            name = parent + item.co_name + suffix
            yield name, item
            yield from symbols(item, name + '.')


def canonical(code):
    raw = list(dis.get_instructions(code))
    instructions = [item for item in raw if item.opname not in ('NOP', 'EXTENDED_ARG')]
    labels = {item.offset: next((i for i, target in enumerate(instructions) if target.offset >= item.offset), len(instructions)) for item in raw}

    def constant(value):
        if isinstance(value, types.CodeType):
            return canonical(value)
        if isinstance(value, (frozenset, set)):
            return sorted(repr(item) for item in value)
        return repr(value)

    return [code.co_argcount, code.co_posonlyargcount, code.co_kwonlyargcount,
            [(item.opname, labels[item.argval] if item.opcode in dis.hasjabs + dis.hasjrel else constant(item.argval)) for item in instructions]]


def inventory(source, reference):
    rows = []
    for path in sorted(reference.rglob('*.pyc')):
        if '__pycache__' in path.relative_to(reference).parts:
            continue
        relative = path.relative_to(reference).with_suffix('.py')
        current = source / relative
        if not current.is_file():
            rows.append({'file': relative.as_posix(), 'missing_module': True})
            continue
        reference_code = marshal.loads(path.read_bytes()[16:])
        old = dict(symbols(reference_code))
        new = dict(symbols(compile(current.read_text(encoding='utf-8'), relative.as_posix(), 'exec')))
        folded = [name for name in set(old) - set(new) if old[name].co_name.startswith('<') and any(
            candidate.rsplit('.', 1)[0] == name.rsplit('.', 1)[0] and canonical(old[name]) == canonical(code)
            for candidate, code in new.items())]
        rows.append({'file': relative.as_posix(),
                     'reference_sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
                     'source_sha256': hashlib.sha256(current.read_bytes()).hexdigest(),
                     'matched': [name for name in old if name in new and canonical(old[name]) == canonical(new[name])],
                     'different': [name for name in old if name in new and canonical(old[name]) != canonical(new[name])],
                     'folded_duplicate_comprehensions': sorted(folded),
                     'missing': sorted(set(old) - set(new) - set(folded)), 'extra': sorted(set(new) - set(old))})
    return {'scope': 'all nested code objects; excludes module initialization; ignores filenames, line tables, NOP and EXTENDED_ARG',
            'limits': 'matching instructions depend on their globals; differences are not automatically defects; does not verify hardware or C# runtime',
            'modules': len(rows), 'matched': sum(len(row.get('matched', [])) for row in rows),
            'different': sum(len(row.get('different', [])) for row in rows),
            'missing': sum(len(row.get('missing', [])) for row in rows),
            'files': rows}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument('--reference', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    if sys.version_info[:2] != (3, 10):
        parser.error('Use Python 3.10 to compare the release bytecode')
    report = inventory(args.source.resolve(), args.reference.resolve())
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({key: report[key] for key in ('modules', 'matched', 'different', 'missing')}))


if __name__ == '__main__':
    main()
