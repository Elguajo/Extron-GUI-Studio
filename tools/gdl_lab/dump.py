"""01-004: dump a ProjectGCP graph as a normalized tree (no record IDs) for diffing.

usage: python dump.py <gdl> [out.json]
Byte arrays and long strings are summarized by length and SHA-256 so the dump holds no
resource payloads. Objects already printed are shown as {"@see": "<path>"}.
"""
import hashlib
import json
import sys
from pathlib import Path

from gdl import Reader, payload


def tree(g):
    seen = {}

    def conv(n, path):
        n = g.resolve(n)
        if not hasattr(n, 'tag'):
            return n
        if n.tag in (10, 13, 14):
            return None
        if n.tag == 6:
            s = n.value
            return s if len(s) <= 200 else {'@str': len(s), 'sha': hashlib.sha256(s.encode()).hexdigest()[:16]}
        if n.tag == 8:
            return n.value
        if n.id in seen and n.id > 0:
            return {'@see': seen[n.id]}
        if n.id > 0:
            seen[n.id] = path
        if n.tag in (1, 4, 5):
            name = n.meta[0]
            if list(n.meta[1]) == ['value__']:
                return {'@enum': name.split('.')[-1], 'v': n.value['value__']}
            out = {'@type': name.split('.')[-1] if not name.startswith('System.Collections') else name[:60]}
            for k, v in n.value.items():
                out[k] = conv(v, path + '/' + k) if hasattr(v, 'tag') else v
            return out
        if n.tag in (7, 15, 16, 17):
            if isinstance(n.value, (bytes, bytearray)):
                return {'@bytes': len(n.value), 'sha': hashlib.sha256(n.value).hexdigest()[:16],
                        'elem': n.meta[1]}
            items = []
            for i, v in enumerate(n.value):
                if v.tag in (13, 14):
                    items.extend([None] * v.id)
                else:
                    items.append(conv(v, f'{path}[{i}]'))
            return items
        return {'@tag': n.tag}

    return conv(g.objects[1], '')


if __name__ == '__main__':
    t = tree(Reader(payload(sys.argv[1])))
    text = json.dumps(t, indent=1, ensure_ascii=False, default=str)
    if len(sys.argv) > 2:
        Path(sys.argv[2]).write_text(text, encoding='utf8')
    else:
        print(text)
