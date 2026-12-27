"""06-009: popup windows, their references and groups in GDL projects and GUI Designer templates. Reads only.

usage: python popups.py <file.gdl | file.glt | folder>    one file: every window and reference; a folder: totals
"""
import sys
from collections import Counter, defaultdict
from multiprocessing import Pool
from pathlib import Path

import gdl

OFFLINE = 65535
NO_POPUP = 2**64-1  # instead of a popup's ID: a reference to a group, or one not yet set, which has no group name either


def allow(ok, message, strict=gdl.require):
    """A template has another root and may be older than 1.28; popups are kept the same way in all of them."""
    if message != 'unknown project':
        strict(ok, message)


gdl.require, gdl.LIMIT = allow, 400 << 20


def read(path):
    g = gdl.Reader(gdl.payload(path))

    def kind(o):
        return o.meta[0].split('.')[-1] if o.tag in (1, 4, 5) else ''

    def get(o, key):
        n = o.value.get(key)
        if not hasattr(n, 'tag'):
            return n
        n = g.resolve(n)
        return None if n.tag == 10 else n.value if n.tag in (6, 8) else n

    def rect(o):
        return tuple(get(o, k) for k in ('leftField', 'topField', 'widthField', 'heightField'))

    def controls(o):
        held = get(o, 'PBPage+controlsField' if kind(o) == 'PBPopupPage' else 'controlsField')
        if held is None:
            return []
        items = [g.resolve(x) for x in g.resolve(held.value['_items']).value if x.tag not in (10, 13, 14)]
        return items[:held.value['_size']]

    pages, popups, refs = [], [], []
    for o in list(g.objects.values()):
        if kind(o) not in ('PBPage', 'PBPopupPage'):
            continue
        name, oid = get(o, 'PBControlBase+nameField'), get(o, 'PBControlBase+idField')
        if kind(o) == 'PBPage':
            pages.append((name, rect(o)))
        else:
            popups.append(dict(name=name, id=oid, rect=rect(o), modal=get(o, 'modalField'), timeout=get(o, 'timeoutField'),
                               group=get(o, 'groupNameField'), gid=get(o, 'groupIDField'), locked=get(o, 'PBControl+isSizeLockedField'),
                               transparency=get(o, 'PBControl+transparencyField')))
        for c in controls(o):
            if kind(c) == 'PBPopupPageReference':
                to = get(c, 'popupPageIDField')
                refs.append(dict(on=name, name=get(c, 'PBControlBase+nameField'), rect=rect(c), modal=get(c, 'modalField'),
                                 to=to and {k: get(to, k + 'Field') for k in ('popupID', 'groupID', 'popupName', 'groupName')}))
    return dict(file=Path(path).name, pages=pages, popups=popups, refs=refs)


def totals(files):
    t = Counter()
    for f in files:
        size = max((r[2:] for _, r in f['pages']), key=lambda s: s[0]*s[1])
        by_id = {p['id']: p for p in f['popups']}
        groups, places = defaultdict(set), defaultdict(list)
        for p in f['popups']:
            t['timeout set'] += bool(p['timeout'])
            if p['id'] == OFFLINE:
                t['Offline Page'] += 1
                continue
            k = 'modal' if p['modal'] else 'plain'
            t[k] += 1
            t[k + ' as large as the panel, at 0, 0'] += p['rect'] == (0, 0, *size)
            t[k + ' in a group'] += bool(p['group'])
            t[k + ' with its size locked'] += bool(p['locked'])
            if p['group']:
                groups[p['group']].add(p['rect'][2:])
        for r in f['refs']:
            t['references'] += 1
            t['references marked modal'] += bool(r['modal'])
            if not r['to'] or r['to']['popupID'] == NO_POPUP and not r['to']['groupName']:
                t['references to nothing'] += 1
                continue
            group = r['to']['popupID'] == NO_POPUP
            to = None if group else by_id.get(r['to']['popupID'])
            t['references to a group'] += group
            t['references to a modal popup'] += bool(to and to['modal'])
            sizes = groups[r['to']['groupName']] if group else {to['rect'][2:]} if to else set()
            t['references of another size than their popup'] += sizes != {r['rect'][2:]}
            places[group, r['to']['groupName'] if group else r['to']['popupID']].append(r['rect'])
        t['groups'] += len(groups)
        t['groups with popups of different sizes'] += sum(len(s) > 1 for s in groups.values())
        t['popups and groups that are referenced'] += len(places)
        t['... on several pages'] += sum(len(p) > 1 for p in places.values())
        t['... at different places or sizes'] += sum(len(set(p)) > 1 for p in places.values())
    return t


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    at = Path(sys.argv[1])
    if at.is_file():
        f = read(at)
        for part in ('pages', 'popups', 'refs'):
            print(part)
            for one in f[part]:
                print('  ', one)
    else:
        paths = sorted(p for p in at.rglob('*') if p.suffix.lower() in ('.gdl', '.glt'))
        with Pool(6) as pool:
            files = pool.map(read, paths, chunksize=2)
        print(len(files), 'files')
        for name, n in totals(files).items():
            print(f'{n:5}  {name}')
