"""Lab only. KP/ProjectGCP and the NRBF subset observed in GDL 1.28.0.7.
No class resolution or deserialization into application objects.
"""
from collections import Counter
from dataclasses import dataclass
from io import BytesIO
from pathlib import Path
from struct import pack, unpack, calcsize
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
import zlib

LIMIT = 32 << 20
NAME = 'ProjectGCP'
HEADER = pack('<Biiii', 0, 1, -1, 1, 0)
FMT = {1:'?', 2:'B', 6:'d', 7:'h', 8:'i', 9:'q', 10:'b', 11:'f',
       12:'q', 13:'Q', 14:'H', 15:'I', 16:'Q'}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def payload(path):
    with Path(path).open('rb') as f:
        b = bytearray(f.read(LIMIT+1))
    require(110 < len(b) <= LIMIT and b[-22:-10] == b'KP\x05\x06'+pack('<4H',0,0,1,1),
            'need one unbuilt KP entry without comment')
    offset = int.from_bytes(b[-6:-2], 'little')
    for i, tag in [(0, b'\x03\x04'), (offset, b'\x01\x02'), (len(b)-22, b'\x05\x06')]:
        require(b[i:i+4] == b'KP'+tag, 'KP directory')
        b[i:i+2] = b'PK'
    with ZipFile(BytesIO(b)) as z:
        entry, = z.infolist()
        require(entry.filename == NAME and entry.compress_type == 8 and
                entry.header_offset == 0 and entry.file_size <= LIMIT, 'unsupported entry')
        crc, n, size, fn, ex = unpack('<IIIHH', b[14:30])
        start = 30+fn+ex
        require(b[30:30+fn] == NAME.encode() and start+n == offset and
                (crc,n,size) == (entry.CRC,entry.compress_size,entry.file_size), 'entry mismatch')
        dec = zlib.decompressobj(-15)
        raw = dec.decompress(b[start:offset], size+1)
        require(dec.eof and not dec.unused_data and len(raw)==size and
                zlib.crc32(raw)==crc, 'invalid DEFLATE or CRC')
        return raw


def container(raw):
    stream = BytesIO()
    info = ZipInfo(NAME, (2000,1,1,0,0,0))
    info.compress_type = ZIP_DEFLATED
    info.create_system = 0
    info.extra = b'NU\x1c\0NUCX'+pack('<I',len(NAME))+NAME.encode('utf-16le')
    with ZipFile(stream,'w') as z:
        z.writestr(info,raw)
    b = bytearray(stream.getvalue())
    for i in (0, int.from_bytes(b[-6:-2],'little'),len(b)-22):
        b[i:i+2] = b'KP'
    return b


@dataclass
class Node:
    tag: int
    id: int
    value: object = None
    meta: object = None


def string(s):
    b = s.encode()
    n = len(b)
    prefix = bytearray()
    while n >= 128:
        prefix.append(128 | (n & 127))
        n >>= 7
    return prefix+bytes([n])+b


