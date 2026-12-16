"""01-004 audit helper. Reads GDL copies only; writes nothing next to the inputs.

usage: python audit.py manifest <dir> <out.json>    SHA-256 of files and ProjectGCP, entries, root type
       python audit.py roundtrip <gdl>...           read+encode ProjectGCP, compare bytes
       python audit.py stats <gdl>...               record tags, id signs, order of root and libraries
"""
import hashlib
import json
import struct
import sys
import zlib
from collections import Counter
from pathlib import Path

from gdl import Reader, encode, payload, NAME


def sha(b):
    return hashlib.sha256(b).hexdigest().upper()


def entries(b):
    """Structural KP walk independent of gdl.payload: all entries, CRC check."""
    end = b.rfind(b'KP\x05\x06')
    if end < 0:
        raise ValueError('no KP end record')
    count, dirsize, diroff = struct.unpack('<HII', b[end+10:end+20])
    out, p = [], diroff
    for _ in range(count):
        if b[p:p+4] != b'KP\x01\x02':
            raise ValueError('central header')
        made, need, flags, method, mtime, mdate, crc, csize, usize, n, x, c = struct.unpack(
            '<HHHHHHIIIHHH', b[p+4:p+34])
        local = struct.unpack('<I', b[p+42:p+46])[0]
        name = b[p+46:p+46+n].decode('utf-8', 'replace')
        cextra = b[p+46+n:p+46+n+x]
        lflags, lmethod, ltime, ldate, lcrc, lcsize, lusize, ln, lx = struct.unpack(
            '<HHHHIIIHH', b[local+6:local+30])
        lextra = b[local+30+ln:local+30+ln+lx]
        start = local+30+ln+lx
        data = b[start:start+csize]
        raw = zlib.decompress(data, -15) if method == 8 else data
        out.append(dict(name=name, made=made, need=need, flags=flags, method=method,
                        dos=(mdate, mtime), crc_ok=zlib.crc32(raw) == crc, csize=csize, usize=usize,
                        local_extra=lextra.hex(), central_extra=cextra.hex(),
                        local_equals_central=(lflags, lmethod, ltime, ldate, lcrc, lcsize, lusize) ==
                        (flags, method, mtime, mdate, crc, csize, usize),
                        sha256=sha(raw)))
        p += 46+n+x+c
    return out


def manifest(folder, target):
    rows = []
    for f in sorted(Path(folder).rglob('*.gdl')):
        b = f.read_bytes()
        row = dict(file=f.relative_to(folder).as_posix(), bytes=len(b), sha256=sha(b))
        try:
            row['entries'] = entries(b)
        except Exception as e:  # keep going: record the failure
            row['error'] = repr(e)
        rows.append(row)
    Path(target).write_text(json.dumps(rows, indent=1), encoding='utf8')
    for r in rows:
        e = r.get('entries', [])
        print(r['file'], r['bytes'], r['sha256'][:16], [(x['name'], x['usize'], x['crc_ok']) for x in e],
              r.get('error', ''))


def roundtrip(files):
    ok = True
    for f in files:
        try:
            raw = payload(f)
            g = Reader(raw)
            again = encode(g.records)
            same = again == raw
            ok &= same
            first = next((i for i, (a, c) in enumerate(zip(raw, again)) if a != c), None)
            print(f'{Path(f).name}: payload {len(raw)} sha {sha(raw)[:16]} records {len(g.records)} '
                  f'objects {len(g.objects)} identical={same} first_diff={first} len_again={len(again)}')
        except Exception as e:
            ok = False
            print(f'{Path(f).name}: FAIL {e!r}')
    return ok


def stats(files):
    for f in files:
        g = Reader(payload(f))
        tags = Counter(r.tag for r in g.records)
        nested = Counter()

        def walk(n):
            if n.tag in (1, 4, 5):
                for v in n.value.values():
                    if hasattr(v, 'tag'):
                        nested[v.tag] += 1
                        walk(v)
            elif n.tag in (7, 15, 16, 17) and isinstance(n.value, list):
                for v in n.value:
                    nested[v.tag] += 1
                    walk(v)
        for r in g.records:
            walk(r)
        neg = sorted(o.meta[0].split('.')[-1] for o in g.objects.values() if o.id < 0 and o.tag in (1, 4, 5))
        top = [(r.tag, r.id) for r in g.records[:6]]
        root_pos = next(i for i, r in enumerate(g.records) if r.id == 1 and r.tag in (1, 4, 5))
        print(Path(f).name, 'top-level tags', dict(tags), 'nested', dict(nested))
        print('  first records', top, 'root index', root_pos,
              'negative-id types', Counter(neg).most_common(8))


if __name__ == '__main__':
    cmd, *args = sys.argv[1:]
    if cmd == 'manifest':
        manifest(*args)
    elif cmd == 'roundtrip':
        sys.exit(0 if roundtrip(args) else 1)
    elif cmd == 'stats':
        stats(args)
