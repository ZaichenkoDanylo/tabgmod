using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HungerGames.MapImport
{
    /// <summary>One mesh where it stands in the world, with one material.</summary>
    public sealed class Piece
    {
        public string Name;
        public Dictionary<string, object> Extras;
        /// <summary>Index into <see cref="Glb.Materials"/>, or -1.</summary>
        public int Material;
        public List<Triangle> Triangles;
    }

    public sealed class GlbMaterial
    {
        public string Name = "", Alpha = "OPAQUE", Texture;
        public double[] Factor = { 1, 1, 1, 1 };
        public bool DoubleSided;
        /// <summary>Which of the mesh's texture coordinates count: 1, 2, or 0 for a texture laid over the world.</summary>
        public int UvSet = 1;
        /// <summary>u = [0] x + [1] y + [2], v = [3] x + [4] y + [5].</summary>
        public double[] Lay = { 1, 0, 0, 0, 1, 0 };

        public Uv At(double x, double y) => new Uv(Lay[0] * x + Lay[1] * y + Lay[2], Lay[3] * x + Lay[4] * y + Lay[5]);
    }

    /// <summary>Reads the part of glTF that Source 2 Viewer writes: triangles, transforms, materials and extras.</summary>
    public sealed class Glb
    {
        public readonly List<GlbMaterial> Materials = new List<GlbMaterial>();
        public readonly List<Piece> Pieces = new List<Piece>();

        private readonly Dictionary<string, object> _json;
        private readonly byte[] _data;

        public Glb(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 20 || BitConverter.ToUInt32(file, 0) != 0x46546C67)
                throw new InvalidDataException(path + " is not a glb file");
            int length = BitConverter.ToInt32(file, 12);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 1000 };
            _json = (Dictionary<string, object>)serializer.DeserializeObject(Encoding.UTF8.GetString(file, 20, length));
            int start = 20 + length + 8;
            _data = new byte[Math.Max(0, file.Length - start)];
            Buffer.BlockCopy(file, file.Length - _data.Length, _data, 0, _data.Length);
            ReadMaterials(Path.GetDirectoryName(path));
            foreach (object scene in List(_json, "scenes"))
                foreach (object node in List(scene, "nodes"))
                    ReadNode(Convert.ToInt32(node), Identity);
        }

        private static readonly double[] Identity = { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };

        private static object Get(object of, string key) =>
            of is Dictionary<string, object> d && d.TryGetValue(key, out object value) ? value : null;

        private static IList List(object of, string key) => Get(of, key) as IList ?? new object[0];

        private static int Int(object of, string key, int otherwise) => Get(of, key) is object v ? Convert.ToInt32(v) : otherwise;

        private static double[] Numbers(object of, string key, double[] otherwise) =>
            Get(of, key) is IList list ? list.Cast<object>().Select(Convert.ToDouble).ToArray() : otherwise;

        private void ReadMaterials(string folder)
        {
            foreach (object m in List(_json, "materials"))
            {
                var material = new GlbMaterial { Name = Get(m, "name") as string ?? "", Alpha = Get(m, "alphaMode") as string ?? "OPAQUE" };
                object pbr = Get(m, "pbrMetallicRoughness");
                material.Factor = Numbers(pbr, "baseColorFactor", material.Factor);
                int texture = Int(Get(pbr, "baseColorTexture"), "index", -1);
                if (texture >= 0)
                {
                    int image = Int(List(_json, "textures")[texture], "source", -1);
                    if (image >= 0 && Get(List(_json, "images")[image], "uri") is string uri && !uri.StartsWith("data:"))
                        material.Texture = Path.Combine(folder, Uri.UnescapeDataString(uri));
                }
                material.DoubleSided = Get(m, "doubleSided") is bool both && both;
                ReadLay(material, Get(Get(m, "extras"), "vmat"));
                Materials.Add(material);
            }
        }

        /// <summary>
        /// How the game turns and scales a texture on the wall. glTF has no word for it, but the exporter
        /// writes the material's own numbers beside it. Of blended materials the first layer is drawn.
        /// </summary>
        private static void ReadLay(GlbMaterial material, object vmat)
        {
            if (vmat == null)
                return;
            string layer = Get(Get(vmat, "TextureParams"), "g_tColor1") != null ? "1" : "";
            object vectors = Get(vmat, "VectorParams"), floats = Get(vmat, "FloatParams"), ints = Get(vmat, "IntParams");
            double[] scale = Numbers(vectors, "g_vTexCoordScale" + layer, new double[] { 1, 1 });
            double[] centre = Numbers(vectors, "g_vTexCoordCenter" + layer, new[] { 0.5, 0.5 });
            double[] offset = Numbers(vectors, "g_vTexCoordOffset" + layer, new double[] { 0, 0 });
            double turn = Numbers(new Dictionary<string, object> { { "r", new[] { Get(floats, "g_flTexCoordRotation" + layer) ?? 0 } } }, "r", null)[0] * Math.PI / 180;
            double c = Math.Cos(turn), s = Math.Sin(turn);
            material.UvSet = Int(ints, "g_nUVSet" + layer, 1);
            material.Lay = new[]
            {
                c * scale[0], -s * scale[1], centre[0] + offset[0] + s * centre[1] - c * centre[0],
                s * scale[0], c * scale[1], centre[1] + offset[1] - s * centre[0] - c * centre[1],
            };
        }

        private void ReadNode(int index, double[] parent)
        {
            object node = List(_json, "nodes")[index];
            double[] world = Multiply(Local(node), parent);
            int mesh = Int(node, "mesh", -1);
            if (mesh >= 0)
            {
                object m = List(_json, "meshes")[mesh];
                foreach (object primitive in List(m, "primitives"))
                    if (Int(primitive, "mode", 4) == 4)
                        Pieces.Add(new Piece
                        {
                            Name = Get(node, "name") as string ?? Get(m, "name") as string ?? "",
                            Extras = Get(node, "extras") as Dictionary<string, object> ?? new Dictionary<string, object>(),
                            Material = Int(primitive, "material", -1),
                            Triangles = Read(primitive, world),
                        });
            }
            foreach (object child in List(node, "children"))
                ReadNode(Convert.ToInt32(child), world);
        }

        /// <summary>Row vectors, as the numbers lie in the file.</summary>
        private static double[] Local(object node)
        {
            if (Get(node, "matrix") != null)
                return Numbers(node, "matrix", Identity);
            double[] t = Numbers(node, "translation", new double[3]), s = Numbers(node, "scale", new double[] { 1, 1, 1 });
            double[] q = Numbers(node, "rotation", new double[] { 0, 0, 0, 1 });
            double x = q[0], y = q[1], z = q[2], w = q[3];
            return new[]
            {
                (1 - 2 * (y * y + z * z)) * s[0], 2 * (x * y + z * w) * s[0], 2 * (x * z - y * w) * s[0], 0,
                2 * (x * y - z * w) * s[1], (1 - 2 * (x * x + z * z)) * s[1], 2 * (y * z + x * w) * s[1], 0,
                2 * (x * z + y * w) * s[2], 2 * (y * z - x * w) * s[2], (1 - 2 * (x * x + y * y)) * s[2], 0,
                t[0], t[1], t[2], 1,
            };
        }

        private static double[] Multiply(double[] a, double[] b)
        {
            var r = new double[16];
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    for (int k = 0; k < 4; k++)
                        r[i * 4 + j] += a[i * 4 + k] * b[k * 4 + j];
            return r;
        }

        private int Offset(object accessor, out int stride, int size)
        {
            object view = List(_json, "bufferViews")[Int(accessor, "bufferView", 0)];
            stride = Int(view, "byteStride", size);
            return Int(view, "byteOffset", 0) + Int(accessor, "byteOffset", 0);
        }

        private List<Triangle> Read(object primitive, double[] world)
        {
            var triangles = new List<Triangle>();
            object position = List(_json, "accessors")[Int(Get(primitive, "attributes"), "POSITION", 0)];
            if (Int(position, "componentType", 0) != 5126)
                throw new InvalidDataException("Positions are not floats");
            int at = Offset(position, out int stride, 12);
            var points = new Vec[Int(position, "count", 0)];
            for (int i = 0; i < points.Length; i++, at += stride)
            {
                double x = BitConverter.ToSingle(_data, at), y = BitConverter.ToSingle(_data, at + 4), z = BitConverter.ToSingle(_data, at + 8);
                // The mod's z points the other way than glTF's.
                points[i] = new Vec(x * world[0] + y * world[4] + z * world[8] + world[12],
                    x * world[1] + y * world[5] + z * world[9] + world[13],
                    -(x * world[2] + y * world[6] + z * world[10] + world[14]));
            }
            int[] order = Indices(primitive, points.Length);
            int number = Int(primitive, "material", -1);
            GlbMaterial material = number < 0 ? new GlbMaterial() : Materials[number];
            Uv[] uv = Coordinates(primitive, material, points.Length);
            // That mirrors every triangle, and so does a node with a negative scale.
            double determinant = world[0] * (world[5] * world[10] - world[6] * world[9]) - world[1] * (world[4] * world[10] - world[6] * world[8])
                + world[2] * (world[4] * world[9] - world[5] * world[8]);
            bool turn = determinant > 0;
            for (int i = 0; i + 2 < order.Length; i += 3)
            {
                int a = order[i], b = order[turn ? i + 2 : i + 1], c = order[turn ? i + 1 : i + 2];
                var t = new Triangle { A = points[a], B = points[b], C = points[c] };
                if (uv != null)
                {
                    t.UvA = uv[a]; t.UvB = uv[b]; t.UvC = uv[c];
                }
                else
                {
                    Vec n = t.Cross;
                    double x = Math.Abs(n.X), y = Math.Abs(n.Y), z = Math.Abs(n.Z);
                    // The game repeats these every 64 inches.
                    Uv Over(Vec v) => material.At((y >= x && y >= z || z >= x ? v.X : v.Z) / 1.6256, (y >= x && y >= z ? v.Z : -v.Y) / 1.6256);
                    t.UvA = Over(t.A); t.UvB = Over(t.B); t.UvC = Over(t.C);
                }
                triangles.Add(t);
            }
            return triangles;
        }

        /// <summary>Null when the mesh has none.</summary>
        private Uv[] Coordinates(object primitive, GlbMaterial material, int points)
        {
            object attributes = Get(primitive, "attributes");
            int index = material.UvSet == 0 ? -1 : material.UvSet == 2 ? Int(attributes, "TEXCOORD_1", -1) : Int(attributes, "TEXCOORD_0", -1);
            if (index < 0)
                return null;
            object accessor = List(_json, "accessors")[index];
            if (Int(accessor, "componentType", 0) != 5126)
                return null;
            int at = Offset(accessor, out int stride, 8);
            var uv = new Uv[points];
            for (int i = 0; i < points; i++, at += stride)
                uv[i] = material.At(BitConverter.ToSingle(_data, at), BitConverter.ToSingle(_data, at + 4));
            return uv;
        }

        private int[] Indices(object primitive, int points)
        {
            int index = Int(primitive, "indices", -1);
            if (index < 0)
                return Enumerable.Range(0, points).ToArray();
            object accessor = List(_json, "accessors")[index];
            int type = Int(accessor, "componentType", 0), size = type == 5125 ? 4 : type == 5123 ? 2 : 1;
            int at = Offset(accessor, out int stride, size);
            var order = new int[Int(accessor, "count", 0)];
            for (int i = 0; i < order.Length; i++, at += stride)
                order[i] = size == 4 ? BitConverter.ToInt32(_data, at) : size == 2 ? BitConverter.ToUInt16(_data, at) : _data[at];
            return order;
        }
    }
}