class Reader:
    def __init__(self, raw):
        self.f = BytesIO(raw)
        self.objects = {}
        self.refs = set()
        self.libs = {}
        self.count = 0
        self.records = []
        require(self.take(17)==HEADER, 'NRBF header')
        while True:
            r = self.record(0)
            if r.tag == 11:
                break
            self.records.append(r)
        require(not self.f.read(1) and self.refs <= self.objects.keys(), 'tail or missing reference')
        root = self.objects[1]
        require(root.meta[0]=='Extron.GUICPro.PBProject' and
                self.libs[root.meta[2]].startswith('GUI Designer, Version=1.28.0.7,'), 'unknown project')

    def take(self,n):
        require(0 <= n <= LIMIT, 'length')
        data = self.f.read(n)
        require(len(data)==n, 'truncated')
        return data

    def num(self,fmt='i'):
        return unpack('<'+fmt,self.take(calcsize('<'+fmt)))[0]

    def text(self):
        size = 0
        for shift in range(0,35,7):
            n = self.num('B')
            size |= (n & 127)<<shift
            if n<128:
                return self.take(size).decode()
        raise ValueError('string length')

    def spec(self,t):
        require(0<=t<=7, 'binary type')
        return (t, self.num('B') if t in (0,7) else self.text() if t==3 else
                (self.text(),self.num()) if t==4 else None)

    def record(self,depth):
        self.count += 1
        require(depth<80 and self.count<=200000, 'graph limit')
        t = self.num('B')
        if t in (10,11):
            return Node(t,0)
        if t in (13,14):
            return Node(t,self.num('B' if t==13 else 'i'))
        if t==8:
            k = self.num('B')
            return Node(t,k,self.num(FMT[k]))
        oid = self.num()
        if t==9:
            self.refs.add(oid)
            return Node(t,oid)
        if t==12:
            self.libs[oid]=self.text()
            return Node(t,oid,self.libs[oid])
        require(oid not in self.objects, 'duplicate id')
        r = self.objects[oid] = Node(t,oid)
        if t==6:
            r.value = self.text()
        elif t in (1,4,5):
            if t==1:
                mid = self.num()
                r.meta = (*self.objects[mid].meta[:3],mid)
            else:
                name,n = self.text(),self.num()
                require(0<=n<=512, 'fields')
                keys = [self.text() for _ in range(n)]
                specs = [self.spec(x) for x in self.take(n)]
                r.meta = (name,dict(zip(keys,specs)),self.num() if t==5 else None,None)
                require(len(r.meta[1])==n,'duplicate field')
            r.value = {key:self.num(FMT[k]) if typ==0 else self.record(depth+1)
                       for key,(typ,k) in r.meta[1].items()}
        elif t in (7,15,16,17):
            if t==7:
                require((self.num('B'),self.num())==(0,1),'array rank')
            n = self.num()
            spec = self.spec(self.num('B') if t==7 else {15:0,16:2,17:1}[t])
            r.meta = (n,spec)
            if spec[0]==0:
                r.value = self.take(n*calcsize('<'+FMT[spec[1]]))
            else:
                require(0<=n<=200000,'array length')
                r.value = []
                while n>0:
                    item = self.record(depth+1)
                    r.value.append(item)
                    step = item.id if item.tag in (13,14) else 1
                    require(0<step<=n,'null count')
                    n -= step
        else:
            raise ValueError((t,oid,self.f.tell()))
        return r

    def classes(self,name):
        return [r for r in self.objects.values() if r.tag in (1,4,5)
                and r.meta[0].split('.')[-1]==name]

    def resolve(self,r):
        return self.objects[r.id] if isinstance(r,Node) and r.tag==9 else r


def extra(spec):
    t,k = spec
    if t in (0,7):
        return bytes([k])
    if t==3:
        return string(k)
    if t==4:
        return string(k[0])+pack('<i',k[1])
    return b''


def encode(records):
    out = BytesIO()
    write = out.write

    def emit(r):
        t = r.tag
        write(bytes([t]))
        if t==10:
            return
        write(pack('<B' if t in (8,13) else '<i',r.id))
        if t in (6,12):
            write(string(r.value))
        elif t==8:
            write(pack('<'+FMT[r.id],r.value))
        elif t in (1,4,5):
            name,fields,lib,mid = r.meta
            if t==1:
                write(pack('<i',mid))
            else:
                write(string(name))
                write(pack('<i',len(fields)))
                for key in fields:
                    write(string(key))
                write(bytes(x[0] for x in fields.values()))
                for x in fields.values():
                    write(extra(x))
                if t==5:
                    write(pack('<i',lib))
            for key,(kind,k) in fields.items():
                if kind==0:
                    write(pack('<'+FMT[k],r.value[key]))
                else:
                    emit(r.value[key])
        elif t in (7,15,16,17):
            n,spec = r.meta
            if t==7:
                write(pack('<Bi',0,1))
            write(pack('<i',n))
            if t==7:
                write(bytes([spec[0]]))
            write(extra(spec))
            if spec[0]==0:
                write(r.value)
            else:
                for item in r.value:
                    emit(item)
        else:
            require(t in (9,13,14),'unsupported tag')

    write(HEADER)
    for record in records:
        emit(record)
    write(b'\x0b')
    return out.getvalue()

