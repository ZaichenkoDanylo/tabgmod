"""Reads a converted test map without the mod's code and checks its textures: python3 check_map.py <map.hgmap> <picture.png>"""
import struct, sys, zlib
import numpy as np
b = zlib.decompress(open(sys.argv[1], 'rb').read(), -15); at = 0
def take(f):
    global at
    v = struct.unpack_from('<' + f, b, at); at += struct.calcsize('<' + f); return v if len(v) > 1 else v[0]
assert b[:4] == b'HGM4'; at = 5; steps = take('B')
for _ in range(2):
    n = take('B'); at += n
at += 12; n = take('H'); at += n * 12; n = take('H'); at += n * 13
looks = [take('4BH') for _ in range(take('H'))]; pictures = []
for _ in range(take('H')):
    w, h, holes, n = take('HHBi'); pictures.append((w, h, holes, b[at:at + n])); at += n
    assert min(w, h) >= 4, 'smaller than a block'
    want, a, c = 0, w, h
    while True:
        want += ((a + 3) // 4) * ((c + 3) // 4) * (16 if holes else 8)
        if a == c == 1: break
        a, c = max(1, a // 2), max(1, c // 2)
    assert n == want, (n, want)

def unpack(w, h, holes, data):
    size = 16 if holes else 8; out = np.zeros((h, w, 4), int); out[..., 3] = 255
    for k in range(w // 4 * (h // 4)):
        raw = data[k * size:k * size + size]; y, x = k // (w // 4) * 4, k % (w // 4) * 4
        p, q, bits = struct.unpack('<HHI', raw[-8:]); ends = [np.array([(v >> 11) * 255 // 31, (v >> 5 & 63) * 255 // 63, (v & 31) * 255 // 31]) for v in (p, q)]
        table = [*ends, (2 * ends[0] + ends[1]) // 3, (ends[0] + 2 * ends[1]) // 3]
        if holes: hi, lo = raw[0], raw[1]; ab = int.from_bytes(raw[2:8], 'little'); alphas = [hi, lo] + [((7 - i) * hi + i * lo) // 7 for i in range(1, 7)]
        for i in range(16):
            out[y + i // 4, x + i % 4, :3] = table[bits >> 2 * i & 3]
            if holes: out[y + i // 4, x + i % 4, 3] = alphas[ab >> 3 * i & 7]
    return out

checked = {}
for _ in range(take('H')):
    key, far, n = take('HBi'); p = np.frombuffer(b, '<i2', n * 12, at).reshape(3, n, 4) / steps; at += n * 24
    step = take('f'); uv = np.frombuffer(b, '<i2', n * 8, at).reshape(2, n, 4) * step; at += n * 16
    pic = looks[key][4]
    if not pic or pictures[pic - 1][0] < 256: continue
    w, h, holes, data = pictures[pic - 1]; px = checked.setdefault(pic, dict(px=unpack(w, h, holes, data), quads=0, sides=set(), uv=[]))
    for q in range(n):
        px['quads'] += 1; e = np.cross(p[:, q, 1] - p[:, q, 0], p[:, q, 2] - p[:, q, 0]); px['sides'].add(int(np.sign(e[2])))
        px['uv'].append((p[:, q], uv[:, q], holes))
centre = None
for pic, c in checked.items():
    holes = pictures[pic - 1][2]; scale, off = (1, 0) if holes else (2, .25)
    # Only differences count: the map was moved to its centre.
    for p, uv, _ in c['uv']:
        want = np.stack([(p[0] - p[0, 0]) / 8 * scale, -(p[1] - p[1, 0]) / 8 * scale]); assert abs(uv - uv[:, :1] - want).max() < .005, (uv, want)
        # The level's floor, 0.1 m under the middle spawn, is at v = 0 modulo 1, and v falls upwards.
        assert (abs((uv[1] + (p[1] + .1) / 8 * scale + .5) % 1 - .5) < .02).all()
    print('picture', pic, pictures[pic - 1][:3], c['quads'], 'quads, sides', c['sides'])
    if holes: assert c['sides'] == {-1, 1}; a = c['px'][..., 3]; assert a[:16].min() == 255 and a[16:32].max() == 0
    else:
        x = c['px']; q = len(x) // 4; got = [x[i, j, :3].tolist() for i, j in ((q, q), (q, 3 * q), (3 * q, q), (3 * q, 3 * q))]
        assert np.abs(np.array(got) - [[200, 0, 0], [0, 200, 0], [0, 0, 200], [200, 200, 0]]).max() < 9, got
assert len(checked) == 2
small = [unpack(*p)[..., :3] for p in pictures if min(p[:2]) == 4]
assert len(small) >= 3 and all(np.abs(s - [120, 0, 40]).max() < 9 for s in small), [s.shape for s in small]
print('TEXTURES OK')
