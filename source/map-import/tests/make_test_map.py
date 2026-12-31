"""An invented two-storey test level in the shape that Source 2 Viewer exports maps: <out>/map/maps/testmap.glb with a
texture, .../testmap/world_physics.glb and entities. Nothing in it comes from a game.

    python3 make_test_map.py <out folder> [triangles in detailed props]
"""
import json, os, struct, sys, zlib
import numpy as np

out, detail = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 200000


class Glb:
    def __init__(self): self.bin = bytearray(); self.j = dict(asset=dict(version='2.0'), bufferViews=[], accessors=[], meshes=[], nodes=[], materials=[], images=[], textures=[])
    def accessor(self, a, kind, comp):
        self.j['bufferViews'].append(dict(buffer=0, byteOffset=len(self.bin), byteLength=a.nbytes)); self.bin += a.tobytes() + bytes(-a.nbytes % 4)
        self.j['accessors'].append(dict(bufferView=len(self.j['bufferViews']) - 1, componentType=comp, count=len(a), type=kind)); return len(self.j['accessors']) - 1
    def mesh(self, name, points, faces, material=None, extras=None, uv=None, **where):
        at = dict(POSITION=self.accessor(np.asarray(points, '<f4'), 'VEC3', 5126))
        if uv is not None: at['TEXCOORD_0'] = self.accessor(np.asarray(uv, '<f4'), 'VEC2', 5126)
        p = dict(attributes=at, indices=self.accessor(np.asarray(faces, '<u4').ravel(), 'SCALAR', 5125))
        if material is not None: p['material'] = material
        self.j['meshes'].append(dict(name=name, primitives=[p])); n = dict(name=name, mesh=len(self.j['meshes']) - 1, **where)
        if extras: n['extras'] = extras
        self.j['nodes'].append(n)
    def save(self, path):
        self.j['scenes'] = [dict(nodes=list(range(len(self.j['nodes']))))]; self.j['buffers'] = [dict(byteLength=len(self.bin))]
        t = json.dumps(self.j).encode(); t += b' ' * (-len(t) % 4); os.makedirs(os.path.dirname(path), exist_ok=True)
        open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(t) + len(self.bin)) + struct.pack('<II', len(t), 0x4E4F534A) + t + struct.pack('<II', len(self.bin), 0x4E4942) + self.bin)


def png(path, colour, alpha=255, size=64, picture=None):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if picture is None: picture = np.tile(np.array([*colour, alpha], np.uint8), (size, size)).reshape(size, size, 4)
    height, width = picture.shape[:2]
    rows = np.zeros((height, 1 + width * 4), np.uint8); px = picture.reshape(height, -1)
    rows[:, 0] = np.arange(height) % 5                       # every filter once in a while
    prev = np.zeros(width * 4, int)
    for y in range(height):
        cur = px[y].astype(int); left = np.r_[np.zeros(4, int), cur[:-4]]; ul = np.r_[np.zeros(4, int), prev[:-4]]; f = y % 5
        pa, pb, pc = abs(prev - ul), abs(left - ul), abs(left + prev - 2 * ul)
        guess = [0 * cur, left, prev, (left + prev) // 2, np.where((pa <= pb) & (pa <= pc), left, np.where(pb <= pc, prev, ul))][f]
        rows[y, 1:] = (cur - guess) & 255; prev = cur
    def chunk(k, d): return struct.pack('>I', len(d)) + k + d + struct.pack('>I', zlib.crc32(k + d))
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(rows.tobytes())) + chunk(b'IEND', b''))


def box(a, b):
    """glTF axes: y up, right-handed; faces counter-clockwise from outside."""
    (x0, y0, z0), (x1, y1, z1) = a, b
    p = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    f = [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 4), (3, 7, 6), (3, 6, 2), (0, 4, 7), (0, 7, 3), (1, 2, 6), (1, 6, 5)]
    return p, f


boxes = [((-40, -1, -30), (40, 0, 30)), ((-40, 0, -31), (40, 6, -30)), ((-40, 0, 30), (40, 6, 31)), ((-41, 0, -30), (-40, 6, 30)), ((40, 0, -30), (41, 6, 30)),
         ((-10, 3.7, -30), (40, 4, 0)),                    # an upper floor, reached by steps
         ((5, 0, 5), (12, 1, 9)), ((-25, 0, -10), (-24.9, 4, 20)), ((60, 0, 0), (70, 9, 9)), ((-39, 0, 20), (-37, 3.7, 26))]
boxes += [((-22 + i * .4, 0, -20), (-10, .3 * (i + 1) - .0, -14)) for i in range(12)]
world, physics = Glb(), Glb()
for name, colour, alpha, mode in (('wall_brick', (180, 90, 70), 255, 'OPAQUE'), ('ground_dirt', (150, 130, 90), 255, 'OPAQUE'), ('window_glass', (90, 160, 200), 90, 'BLEND'), ('graffiti', (255, 0, 255), 90, 'BLEND')):
    png(f'{out}/map/maps/{name}.png', colour, alpha)
    world.j['images'].append(dict(uri=name + '.png')); world.j['textures'].append(dict(source=len(world.j['images']) - 1))
    world.j['materials'].append(dict(name=name, alphaMode=mode, pbrMetallicRoughness=dict(baseColorTexture=dict(index=len(world.j['textures']) - 1))))
for i, (a, b) in enumerate(boxes):
    world.mesh(f'box{i}', *box(a, b), material=1 if i == 0 else 0)
    physics.mesh(f'solid{i}', *box(a, b), extras=dict(InteractAs=['solid'], CollisionGroup='default'))
