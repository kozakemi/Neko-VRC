"""Small source restoration helper, used only during recovery."""
import ast
from pathlib import Path
import textwrap

def replace(path, functions):
    path=Path(path);text=path.read_text();tree=ast.parse(text);changes=[]
    def visit(body,prefix=''):
        for n in body:
            if isinstance(n,(ast.FunctionDef,ast.AsyncFunctionDef,ast.ClassDef)):
                name=prefix+n.name
                if name in functions:
                    start=min([n.lineno]+[d.lineno for d in n.decorator_list])
                    source=textwrap.dedent(functions[name]).strip()+'\n'
                    changes.append((start,n.end_lineno,textwrap.indent(source,' '*n.col_offset)))
                if isinstance(n,ast.ClassDef):visit(n.body,name+'.')
    visit(tree.body)
    if len(changes)!=len(functions):raise ValueError((path,functions.keys(),len(changes)))
    lines=text.splitlines(keepends=True)
    for start,end,replacement in sorted(changes,reverse=True):lines[start-1:end]=[replacement]
    output=''.join(lines);ast.parse(output);path.write_text(output)
