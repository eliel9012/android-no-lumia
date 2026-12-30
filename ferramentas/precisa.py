#!/usr/bin/env python3
"""What an APK asks of Android, by level, and how much of it Droid knows.
usage: ferramentas/precisa.py app.apk [more.apk]   (reads only; "knows" means the class and the method name appear in droid/src/Droid)"""
import collections, glob, os, re, struct, sys, zipfile
import xml.etree.ElementTree as ET

def refs(dex):
    u = lambda o: struct.unpack_from('<I', dex, o)[0]
    def text(i):
        o = u(u(0x3c) + 4 * i)
        while dex[o] & 0x80: o += 1
        o += 1
        return dex[o:dex.index(0, o)].decode('utf-8', 'replace')
    types = [text(u(u(0x44) + 4 * i)) for i in range(u(0x40))]
    own = {types[u(u(0x64) + 32 * i)] for i in range(u(0x60))}
    for i in range(u(0x58)):
        c, _, n = struct.unpack_from('<HHI', dex, u(0x5c) + 8 * i)
        yield types[c], text(n), own

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sdk = sorted(glob.glob(os.path.expanduser('~/Library/Android/sdk/platforms/*/data/api-versions.xml')))[-1]
since = {}
for c in ET.parse(sdk).getroot().iter('class'):
    base = int(float(c.get('since', '1')))
    since[c.get('name')] = (base, {m.get('name').split('(')[0]: int(float(m.get('since', base))) for m in c.iter('method')}, [e.get('name') for e in c.iter('extends')])
code = '\n'.join(open(f, encoding='utf-8-sig').read() for f in glob.glob(root + '/droid/src/Droid/*.cs'))
words = set(re.findall(r'"([^"\n]{1,120})"', code))
classes = set(re.findall(r'[a-z]+(?:/[A-Za-z0-9_$]+)+', code))

def level(c, m):
    seen = 0
    while c in since and seen < 20:
        b, ms, up = since[c]
        if m in ms: return max(b, ms[m]), c
        c = up[0] if up else None; seen += 1
    return None

for path in sys.argv[1:]:
    z = zipfile.ZipFile(path); need = {}; own = set(); versions = set(); calls = []
    for n in z.namelist():
        if re.fullmatch(r'classes\d*\.dex', n):
            d = z.read(n); versions.add(d[4:7].decode())
            for c, m, o in refs(d): own |= o; calls.append((c, m))
    for c, m in calls:
        if c in own or not c.startswith('L'): continue
        found = level(c[1:-1], m)
        if found: need[(found[1], m)] = found[0]
    known = {k for k in need if (k[1] in words or k[1] == '<init>') and (k[0] in classes or k[0] in words)}
    print(f'{os.path.basename(path)}: dex {",".join(sorted(versions))}, {len(need)} chamadas diferentes, {100 * len(known) // max(1, len(need))}% conhecidas')
    libs = collections.defaultdict(list)
    for n in z.namelist():
        if n.startswith('lib/'): libs[n.split('/')[1]].append(os.path.basename(n))
    for abi, l in sorted(libs.items()): print(f'  nativo {abi}: {len(l)} ({", ".join(l[:6])})')
    by = collections.defaultdict(lambda: [0, 0])
    for k, v in need.items():
        s = 19 if v <= 19 else v; by[s][0] += 1; by[s][1] += k in known
    print('  por nível: ' + ', '.join(f'{k}: {b}/{a}' for k, (a, b) in sorted(by.items())))
    miss = collections.Counter(k[0] for k in need if k not in known)
    print('  mais faltam: ' + ', '.join(f'{c} {n}' for c, n in miss.most_common(12)))