# Four colours, so that a turned or mirrored picture shows: red, green / blue, yellow from the top left.
four = np.zeros((1024, 1024, 4), np.uint8); four[..., 3] = 255
four[:512, :512, 0] = 200; four[:512, 512:, 1] = 200; four[512:, :512, 2] = 200; four[512:, 512:, :2] = 200
fence = np.zeros((256, 256, 4), np.uint8); fence[..., 1] = 180; fence[(np.arange(256) % 32 < 16), :, 3] = 255
for name, picture, more in (('four', four, dict(extras=dict(vmat=dict(Name='four', TextureParams=dict(g_tColor1='x.vtex'), IntParams=dict(g_nUVSet1=1), FloatParams=dict(g_flTexCoordRotation1=0), VectorParams=dict(g_vTexCoordScale1=[2, 2, 0, 0], g_vTexCoordOffset1=[.25, 0, 0, 0], g_vTexCoordCenter1=[0, 0, 0, 0]))))), ('fence', fence, dict(alphaMode='MASK', doubleSided=True))):
    png(f'{out}/map/maps/{name}.png', (0, 0, 0), size=len(picture), picture=picture)
    world.j['images'].append(dict(uri=name + '.png')); world.j['textures'].append(dict(source=len(world.j['images']) - 1))
    world.j['materials'].append(dict(dict(name=name, alphaMode='OPAQUE', pbrMetallicRoughness=dict(baseColorTexture=dict(index=len(world.j['textures']) - 1))), **more))
# Pictures smaller than a packed block, which the game's flat materials use.
for i, (w, h) in enumerate(((1, 1), (2, 2), (3, 64), (64, 1))):
    small = np.zeros((h, w, 4), np.uint8); small[..., 0] = 120; small[..., 2] = 40; small[..., 3] = 255
    png(f'{out}/map/maps/small{i}.png', None, picture=small)
    world.j['images'].append(dict(uri=f'small{i}.png')); world.j['textures'].append(dict(source=len(world.j['images']) - 1))
    world.j['materials'].append(dict(name=f'small{i}', pbrMetallicRoughness=dict(baseColorTexture=dict(index=len(world.j['textures']) - 1))))
    world.mesh(f'small{i}', *box((-5 + i * 2, 0, 15), (-4 + i * 2, 1, 16)), material=len(world.j['materials']) - 1)
# Texture coordinates that follow from the place, for check_map.py: u = x / 8, v = -y / 8.
for name, m, z in (('poster', 'four', 25), ('fence', 'fence', 27)):
    w = np.array([(x, y, z) for x in (-8, -4, 0, 4, 8) for y in (0, 2, 4)], float)
    f = [t for i in range(4) for j in range(2) for k in [i * 3 + j] for t in ((k, k + 3, k + 4), (k, k + 4, k + 1))]
    world.mesh(name, w, f, material=[x['name'] for x in world.j['materials']].index(m), uv=np.stack([w[:, 0] / 8, -w[:, 1] / 8], 1))
world.mesh('pane', *box((14, 0, 10), (18, 3, 10.1)), material=2); world.mesh('decal', *box((14, 0, 12), (18, 3, 12.1)), material=3)
world.mesh('shut', *box((0, 0, 12), (1, 3, 12.1)), material=0, extras=dict(classname='prop_door_rotating'))
# The same box, turned a quarter and mirrored by its node: it must still face outwards.
world.mesh('mirrored', *box((0, 0, 0), (2, 2, 1)), material=0, translation=[20, 0, 20], rotation=[0, 2 ** -.5, 0, 2 ** -.5], scale=[-1, 1, 1])
physics.mesh('trigger', *box((-30, 0, -30), (30, 5, 30)), extras=dict(InteractAs=['trigger'], CollisionGroup='trigger'))
physics.mesh('clip', *box((-36, 0, -30), (-35.5, 6, 0)), extras=dict(InteractAs=['playerclip'], CollisionGroup='default'))
physics.mesh('ladder', *box((-36.99, 0, 22), (-36.8, 3.7, 23)), extras=dict(InteractAs=['csgo_ladder'], CollisionGroup='default'))
n = int((detail / 2 / 40) ** .5); u, v = np.meshgrid(np.linspace(0, 2 * np.pi, n + 1), np.linspace(0, np.pi, n + 1), indexing='ij')
ball = np.stack([np.sin(v) * np.cos(u), np.cos(v), np.sin(v) * np.sin(u)], -1).reshape(-1, 3) * .7
k = (np.arange(n)[:, None] * (n + 1) + np.arange(n)).ravel(); faces = np.concatenate([np.stack([k, k + 1, k + n + 1], 1), np.stack([k + 1, k + n + 2, k + n + 1], 1)])
for i in range(40): world.mesh(f'ball{i}', ball, faces, material=0, translation=[-30 + i % 10 * 6, .7, -5 + i // 10 * 6])
world.save(f'{out}/map/maps/testmap.glb'); physics.save(f'{out}/map/maps/testmap/world_physics.glb')
os.makedirs(f'{out}/entities', exist_ok=True)
with open(f'{out}/entities/default_ents.vents', 'w') as f:
    # glTF x, y, z are the game's y, z, x, in inches.
    for i, (x, y, z) in enumerate([(-30, .1, 25), (30, .1, -5), (30, 4.1, -20)]):
        place = f'{z / .0254:.4f} {x / .0254:.4f} {y / .0254:.4f}'
        # Newer maps write lists of numbers, as Dust 2 does.
        f.write(f'===={i}====\nclassname                      "info_player_terrorist"\norigin                         ' + ('[ ' + place.replace(' ', ', ') + ' ]' if i else f'"{place}"') + '\n\n')
