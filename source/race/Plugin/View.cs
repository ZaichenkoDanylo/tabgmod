using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HungerGames.Race
{
    /// <summary>The track in the player's world, and what lies, flies and shines on it.</summary>
    internal sealed class View
    {
        internal bool Alive => _root != null;

        private readonly GameObject _root;
        private readonly Track _track;
        private readonly List<Object> _made = new List<Object>();
        private readonly Dictionary<Mat, Material> _materials = new Dictionary<Mat, Material>();
        private readonly List<GameObject> _boxes = new List<GameObject>();
        private readonly Dictionary<ushort, GameObject> _things = new Dictionary<ushort, GameObject>();
        private readonly Dictionary<ushort, Vector3> _goals = new Dictionary<ushort, Vector3>();
        private readonly List<Glow> _glows = new List<Glow>();
        private readonly Mesh _cube, _ball, _disc;

        private sealed class Glow { internal byte Who; internal Effect Effect; internal float Until; internal GameObject Thing; }

        internal View(Track track, Vector3 centre)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _track = track;
            _root = new GameObject("HungerGamesRace");
            _root.transform.position = centre;
            foreach (Part part in Scenery.Build(track).Parts)
                Add(part);
            _cube = Shape(b => b.Box(Mat.Steel, Kind.Soft, new V3(), 1f, 1f, 1f));
            _ball = Shape(Ball);
            _disc = Shape(b => b.Prism(Mat.Steel, Kind.Soft, new V3(), 1f, 1f, 0.05f, 18));
            Material box = Own(new Color(1f, 1f, 1f), Question());
            foreach (Track.Spot spot in track.Boxes)
            {
                GameObject thing = Thing(_cube, box, 1.5f);
                V3 at = track.At(spot, 1.25f);
                thing.transform.localPosition = new Vector3(at.X, at.Y, at.Z);
                _boxes.Add(thing);
            }
            Plugin.Log.LogInfo("Built the track in " + watch.ElapsedMilliseconds + " ms.");
        }

        internal void Update(Picture now)
        {
            bool all = now.Phase == Phase.Lobby;
            for (int i = 0; i < _boxes.Count; i++)
            {
                bool there = all || (now.Boxes >> i & 1UL) != 0;
                if (_boxes[i].activeSelf != there)
                    _boxes[i].SetActive(there);
                if (there)
                    _boxes[i].transform.localRotation = Quaternion.Euler(20f, Time.time * 70f + i * 25f, 20f);
            }
            foreach (ushort gone in _things.Keys.Where(id => now.Lying.All(t => t.Id != id) && now.Flying.All(t => t.Id != id)).ToList())
            {
                Object.Destroy(_things[gone]);
                _things.Remove(gone);
                _goals.Remove(gone);
            }
            foreach (Picture.Thing thing in now.Lying.Concat(now.Flying))
            {
                var at = new Vector3(thing.At.X, thing.At.Y, thing.At.Z);
                if (!_things.ContainsKey(thing.Id))
                {
                    _things[thing.Id] = Make(thing.Kind);
                    _things[thing.Id].transform.localPosition = at;
                }
                _goals[thing.Id] = at;
            }
            foreach (Picture.Thing thing in now.Flying)
            {
                Transform t = _things[thing.Id].transform;
                Vector3 way = _goals[thing.Id] - t.localPosition;
                if (way.sqrMagnitude > 0.01f)
                    t.localRotation = Quaternion.LookRotation(way);
                // Ten pictures a second; glide between them.
                t.localPosition = Vector3.MoveTowards(t.localPosition, _goals[thing.Id], Mathf.Max(way.magnitude * 9f, 5f) * Time.deltaTime);
            }
            for (int i = _glows.Count - 1; i >= 0; i--)
            {
                Glow glow = _glows[i];
                Car car = Time.time < glow.Until ? Driver.CarOf(glow.Who) : null;
                if (car == null)
                {
                    Object.Destroy(glow.Thing);
                    _glows.RemoveAt(i);
                    continue;
                }
                Transform main = car.mainRig.transform;
                bool behind = glow.Effect == Effect.Boost, around = glow.Effect == Effect.Shield;
                glow.Thing.transform.position = main.position + (behind ? main.forward * -2.6f + Vector3.up * 0.2f : around ? Vector3.up * 0.3f : Vector3.up * (2.6f + 0.15f * Mathf.Sin(Time.time * 6f)));
                glow.Thing.transform.rotation = behind ? main.rotation : Quaternion.Euler(0f, Time.time * 200f, 0f);
                if (behind)
                    glow.Thing.transform.localScale = new Vector3(0.9f, 0.7f, 1.8f + 0.6f * Mathf.Sin(Time.time * 40f));
            }
        }

        /// <summary>Shows on a car what happens to it.</summary>
        internal void Show(byte who, Effect effect, float seconds)
        {
            foreach (Glow old in _glows.Where(g => g.Who == who && (g.Effect == effect || effect == Effect.ShieldGone && g.Effect == Effect.Shield)))
                old.Until = 0f;
            if (effect == Effect.ShieldGone || effect == Effect.None)
                return;
            // One's own shield would only stand in the way from inside; it is on the screen too, but the camera is behind the car.
            Color colour = effect == Effect.Boost ? new Color(1f, 0.55f, 0.1f, 0.8f) : effect == Effect.Shield ? new Color(0.35f, 0.75f, 1f, 0.22f)
                : effect == Effect.Slow ? new Color(0.65f, 0.4f, 1f, 0.9f) : effect == Effect.Reversed ? new Color(1f, 0.35f, 0.8f, 0.9f)
                : effect == Effect.Smoke ? new Color(0.35f, 0.35f, 0.35f, 0.85f) : new Color(1f, 0.85f, 0.15f, 0.9f);
            GameObject thing = Thing(effect == Effect.Shield || effect == Effect.Boost || effect == Effect.Smoke ? _ball : _cube, SeeThrough(colour), effect == Effect.Shield ? 3.1f : effect == Effect.Smoke ? 1.1f : 0.8f);
            _glows.Add(new Glow { Who = who, Effect = effect, Until = Time.time + seconds, Thing = thing });
        }

        internal void Destroy()
        {
            if (_root != null)
                Object.Destroy(_root);
            foreach (Object made in _made)
                if (made != null)
                    Object.Destroy(made);
            _made.Clear();
        }

        // ------------------------------------------------------------------ building

        private static void Ball(Builder b)
        {
            // Radius 1 around the middle, in five rings.
            const int rings = 6;
            for (int i = 0; i < rings; i++)
            {
                double low = Math.PI * i / rings, high = Math.PI * (i + 1) / rings;
                b.Prism(Mat.Steel, Kind.Soft, new V3(0, -(float)Math.Cos(low), 0), (float)Math.Sin(low), (float)Math.Sin(high), (float)(Math.Cos(low) - Math.Cos(high)), 12, false);
            }
        }

        private Mesh Shape(Action<Builder> build)
        {
            var b = new Builder();
            build(b);
            return ToMesh(b.Parts[0]);
        }

        private Mesh ToMesh(Part part)
        {
            var mesh = new Mesh { name = part.Mat + " " + part.Kind, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(part.Vertices.Select(v => new Vector3(v.X, v.Y, v.Z)).ToList());
            mesh.SetNormals(part.Normals.Select(v => new Vector3(v.X, v.Y, v.Z)).ToList());
            var uv = new List<Vector2>(part.Uv.Count / 2);
            for (int i = 0; i < part.Uv.Count; i += 2)
                uv.Add(new Vector2(part.Uv[i], part.Uv[i + 1]));
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(part.Triangles, 0);
            mesh.RecalculateBounds();
            _made.Add(mesh);
            return mesh;
        }

        internal static int GroundLayer => Mathf.Max(0, LayerMask.NameToLayer("Terrain"));

        private void Add(Part part)
        {
            Mesh mesh = ToMesh(part);
            var thing = new GameObject(mesh.name);
            thing.transform.SetParent(_root.transform, false);
            // The wheels of the game's cars look for the layer "Terrain".
            thing.layer = part.Kind == Kind.Ground ? GroundLayer : Mathf.Max(0, LayerMask.NameToLayer("Map"));
            if (part.Mat != Mat.Unseen)
            {
                thing.AddComponent<MeshFilter>().sharedMesh = mesh;
                thing.AddComponent<MeshRenderer>().sharedMaterial = MaterialOf(part.Mat);
            }
            if (part.Kind == Kind.Soft)
                return;
            MeshCollider solid = thing.AddComponent<MeshCollider>();
            solid.sharedMesh = mesh;
            if (part.Mat != Mat.Unseen)
                return;
            // Along the walls cars slide instead of sticking.
            var smooth = new PhysicMaterial("Wall") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0.1f, frictionCombine = PhysicMaterialCombine.Minimum };
            _made.Add(smooth);
            solid.sharedMaterial = smooth;
        }

        private GameObject Thing(Mesh mesh, Material material, float size)
        {
            var thing = new GameObject("Race thing");
            thing.transform.SetParent(_root.transform, false);
            thing.transform.localScale = Vector3.one * size;
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return thing;
        }

        private GameObject Make(Item kind)
        {
            switch (kind)
            {
                case Item.Oil:
                    return Thing(_disc, Own(new Color(0.07f, 0.06f, 0.09f), null), 2.2f);
                case Item.Mine:
                {
                    GameObject mine = Thing(_ball, Own(new Color(0.75f, 0.12f, 0.1f), null), 0.75f);
                    for (int i = 0; i < 5; i++)
                    {
                        // Spikes to all sides, the last one up.
                        GameObject spike = Thing(_cube, Own(new Color(0.15f, 0.15f, 0.17f), null), 1f);
                        spike.transform.SetParent(mine.transform, false);
                        spike.transform.localRotation = i < 4 ? Quaternion.Euler(0f, i * 45f, 0f) : Quaternion.Euler(90f, 0f, 0f);
                        spike.transform.localScale = new Vector3(0.22f, 0.22f, 2.6f);
                    }
                    return mine;
                }
                case Item.Rocket:
                {
                    GameObject rocket = Thing(_cube, Own(new Color(0.9f, 0.9f, 0.92f), null), 1f);
                    rocket.transform.localScale = new Vector3(0.45f, 0.45f, 1.6f);
                    GameObject fire = Thing(_ball, SeeThrough(new Color(1f, 0.6f, 0.1f, 0.85f)), 1f);
                    fire.transform.SetParent(rocket.transform, false);
                    fire.transform.localPosition = new Vector3(0f, 0f, -0.75f);
                    fire.transform.localScale = new Vector3(0.7f, 0.7f, 0.5f);
                    GameObject nose = Thing(_ball, Own(new Color(0.85f, 0.15f, 0.1f), null), 1f);
                    nose.transform.SetParent(rocket.transform, false);
                    nose.transform.localPosition = new Vector3(0f, 0f, 0.5f);
                    nose.transform.localScale = new Vector3(0.6f, 0.6f, 0.25f);
                    return rocket;
                }
                default:
                    return Thing(_ball, Own(new Color(0.16f, 0.17f, 0.2f), null), 0.8f);
            }
        }

        // ------------------------------------------------------------------ materials

        private readonly Dictionary<Color, Material> _own = new Dictionary<Color, Material>();

        private Material Own(Color colour, Texture2D texture)
        {
            if (texture == null && _own.TryGetValue(colour, out Material known))
                return known;
            var material = new Material(PlainShader()) { mainTexture = texture ?? Flat(colour) };
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", 0.2f);
            _made.Add(material);
            _made.Add(material.mainTexture);
            if (texture == null)
                _own[colour] = material;
            return material;
        }

        private static Texture2D Flat(Color colour)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.SetPixels(new[] { colour, colour, colour, colour });
            texture.Apply(false, true);
            return texture;
        }

        private Material MaterialOf(Mat mat)
        {
            if (_materials.TryGetValue(mat, out Material material))
                return material;
            material = new Material(PlainShader()) { name = "Race " + mat, mainTexture = Paint(mat) };
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", mat == Mat.Steel ? 0.4f : 0f);
            _made.Add(material.mainTexture);
            _made.Add(material);
            _materials[mat] = material;
            return material;
        }

        private static readonly Dictionary<Mat, Color32> Colours = new Dictionary<Mat, Color32>
        {
            { Mat.Asphalt, new Color32(66, 68, 74, 255) }, { Mat.Line, new Color32(238, 238, 232, 255) }, { Mat.KerbRed, new Color32(206, 46, 40, 255) }, { Mat.KerbWhite, new Color32(240, 240, 240, 255) },
            { Mat.Wall, new Color32(222, 226, 232, 255) }, { Mat.WallStripe, new Color32(226, 62, 50, 255) }, { Mat.Concrete, new Color32(152, 152, 156, 255) }, { Mat.Grass, new Color32(104, 164, 68, 255) },
            { Mat.DarkGrass, new Color32(72, 126, 52, 255) }, { Mat.Rock, new Color32(122, 106, 92, 255) }, { Mat.Trunk, new Color32(98, 74, 44, 255) }, { Mat.Leaves, new Color32(62, 138, 46, 255) },
            { Mat.Boost, new Color32(30, 190, 255, 255) }, { Mat.Checker, new Color32(245, 245, 245, 255) }, { Mat.Banner, new Color32(246, 180, 40, 255) }, { Mat.Steel, new Color32(120, 128, 140, 255) }
        };

        /// <summary>16 x 16 pixels to a metre, drawn here.</summary>
        private static Texture2D Paint(Mat mat)
        {
            const int size = 16;
            var random = new System.Random((int)mat * 31 + 5);
            Color32 colour = Colours[mat];
            float grain = mat == Mat.Grass || mat == Mat.DarkGrass || mat == Mat.Leaves || mat == Mat.Rock ? 0.25f : mat == Mat.Asphalt || mat == Mat.Concrete ? 0.14f : 0.03f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float shade = 1f + ((float)random.NextDouble() - 0.5f) * grain;
                    if (mat == Mat.Checker && (x < size / 2) != (y < size / 2))
                        shade = 0.1f;
                    // Arrowheads on what makes cars faster.
                    if (mat == Mat.Boost && (y + Mathf.Abs(x - size / 2)) % 8 < 3)
                        shade = 0.45f;
                    pixels[y * size + x] = new Color32((byte)Mathf.Clamp(colour.r * shade, 0f, 255f), (byte)Mathf.Clamp(colour.g * shade, 0f, 255f), (byte)Mathf.Clamp(colour.b * shade, 0f, 255f), 255);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { filterMode = mat == Mat.Asphalt ? FilterMode.Bilinear : FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>The side of a box: a question mark in a frame.</summary>
        private static Texture2D Question()
        {
            string[] rows =
            {
                "................", ".##############.", ".#            #.", ".#    ####    #.", ".#   ##  ##   #.", ".#       ##   #.", ".#      ##    #.", ".#     ##     #.",
                ".#     ##     #.", ".#            #.", ".#     ##     #.", ".#     ##     #.", ".#            #.", ".##############.", "................", "................"
            };
            var pixels = new Color32[256];
            for (int i = 0; i < 256; i++)
            {
                char c = rows[15 - i / 16][i % 16];
                pixels[i] = c == '#' ? new Color32(255, 255, 255, 255) : c == '.' ? new Color32(120, 60, 200, 255) : new Color32(255, 150, 40, 255);
            }
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Shader _plain;

        private static Shader PlainShader()
        {
            if (_plain != null)
                return _plain;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material material = cube.GetComponent<MeshRenderer>().sharedMaterial;
            Shader own = material != null ? material.shader : null;
            Object.Destroy(cube);
            if (own != null && own.isSupported && own.name != "Hidden/InternalErrorShader")
                _plain = own;
            else
                _plain = Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default");
            return _plain;
        }

        private Material SeeThrough(Color colour)
        {
            if (_own.TryGetValue(colour, out Material known))
                return known;
            Shader shader = Shader.Find("Sprites/Default");
            var material = new Material(shader != null ? shader : Shader.Find("Hidden/Internal-Colored")) { color = colour, renderQueue = 3000 };
            _made.Add(material);
            _own[colour] = material;
            return material;
        }
    }
}
