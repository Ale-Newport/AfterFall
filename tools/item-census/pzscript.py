"""Reader for the block-structured script files of a locally installed reference game.

It only reads structure (module / item / craftRecipe / vehicle / fluid blocks and their
top-level ``Key = Value`` lines) for a local research index; census.py decides what of it
is kept, and nothing read here is shipped with AFTERFALL.
"""
import os
import re

_HEAD = re.compile(r'^\s*(module|item|craftRecipe|vehicle|fluid|evolvedrecipe)\s+([^\s{]+)\s*(\{)?\s*$|^\s*(fixing)\s+([^{]+?)\s*(\{)?\s*$')
_PROP = re.compile(r'^\s*([A-Za-z0-9_:]+)\s*=\s*(.*?)\s*,?\s*$')


def strip_comments(text):
    text = re.sub(r'/\*.*?\*/', '', text, flags=re.S)
    out = []
    for line in text.splitlines():
        if '//' in line:
            line = line.split('//')[0]
        out.append(line)
    return out


def parse_blocks(path):
    """Yield (kind, module, name, props, body_lines) for item/recipe/vehicle/fluid blocks."""
    with open(path, encoding='utf-8', errors='replace') as f:
        lines = strip_comments(f.read())
    module = None
    i, n = 0, len(lines)
    while i < n:
        m = _HEAD.match(lines[i])
        if not m:
            i += 1
            continue
        if m.group(4):
            kind, name, brace = m.group(4), m.group(5), m.group(6)
        else:
            kind, name, brace = m.group(1), m.group(2), m.group(3)
        if kind == 'module':
            module = name
            i += 1
            continue
        j = i if brace else i + 1
        while j < n and '{' not in lines[j]:
            j += 1
        if j >= n:
            break
        # body: lines after the opening brace up to its matching close
        depth = lines[j].count('{') - lines[j].count('}')
        body = []
        k = j + 1
        while k < n and depth > 0:
            line = lines[k]
            delta = line.count('{') - line.count('}')
            if depth + delta <= 0 and line.strip().startswith('}'):
                break
            body.append(line)
            depth += delta
            k += 1
        yield kind, module, name, top_props(body), body
        i = k + 1


def top_props(body):
    props = {}
    depth = 0
    for line in body:
        if depth == 0:
            pm = _PROP.match(line)
            if pm:
                props[pm.group(1)] = pm.group(2).rstrip(',').strip()
        depth += line.count('{') - line.count('}')
    return props


def walk(root, exts=('.txt',)):
    for dirpath, dirs, files in os.walk(root):
        dirs.sort()
        for fn in sorted(files):
            if fn.endswith(exts):
                yield os.path.join(dirpath, fn)
