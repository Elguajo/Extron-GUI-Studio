"""Extract only type signatures, never record IDs, resource blobs or project values."""
import json
import sys
from gdl import Reader, payload


def schema(g):
    names = set("""PBProject PBResourceSet PBPalette PBObjectReference PBTLP1025MPlatform
    PBFont PBFontStyle PBResourceReferenceFont PBResourceReferenceBorder PBResourceReferenceImage
    PBPage PBControl PBShape PBLabel PBButton PBSlider PBState PBStates PBColor PBKeyColor
    Resolution Size Color PBBorderResource PBBorderInfo""".split())
    types = {}
    for r in g.objects.values():
        if r.tag not in (4,5):
            continue
        name,fields,lib,_ = r.meta
        key = name.split('.')[-1]
        if name.startswith('System.Collections.Generic.List'):
            key = 'List:'+name.split('[[')[1].split(',')[0].split('.')[-1]
        elif key not in names and list(fields)!=['value__']:
            continue
        types[key] = [name,lib,fields]
    return dict(libraries=g.libs, types=types)


if __name__=='__main__':
    print(json.dumps(schema(Reader(payload(sys.argv[1]))),indent=1))

