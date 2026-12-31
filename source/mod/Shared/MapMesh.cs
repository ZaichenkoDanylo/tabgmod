using System;
using System.Collections.Generic;
using System.IO;

namespace HungerGames
{
    public enum Pattern : byte { Plain, Planks, Bricks, Log, Leaf, Metal, Smooth, Roof, Cloth, Glass, Water, Shelf, Hay, Cobble }

    public struct Look
    {
        public byte R, G, B;
        public Pattern Pattern;
        /// <summary>Which of the map's pictures it shows, tinted with the colour; 0 for none, then the pattern is drawn.</summary>
        public int Picture;
        /// <summary>What it shows of the player's texture pack, if the map names that.</summary>
        public BlockTexture Block;
    }

    /// <summary>A texture as graphics cards read it, with all its smaller copies.</summary>
    public struct MapPicture
    {
        public int Width, Height;
        /// <summary>DXT5, else DXT1.</summary>
        public bool Holes;
        public byte[] Data;
    }

    /// <summary>Quads of one look (or one kind of ground, for collision) in one part of the map.</summary>
    public sealed class QuadGroup
    {
        public int Key;
        /// <summary>Mountains behind the border, which nobody gets to.</summary>
        public bool Far;
        public int Count;
        internal float Steps;
        /// <summary>In steps of 1/Steps m: every x, then every y, then every z; four corners to a quad.</summary>
        public short[] Corners;
        /// <summary>Texture coordinates, every u and then every v; null in maps without textures.</summary>
        public short[] Coordinates;
        /// <summary>The size of one step of them.</summary>
        public float CoordinateStep;

        public V3 Corner(int i)
        {
            int n = Count * 4;
            return new V3(Corners[i] / Steps, Corners[n + i] / Steps, Corners[2 * n + i] / Steps);
        }
    }

    public struct Ladder
    {
        public float X, Z, Bottom, Top;
        /// <summary>Towards the wall it hangs on.</summary>
        public int WallX, WallZ;
    }

    /// <summary>The map converted from Minecraft: what players see, touch, climb and swim in.</summary>
    public sealed class MapMesh
    {
        /// <summary>Keys of <see cref="Solid"/>.</summary>
        public const int Ground = 0, Built = 1;

        public MapSpots Spots;
        public Look[] Looks;
        /// <summary>Empty in maps from Minecraft.</summary>
        public MapPicture[] Pictures = new MapPicture[0];
        public QuadGroup[] Seen, Solid;
        public Ladder[] Ladders;
        private readonly Dictionary<int, List<float[]>> _water = new Dictionary<int, List<float[]>>();

        public static MapMesh Load(string id)
        {
            using (var r = MapFile.Open(id))
            {
                var m = new MapMesh { Spots = MapSpots.Read(r) };
                float steps = m.Spots.Steps;
                m.Looks = new Look[r.ReadUInt16()];
                for (int i = 0; i < m.Looks.Length; i++)
                    m.Looks[i] = new Look { R = r.ReadByte(), G = r.ReadByte(), B = r.ReadByte(), Pattern = (Pattern)r.ReadByte(), Picture = m.Spots.Textured ? r.ReadUInt16() : 0, Block = m.Spots.Named ? ReadBlock(r) : default(BlockTexture) };
                if (m.Spots.Textured)
                    m.Pictures = ReadPictures(r);
                foreach (Look look in m.Looks)
                    if (look.Picture > m.Pictures.Length)
                        throw new InvalidDataException("The map file is damaged.");
                m.Seen = Groups(r, steps, m.Spots.Textured);
                m.Solid = Groups(r, steps, false);
                m.Ladders = new Ladder[r.ReadUInt16()];
                for (int i = 0; i < m.Ladders.Length; i++)
                    m.Ladders[i] = new Ladder
                    {
                        X = r.ReadInt16() / steps, Bottom = r.ReadInt16() / steps, Z = r.ReadInt16() / steps, Top = r.ReadInt16() / steps,
                        WallX = r.ReadSByte(), WallZ = r.ReadSByte(),
                    };
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    int key = Cell(r.ReadInt16() / steps, r.ReadInt16() / steps);
                    if (!m._water.TryGetValue(key, out List<float[]> column))
                        m._water[key] = column = new List<float[]>(1);
                    column.Add(new[] { r.ReadInt16() / steps, r.ReadInt16() / steps });
                }
                return m;
            }
        }

        private static BlockTexture ReadBlock(BinaryReader r) => new BlockTexture
        {
            Name = r.ReadString(), Over = r.ReadString(), R = r.ReadByte(), G = r.ReadByte(), B = r.ReadByte(), Colours = r.ReadByte(), Flags = r.ReadByte(),
        };

        private static MapPicture[] ReadPictures(BinaryReader r)
        {
            var pictures = new MapPicture[r.ReadUInt16()];
            for (int i = 0; i < pictures.Length; i++)
            {
                var p = new MapPicture { Width = r.ReadUInt16(), Height = r.ReadUInt16(), Holes = r.ReadByte() != 0 };
                p.Data = Bytes(r, r.ReadInt32());
                pictures[i] = p;
            }
            return pictures;
        }

        private static byte[] Bytes(BinaryReader r, int count)
        {
            byte[] raw = r.ReadBytes(count);
            if (raw.Length != count)
                throw new EndOfStreamException("The map file is cut short.");
            return raw;
        }

        private static QuadGroup[] Groups(BinaryReader r, float steps, bool textured)
        {
            var groups = new QuadGroup[r.ReadUInt16()];
            for (int i = 0; i < groups.Length; i++)
            {
                var g = new QuadGroup { Key = r.ReadUInt16(), Far = r.ReadByte() != 0, Count = r.ReadInt32(), Steps = steps };
                byte[] raw = Bytes(r, g.Count * 24);
                g.Corners = new short[g.Count * 12];
                Buffer.BlockCopy(raw, 0, g.Corners, 0, raw.Length);
                if (textured)
                {
                    g.CoordinateStep = r.ReadSingle();
                    raw = Bytes(r, g.Count * 16);
                    g.Coordinates = new short[g.Count * 8];
                    Buffer.BlockCopy(raw, 0, g.Coordinates, 0, raw.Length);
                }
                groups[i] = g;
            }
            return groups;
        }

        // The map's centre is the middle of a block.
        private static int Cell(float x, float z) => (int)Math.Floor(x + 0.5f) * 4096 + (int)Math.Floor(z + 0.5f);

        /// <summary>The water's surface, if this point is in a pool or up to a metre over it.</summary>
        public bool WaterAt(float x, float y, float z, out float surface)
        {
            surface = 0;
            if (Math.Abs(x) > 1000 || Math.Abs(z) > 1000 || !_water.TryGetValue(Cell(x, z), out List<float[]> column))
                return false;
            foreach (float[] c in column)
                if (y > c[0] - 0.5f && y < c[1] + 1f)
                {
                    surface = c[1];
                    return true;
                }
            return false;
        }

        /// <summary>The ladder a player with hips at this point can climb.</summary>
        public bool LadderAt(float x, float y, float z, out Ladder ladder)
        {
            foreach (Ladder l in Ladders)
                if (Math.Abs(l.X - x) < 0.8f && Math.Abs(l.Z - z) < 0.8f && y > l.Bottom - 0.3f && y < l.Top + 1.15f)
                {
                    ladder = l;
                    return true;
                }
            ladder = default(Ladder);
            return false;
        }
    }
}
