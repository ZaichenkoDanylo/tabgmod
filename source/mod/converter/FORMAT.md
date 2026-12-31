# .hgmap (magic HGM2 to HGM6)

One file per map, raw deflate (RFC 1951, no zlib header). Little endian. Written at the end of `convert.py`,
read by `Shared/Layout.cs` (first part, all the server needs) and `Shared/MapMesh.cs` (the rest).
The file name without `.hgmap` is the map's id: letters, digits, `-`, `_`.

Axes are Unity's: x east, y up, z north, metres, relative to the map's centre. The mod puts (0, 0, 0) at
world (64, 220, -1600). The zone is centred on x = z = 0.

## First part

- 4 bytes `HGM2`, or `HGM3`, `HGM4`, `HGM5` or `HGM6` and a byte for the style: 0 Hunger Games (what HGM2 is), 1 scattered: random starts and
  loot all over the map, no pedestals, countdown or zone;
  then a byte: how many steps of the int16 coordinates below make a metre (16 in HGM2, and wherever this says 1/16 m)
- title, author: each a length byte (up to 127) and UTF-8
- float radius: the invisible border and the zone's radius at the start. Zone stages are 60, 33.5, 16.8 and 5.6 % of it, at least 7 m
- float low, high: lowest and highest y inside the border
- uint16 n, then n pedestals: 3 floats, where the feet stand. n is also the player limit. Players look at the centre
- uint16 n, then n loot spots: 3 floats and a byte: 0 middle (best; the Hunger Games mode puts nothing there, it has the chests below), 1 chest, 2 ground,
  3 scattered (a match uses 70 % of these). Put them 0.3 m over the floor; a chest's lid is part of the mesh

- HGM6 only: uint16 n, then n chests that players open: 3 floats, the middle of the bottom; a byte: where the front points, 0 east, 1 west, 2 south,
  3 north, plus 4 for a chest of the middle, which holds the best things and fills up again every two minutes; 3 floats, where its things fall out. The game builds them (14/16 m wide, deep and high); only the solid box belongs in the mesh. Such a map
  has no loot spots of kind 1. Kind 4 is loot on the floor of a building

## Second part

- uint16 n, then n looks: r, g, b, pattern. The mod draws the 16 x 16 texture (1 m) from these. Only HGM4 brings pictures (below).
  Patterns: 0 plain, 1 planks, 2 bricks, 3 log, 4 leaf, 5 metal, 6 smooth, 7 roof, 8 cloth, 9 glass (see-through), 10 water (see-through), 11 shelf, 12 hay, 13 cobble
- HGM4 only: each look above is followed by a uint16: its picture, counted from 1, tinted with the colour; 0 for none. Then uint16 n,
  and n pictures: uint16 width, height (powers of two), byte 1 for DXT5 with holes or 0 for DXT1, int32 length, all mip levels, first row first
- HGM5 and HGM6 (no pictures in them; convert.py writes HGM6): each look above is followed by the texture that the client takes from a Minecraft
  resource pack: name, text laid over it (each a length byte and UTF-8), r, g, b, byte colours, byte flags. A name is `stone` or
  `new name|old name`, a file in textures/block or textures/blocks; `chest:front`, `:side`, `:top`, `:bottom` are cut from entity/chest/normal.png;
  empty: draw the pattern, as is done when the pack lacks the texture. r, g, b tint the overlay if there is one, else the texture; colours 1 and 2 take
  the pack's grass and foliage colour instead. Flags: 1 has holes, 2 and 4 quarter turns (0-3), 8 fill the holes (leaves), the upper four bits
  move it up in 1/16 m. The names come from `textures.py`. Packs: `BepInEx/plugins/HungerGames.Textures/*.zip` in the client
- what is seen, then what is solid, each: uint16 n groups; per group
  - uint16 key: seen: index of the look. Solid: 0 ground (layer Terrain), 1 everything built (layer Map)
  - byte far: 1 casts no shadow (scenery)
  - int32 quads
  - int16 x[4 * quads], then all y, then all z, in 1/16 m
  - HGM4, only what is seen: float step, int16 u[4 * quads], then all v, times step; v = 0 is the picture's first row
- uint16 n ladders: int16 x, bottom, z, top (1/16 m), sbyte wallX, wallZ (one is -1 or 1: towards the wall)
- int32 n water columns, 1 x 1 m: int16 x, z (centre), bottom, surface (1/16 m)

A quad is seen, and solid, from the side where cross(b - a, c - a) points, with the numbers taken as they are (y up, z north).
Any flat quad works, so slabs, slopes and stairs are fine. Give stairs a slope in the solid part.
Two equal last corners make a triangle. Texture coordinates come from the position; water columns and textures assume
that the centre of the map is the centre of a block.

## Limits

int16 / 16 gives +-2047 m. The tested maps have up to 520 000 seen quads, 300 000 solid ones, 168 looks and a radius of 216 m.
Split groups by area (the converter uses 144 m) so that Unity can skip what is out of view.
