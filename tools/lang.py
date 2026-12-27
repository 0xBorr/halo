#!/usr/bin/env python3
"""Which texts of Halo have no translation yet?  python3 tools/lang.py nl [> todo.txt]
Collects the English texts of the program (not of tests), compares them with src/Lang<Xx>.cs and prints what is missing, one per line as 'English = '."""
import re, sys, glob, os
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src'); tag = (sys.argv[1] if len(sys.argv) > 1 else 'nl').capitalize()
have = set()
for l in open(f'{root}/Lang{tag}.cs', encoding='utf-8-sig').read().split('\n'):
    if ' = ' in l and not l.strip().startswith(('static', '//')): have.add(l.split(' = ')[0].strip().replace('""', '"'))
lit = re.compile(r'(?<![@\w])"((?:[^"\\]|\\.)*)"'); seen = {}
for f in sorted(glob.glob(f'{root}/*.cs')):
    n = os.path.basename(f)
    if re.search(r'Test\d*\.cs$|Preview\.cs$|^Lang|Shader|AppLogos|EmojiList', n): continue
    t = open(f, encoding='utf-8-sig').read()
    t = re.sub(r'(?m)(?<!:)//(?![^"\n]*"[^"\n]*(?:$|;)).*$', '', t)
    for m in lit.finditer(t):
        before = t[max(0, m.start() - 40):m.start()]
        if re.search(r'(Log\.Write|DllImport|Fault|Exception|GetProperty|OpenSubKey|new SetFind)\s*\([^)]*$', before): continue
        try: s = m.group(1).encode('latin-1', 'backslashreplace').decode('unicode_escape')
        except Exception: continue
        s = s.strip()
        if len(s) < 2 or not re.match(r'^[A-Z][a-z\u2019\']*\b|^about |^# ', s) or re.search(r'[\\{}<>|=]|https?:|\.(exe|dll|json|txt|cs|png)\b|_', s): continue
        if re.match(r'^[A-Za-z]+$', s) and re.search(r'[a-z][A-Z]', s): continue
        key = re.sub(r'\d+(?:[.,:]\d+)*', '#', s).replace('\n', '\\n')
        if s in have or key in have or s.rstrip('.\u2026:?') in have: continue
        seen.setdefault(key, n)
for k, n in seen.items(): print(f'{k} = ' if '-v' not in sys.argv else f'{n}\t{k}')
print(len(seen), 'without a translation', file=sys.stderr)
