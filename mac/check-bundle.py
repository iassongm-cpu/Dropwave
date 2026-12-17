"""Static verification of cross-built ZIPs. This does not replace a Mac launch test."""
import hashlib
import plistlib
import posixpath
import stat
import struct
import sys
import zipfile

sha = lambda data: hashlib.sha256(data).digest()


def check_executable(data, arch):
    magic, cpu = struct.unpack_from('<II', data)
    assert magic == 0xfeedfacf and cpu == {'arm64': 0x100000c, 'x64': 0x1000007}[arch]
    pos = 32
    for _ in range(struct.unpack_from('<I',data,16)[0]):
        cmd, size = struct.unpack_from('<II',data,pos)
        if cmd == 0x1d:
            offset, length = struct.unpack_from('<II',data,pos+8)
            break
        pos += size
    else:
        raise ValueError('Missing code signature')
    blob = data[offset:offset+length]
    magic, size, count = struct.unpack_from('>III',blob)
    assert magic == 0xfade0cc0 and size <= length
    slots = {}
    for i in range(count):
        slot, off = struct.unpack_from('>II', blob,12+8*i)
        slots[slot] = blob[off:off+struct.unpack_from('>I',blob,off+4)[0]]
    directory = slots[0]
    magic, _, _, _, hashes, _, special, pages, limit, digest_size, kind, _, shift = struct.unpack_from('>9I4B',directory)
    assert magic == 0xfade0c02 and digest_size == 32 and kind == 2
    page = 1 << shift
    assert limit == offset and pages == (limit+page-1)//page
    for n in range(pages):
        digest = sha(data[n*page:min(limit,(n+1)*page)])
        assert directory[hashes+32*n:hashes+32*(n+1)] == digest
    seals = {n: directory[hashes-n*32:hashes-(n-1)*32] for n in range(1, special+1)}
    if 2 in slots:
        assert seals[2] == sha(slots[2])
    return sha(directory)[:20], seals


def check(file, arch):
    with zipfile.ZipFile(file) as z:
        names = set(z.namelist())
        assert len(names) == len(z.infolist())
        links, signed, roots = {}, {}, {}
        for i in z.infolist():
            name = i.filename
            mode = i.external_attr >> 16
            if stat.S_ISLNK(mode):
                links[name] = posixpath.normpath(posixpath.join(posixpath.dirname(name),z.read(i).decode()))
            elif mode & 0o111:
                signed[name] = check_executable(z.read(i), arch)
        for target in links.values():
            for src, dest in links.items():
                if target.startswith(src+'/'):
                    target = dest+target[len(src):]
            assert target in names or any(n.startswith(target+'/') for n in names), target
        for name in names:
            if not name.endswith('/Info.plist'):
                continue
            framework = name.endswith('/Resources/Info.plist')
            root = posixpath.dirname(name)
            root = posixpath.dirname(root) if framework else root
            info = plistlib.loads(z.read(name))
            binary = root+('/' if framework else '/MacOS/')+info['CFBundleExecutable']
            bundle = root.split('/Versions/')[0] if framework else posixpath.dirname(root)
            roots[bundle] = binary
            seals = signed[binary][1]
            assert seals[1] == sha(z.read(name)), name
            assert seals[3] == sha(z.read(root+'/_CodeSignature/CodeResources')), root
        for name in names:
            if not name.endswith('/_CodeSignature/CodeResources'):
                continue
            prefix = name.split('_CodeSignature/')[0]
            for rel, seal in plistlib.loads(z.read(name))['files2'].items():
                key = prefix+rel
                if 'hash2' in seal:
                    assert sha(z.read(key)) == seal['hash2'], key
                elif 'cdhash' in seal:
                    assert signed[roots.get(key,key)][0] == seal['cdhash'], key
                else:
                    raise ValueError(key)
        assert len(signed) == 14 and len(roots) == 9 and len(links) == 14
        print(arch, 'passed Mach-O architecture, executable pages, bundle seals and framework links')


if __name__ == '__main__':
    check(sys.argv[1],sys.argv[2])
