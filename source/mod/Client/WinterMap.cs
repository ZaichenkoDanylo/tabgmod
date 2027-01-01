using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HungerGames.Client
{
    /// <summary>
    /// New Year on the game's own big map: snow on everything, falling snow, and firs, lights
    /// and presents in the towns. It is the same for every player: what stands where is
    /// written in winter.txt, and the solid things are always there, whatever the settings say.
    /// </summary>
    internal sealed class WinterMap
    {
        private const string Scene = "Area_COMBINED";
        private const float Half = 1150f;       // the race and the arenas are beyond this

        private readonly GameObject _root;
        private readonly Dictionary<Mat, Material> _materials = new Dictionary<Mat, Material>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly Snowfall _falling;
        private readonly SnowCover _cover;

        private static WinterMap _now;
        private static bool _failed;
        private static float _since;

        /// <summary>Called every frame: puts the winter on when the big map is there, takes it off when an arena is.</summary>
        internal static void Tick()
        {
            // The game adds the map to its own scene, which stays the active one.
            bool wanted = ClientPlugin.Arena_ == null && SceneManager.GetSceneByName(Scene).isLoaded;
            if (!wanted)
            {
                _failed = false;
                _since = Time.unscaledTime;
                _now?.Destroy();
                _now = null;
                return;
            }
            // An arena is announced right after the scene is there; no need to build the winter for it.
            if (_failed || Time.unscaledTime - _since < 1.5f)
                return;
            try
            {
                if (_now != null && _now._root == null)
                {
                    _now.Destroy();
                    _now = null;
                }
                if (_now == null)
                    _now = new WinterMap();
                _now.Update();
            }
            catch (Exception e)
            {
                // A match without the winter is better than none.
                _failed = true;
                ClientPlugin.Log.LogError(e);
            }
        }

        private WinterMap()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _root = new GameObject("WinterMap");
            SceneManager.MoveGameObjectToScene(_root, SceneManager.GetSceneByName(Scene));
            int things = Decorate();
            try
            {
                if (ClientPlugin.SnowCoverOn.Value)
                {
                    _cover = SnowCover.Create();
                    if (_cover != null)
                        _cover.transform.SetParent(_root.transform, false);
                    else
                        ClientPlugin.Log.LogWarning("This computer's graphics (" + SystemInfo.graphicsDeviceType + ") can't show the snow cover.");
                }
                float amount = Mathf.Clamp(ClientPlugin.Snow.Value, 0f, 2f);
                if (amount > 0f)
                    _falling = new Snowfall(_root.transform, amount, Shader.Find("Sprites/Default") ?? ArenaView.PlainShader());
            }
            catch (Exception e)
            {
                ClientPlugin.Log.LogError(e);
            }
            ClientPlugin.Log.LogInfo("Winter on the big map: " + things + " things, snow cover " + (_cover != null ? "on" : "off") + ", " + watch.ElapsedMilliseconds + " ms.");
        }

        private void Update()
        {
            Camera eye = Camera.main;
            bool here = eye == null || Mathf.Abs(eye.transform.position.x) < Half && Mathf.Abs(eye.transform.position.z) < Half;
            if (_cover != null && _cover.gameObject.activeSelf != here)
                _cover.gameObject.SetActive(here);
            _falling?.Update();
            Twinkle();
        }

        private void Destroy()
        {
            _falling?.Destroy();
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            foreach (UnityEngine.Object made in _made)
                if (made != null)
                    UnityEngine.Object.Destroy(made);
            _made.Clear();
        }

        // ------------------------------------------------------------------ things

        private sealed class Piece
        {
            internal Mesh Mesh;
            internal Mat Mat;
            internal bool Solid;
        }

        private int Decorate()
        {
            int layer = LayerMask.NameToLayer("Map");
            var models = new Dictionary<Ornament, List<Piece>>();
            var strings = new Dictionary<Vector2Int, List<V3>>();
            int count = 0;
            foreach (string line in Lines())
            {
                string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 6 || p[0][0] == '#')
                    continue;
                var what = (Ornament)Enum.Parse(typeof(Ornament), p[0]);
                float[] f = p.Skip(1).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                count++;
                if (what == Ornament.Garland)
                {
                    var cell = new Vector2Int(Mathf.FloorToInt(f[0] / 64f), Mathf.FloorToInt(f[2] / 64f));
                    if (!strings.TryGetValue(cell, out List<V3> ends))
                        strings[cell] = ends = new List<V3>();
                    ends.Add(new V3(f[0], f[1], f[2]));
                    ends.Add(new V3(f[3], f[4], f[5]));
                    continue;
                }
                if (!models.TryGetValue(what, out List<Piece> pieces))
                    models[what] = pieces = Arena.Model(what).Select(Meshed).ToList();
                Place(what.ToString(), pieces, new Vector3(f[0], f[1], f[2]), f[3], f[4], layer, 0.012f);
            }
            foreach (var cell in strings)
            {
                // Near its own middle, so that distances are measured from there.
                V3 middle = cell.Value[0];
                Place("Lights", Arena.Strings(cell.Value.Select(v => v - middle).ToList()).Select(Meshed).ToList(), new Vector3(middle.X, middle.Y, middle.Z), 0f, 1f, layer, 0.05f);
            }
            return count;
        }

        private static IEnumerable<string> Lines()
        {
            using (Stream s = typeof(WinterMap).Assembly.GetManifestResourceStream("winter.txt"))
            using (var r = new StreamReader(s))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                    yield return line;
            }
        }

        private Piece Meshed(Part part)
        {
            var mesh = new Mesh { name = "Winter " + part.Mat, indexFormat = part.Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(part.Vertices.Select(v => new Vector3(v.X, v.Y, v.Z)).ToList());
            mesh.SetNormals(part.Normals.Select(v => new Vector3(v.X, v.Y, v.Z)).ToList());
            var uv = new List<Vector2>(part.Uv.Count / 2);
            for (int i = 0; i < part.Uv.Count; i += 2)
                uv.Add(new Vector2(part.Uv[i], part.Uv[i + 1]));
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(part.Triangles, 0);
            mesh.RecalculateBounds();
            _made.Add(mesh);
            return new Piece { Mesh = mesh, Mat = part.Mat, Solid = part.Kind != Kind.Soft };
        }

        private void Place(string name, List<Piece> pieces, Vector3 at, float yaw, float size, int layer, float gone)
        {
            var thing = new GameObject(name);
            thing.transform.SetParent(_root.transform, false);
            thing.transform.localPosition = at;
            thing.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            thing.transform.localScale = Vector3.one * size;
            var seen = new List<Renderer>();
            foreach (Piece piece in pieces)
            {
                var part = new GameObject(piece.Mesh.name) { layer = layer < 0 ? 0 : layer };
                part.transform.SetParent(thing.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = MaterialOf(piece.Mat);
                renderer.shadowCastingMode = Paint.Glows(piece.Mat) || piece.Mat == Mat.Wire ? ShadowCastingMode.Off : ShadowCastingMode.On;
                seen.Add(renderer);
                if (piece.Solid)
                    part.AddComponent<MeshCollider>().sharedMesh = piece.Mesh;
            }
            // Far away nothing of it is drawn.
            var group = thing.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(gone, seen.ToArray()) });
            group.RecalculateBounds();
        }

        /// <summary>The game's sun is strong: snow as white as it is would be one bright patch without any shape.</summary>
        internal static readonly Color Dim = new Color(0.74f, 0.76f, 0.80f);

        internal static bool White(Mat mat) => mat == Mat.Snow || mat == Mat.SnowBrick || mat == Mat.SnowPath || mat == Mat.White;

        private Material MaterialOf(Mat mat)
        {
            if (_materials.TryGetValue(mat, out Material material))
                return material;
            if (Paint.Glows(mat))
            {
                byte[] c = Paint.Base(mat);
                // After the sky, which would paint over them.
                material = new Material(Shader.Find("Sprites/Default") ?? ArenaView.PlainShader()) { color = new Color32(c[0], c[1], c[2], 255), renderQueue = 2600 };
            }
            else
            {
                material = new Material(ArenaView.PlainShader()) { mainTexture = Textures.Make(mat), mainTextureScale = Vector2.one / Paint.Metres(mat), enableInstancing = true };
                material.color = White(mat) ? Dim : new Color(0.86f, 0.86f, 0.86f);
                if (material.HasProperty("_Glossiness"))
                    material.SetFloat("_Glossiness", Paint.Gloss(mat));
                if (mat == Mat.Gold && material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", 0.35f);
                _made.Add(material.mainTexture);
            }
            material.name = "Winter " + mat;
            _made.Add(material);
            _materials[mat] = material;
            return material;
        }

        private void Twinkle()
        {
            for (Mat mat = Mat.GlowRed; mat <= Mat.GlowBlue; mat++)
                if (_materials.TryGetValue(mat, out Material material))
                {
                    byte[] c = Paint.Base(mat);
                    float light = (0.78f + 0.22f * Mathf.Sin(Time.time * 2.2f + (mat - Mat.GlowRed) * Mathf.PI / 2f)) / 255f;
                    material.color = new Color(c[0] * light, c[1] * light, c[2] * light, 1f);
                }
        }
    }
}
