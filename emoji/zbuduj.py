# Składa emoji.bin z folderu assets/72x72 repozytorium jdecked/twemoji: python3 zbuduj.py folder_72x72 emoji.bin
import sys, os, struct
d, out = sys.argv[1:3]; it = []
for f in sorted(os.listdir(d)):
    k = '-'.join(p for p in f[:-4].split('-') if p != 'fe0f'); it.append((k, open(os.path.join(d, f), 'rb').read()))
assert len({k for k, _ in it}) == len(it)
with open(out, 'wb') as o:
    o.write(struct.pack('<i', len(it))); off = 0
    for k, b in it: o.write(bytes([len(k)]) + k.encode() + struct.pack('<ii', off, len(b))); off += len(b)
    for _, b in it: o.write(b)
print(len(it), os.path.getsize(out))
