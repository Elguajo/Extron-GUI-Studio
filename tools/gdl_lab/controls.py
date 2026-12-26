"""05-081: what the controls of GUI Designer projects and templates use: shared IDs, button states, repeated controls. Reads only.

usage: python controls.py <folder with .gdl or .glt>
"""
import sys
from collections import Counter, defaultdict
from multiprocessing import Pool
from pathlib import Path

import gdl
import popups  # lets gdl read templates too


def count(path):
    g, t = gdl.Reader(gdl.payload(path)), Counter()

    def kind(o):
        return o.meta[0].split('.')[-1] if o.tag in (1, 4, 5) else ''

    def get(o, key):
        n = o.value.get(key)
        if not hasattr(n, 'tag'):
            return n
        n = g.resolve(n)
        return None if n.tag == 10 else n.value if n.tag in (6, 8) else n

    def items(held):
        if held is not None and 'mItems' in held.value:  # the states of a button
            held = get(held, 'mItems')
        if held is None:
            return []
        return [g.resolve(x) for x in g.resolve(held.value['_items']).value if x.tag not in (10, 13, 14)][:held.value['_size']]

    ids, places = defaultdict(list), defaultdict(set)
    for o in list(g.objects.values()):
        if kind(o) not in ('PBPage', 'PBPopupPage'):
            continue
        for c in items(get(o, 'PBPage+controlsField' if kind(o) == 'PBPopupPage' else 'controlsField')):
            k, control = kind(c), get(c, 'PBControlBase+userIdField')
            states = len(items(get(c, 'PBControlBase+statesField'))) if k == 'PBButton' else 0
            t[k] += 1
            if control:
                t[k + ' with a Control ID'] += 1
                ids[control].append((k, states))
            if k == 'PBButton':
                press = get(c, '<TLPPressFeedbackStateID>k__BackingField')
                t[f'PBButton of {states} states'] += 1
                t['PBButton, a press shows ' + ('no state' if press < 0 else f'state {press}')] += 1
            if kind(o) == 'PBPage':
                rect = tuple(get(c, side) for side in ('leftField', 'topField', 'widthField', 'heightField'))
                places[k, get(c, 'PBControlBase+nameField'), rect].add(id(o))
    shared = [used for used in ids.values() if len(used) > 1]
    t['~ Control IDs'] += len(ids)
    t['~ Control IDs of two or more controls'] += len(shared)
    t['~ ... of different kinds or numbers of states'] += sum(len(set(used)) > 1 for used in shared)
    t['~ files with such IDs'] += bool(shared)
    t['~ controls on pages'] += sum(map(len, places.values()))
    t['~ ... the same kind, name and place on several pages'] += sum(len(on) for on in places.values() if len(on) > 1)
    t['~ ... and without the repeats'] += sum(len(on) > 1 for on in places.values())
    return t


if __name__ == '__main__':
    paths = sorted(p for p in Path(sys.argv[1]).rglob('*') if p.suffix.lower() in ('.gdl', '.glt'))
    with Pool(6) as pool:
        total = sum(pool.map(count, paths, chunksize=2), Counter())
    print(len(paths), 'files')
    for name, n in sorted(total.items()):
        print(f'{n:6}  {name}')
