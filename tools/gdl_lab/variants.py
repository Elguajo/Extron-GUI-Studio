"""01-004: make one-parameter variants of an unbuilt GDL for controlled experiments.

usage: python variants.py <in.gdl> <out.gdl> <patch>[,<patch>...]
patches:
  zorder    PBControl+zOrderField = index of the control in its page list
  fontrefs  every PBResourceReferenceFont named "<family> Regular Bold Italic"
The output file must not exist. Lab use only: works on the record graph of gdl.Reader.
"""
import sys
from pathlib import Path

from gdl import Reader, container, encode, payload, require


def pages(g):
    root = g.objects[1]
    for field in ('pagesField', 'popupPagesField'):
        lst = g.resolve(root.value[field])
        arr = g.resolve(lst.value['_items'])
        for item in arr.value:
            if item.tag in (9, 1, 4, 5):
                yield g.resolve(item)


def zorder(g):
    for page in pages(g):
        lst = g.resolve(page.value['controlsField'])
        if lst is None or lst.tag == 10:
            continue
        arr = g.resolve(lst.value['_items'])
        controls = [g.resolve(c) for c in arr.value if c.tag in (9, 1, 4, 5)]
        for i, c in enumerate(controls[:lst.value['_size']]):
            c.value['PBControl+zOrderField'] = i


def fontrefs(g):
    fonts = [o for o in g.objects.values() if o.tag in (1, 4, 5) and o.meta[0].endswith('.PBFont')]
    for f in fonts:
        family = g.resolve(f.value['nameField']).value
        ref = g.resolve(f.value['fontResourceReferenceField'])
        name = g.resolve(ref.value['PBResourceReference+resourceNameField'])
        require(name.tag == 6, 'font reference name')
        name.value = f'{family} Regular Bold Italic'


PATCHES = dict(zorder=zorder, fontrefs=fontrefs)

if __name__ == '__main__':
    src, dst, names = sys.argv[1:]
    g = Reader(payload(src))
    for n in names.split(','):
        PATCHES[n](g)
    raw = encode(g.records)
    Reader(raw)
    with Path(dst).open('xb') as f:
        f.write(container(raw))
