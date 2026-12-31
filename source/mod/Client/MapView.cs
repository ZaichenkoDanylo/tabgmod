using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HungerGames.Client
{
    /// <summary>Builds the map from Minecraft, a little in every frame, so that the game doesn't freeze.</summary>
    internal sealed class MapView
    {
        // Kept until another map comes: a new match on the same one starts faster.
        private static Task<Loaded> _loading;
        private static string _loadingId;

        /// <summary>The map and, for each of its looks, the picture from the player's texture pack or null.</summary>
        private sealed class Loaded { internal MapMesh Map; internal Picture[] Blocks; internal Picture Chest; internal Overview Overview; }

        private static Loaded Load(string id, string folder, string wanted)
        {
            Loaded loaded = Read(id, folder, wanted);
            try
            {
                loaded.Overview = Overview.Of(loaded.Map, loaded.Blocks);
            }
            catch (Exception e)
            {
                ClientPlugin.Log.LogError("There is no picture of the map for its key: " + e);
            }
            return loaded;
        }

        private static Loaded Read(string id, string folder, string wanted)
        {
            var loaded = new Loaded { Map = MapMesh.Load(id) };
            Look[] looks = loaded.Map.Looks;
            loaded.Blocks = new Picture[looks.Length];
            loaded.Chest = TexturePack.ChestSheet(null);
            if (!Array.Exists(looks, l => l.Block.Exists))
                return loaded;
            // Without textures the map still works, so nothing here may stop it.
            try
            {
                using (TexturePack pack = TexturePack.Find(folder, wanted, m => ClientPlugin.Log.LogWarning(m)))
                {
                    if (pack == null)
                    {
                        ClientPlugin.Log.LogWarning("No texture pack is used: the mod draws the blocks itself.");
                        return loaded;
                    }
                    loaded.Chest = TexturePack.ChestSheet(pack);
                    int named = 0, found = 0;
                    for (int i = 0; i < looks.Length; i++)
                        if (looks[i].Block.Exists)
                        {
                            named++;
                            loaded.Blocks[i] = pack.Get(looks[i].Block);
                            if (loaded.Blocks[i] != null)
                                found++;
                            else
                                ClientPlugin.Log.LogInfo("The pack has no " + looks[i].Block.Name + ".");
                        }
                    ClientPlugin.Log.LogInfo("Textures from " + pack.Name + ": " + found + " of " + named + ".");
                }
            }
            catch (Exception e)
            {
                ClientPlugin.Log.LogError("The texture pack could not be used: " + e);
            }
            return loaded;
        }

        internal MapMesh Map { get; private set; }
        /// <summary>The map from above, or null.</summary>
        internal Overview Overview { get; private set; }
        internal bool Failed => Error != null;
        /// <summary>Why the map could not be built.</summary>
        internal string Error { get; private set; }

        private readonly Transform _parent;
        private readonly List<UnityEngine.Object> _made;
        private readonly Shader _shader;
        private readonly Func<Color, Material> _seeThrough;
        private readonly IEnumerator _work;
        private bool _done;

        internal MapView(string id, Transform parent, List<UnityEngine.Object> made, Shader shader, Func<Color, Material> seeThrough)
        {
            _parent = parent; _made = made; _shader = shader; _seeThrough = seeThrough;
            if (_loading == null || _loading.IsFaulted || _loadingId != id)
            {
                _loadingId = id;
                string folder = System.IO.Path.Combine(BepInEx.Paths.PluginPath, TexturePack.FolderName), wanted = ClientPlugin.Pack.Value;
                _loading = Task.Run(() => Load(id, folder, wanted));
            }
            _work = Work();
        }

        internal void Continue()
        {
            if (_done)
                return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                while (watch.ElapsedMilliseconds < 12)
                    if (!_work.MoveNext())
                    {
                        _done = true;
                        return;
                    }
                    else if (Map == null)
                        return;
            }
            catch (Exception e)
            {
                _done = true;
                Exception cause = e is AggregateException all ? all.GetBaseException() : e;
                Error = cause.GetType().Name + ": " + cause.Message;
                ClientPlugin.Log.LogError("The map could not be built: " + e);
            }
        }

        private IEnumerator Work()
        {
            Task<Loaded> loading = _loading;
            while (!loading.IsCompleted)
                yield return null;
            MapMesh map = loading.Result.Map;
            Picture[] blocks = loading.Result.Blocks;
            Map = map;
            Overview = loading.Result.Overview;
            float begun = Time.realtimeSinceStartup;
            // First what holds players up.
            foreach (QuadGroup g in map.Solid)
            {
                GameObject thing = Thing("Solid", g.Key == MapMesh.Ground ? "Terrain" : "Map");
                thing.AddComponent<MeshCollider>().sharedMesh = Make(g, false, false);
                yield return null;
            }
            ClientPlugin.Log.LogInfo("The map is solid after " + (Time.realtimeSinceStartup - begun).ToString("0.0") + " s.");
            if (map.Spots.Chests.Count > 0)
            {
                Texture2D sheet = Textures.Make(loading.Result.Chest);
                Material material = Opaque(new Look { R = 255, G = 255, B = 255, Picture = 1 }, sheet);
                _made.Add(sheet);
                Chests.Build(map.Spots.Chests, _parent, material, _made);
                yield return null;
            }
            var pictures = new Texture2D[map.Pictures.Length];
            for (int i = 0; i < pictures.Length; i++)
            {
                pictures[i] = Load(map.Pictures[i], i);
                yield return null;
            }
            var materials = new Material[map.Looks.Length];
            int missing = 0;
            foreach (QuadGroup g in map.Seen)
            {
                Look look = map.Looks[g.Key];
                bool clear = look.Pattern == Pattern.Glass || look.Pattern == Pattern.Water;
                // A picture that didn't load leaves its tint.
                if (look.Picture != 0 && pictures[look.Picture - 1] == null)
                    look.Picture = 0;
                if (materials[g.Key] == null)
                    materials[g.Key] = blocks[g.Key] != null ? FromPack(look, Textures.Make(blocks[g.Key]), clear)
                        : look.Block.Holes && look.Pattern == Pattern.Leaf ? FromPack(look, Textures.Make(Textures.Plant(look)), false)
                        : clear ? _seeThrough(new Color32(look.R, look.G, look.B, (byte)(look.Pattern == Pattern.Water ? 185 : 75)))
                        : look.Picture == 0 ? Opaque(look, Textures.Make(look)) : map.Pictures[look.Picture - 1].Holes ? WithHoles(look, pictures[look.Picture - 1]) : Opaque(look, pictures[look.Picture - 1]);
                if (!Show(g, materials[g.Key], look.Picture != 0, clear))
                    missing++;
                yield return null;
            }
            if (missing > 0)
                ClientPlugin.Log.LogWarning(missing + " of " + map.Seen.Length + " parts of the map can't be seen.");
            ClientPlugin.Log.LogInfo("The map is complete after " + (Time.realtimeSinceStartup - begun).ToString("0.0") + " s.");
        }

        /// <summary>Null when the game refuses the picture: the walls then show its tint, which beats having no map.</summary>
        private Texture2D Load(MapPicture picture, int number)
        {
            try
            {
                Texture2D texture = Textures.Make(picture);
                _made.Add(texture);
                return texture;
            }
            catch (Exception e)
            {
                ClientPlugin.Log.LogError("Picture " + number + " (" + picture.Width + " x " + picture.Height + ", holes: " + picture.Holes + ", " + picture.Data.Length + " bytes) didn't load: " + e.Message);
                return null;
            }
        }

        /// <summary>Players can stand on the map already, so a part that can't be drawn only leaves a gap.</summary>
        private bool Show(QuadGroup g, Material material, bool textured, bool clear)
        {
            try
            {
                GameObject thing = Thing("Seen", "Map");
                Mesh mesh = Make(g, true, textured);
                thing.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = thing.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = clear || g.Far ? ShadowCastingMode.Off : ShadowCastingMode.On;
                // Nothing on the map changes: the copy in main memory can go.
                mesh.UploadMeshData(true);
                return true;
            }
            catch (Exception e)
            {
                ClientPlugin.Log.LogError("A part of the map with " + g.Count + " quads can't be drawn: " + e.Message);
                return false;
            }
        }

        private GameObject Thing(string name, string layerName)
        {
            var thing = new GameObject(name);
            thing.transform.SetParent(_parent, false);
            int layer = LayerMask.NameToLayer(layerName);
            thing.layer = layer < 0 ? 0 : layer;
            return thing;
        }

        private Material _cutout;

        /// <summary>
        /// Leaves and fences. A built game only has the variants of the standard shader that it uses itself, so look
        /// for one with holes; the sprite shader is always there, but it knows no light and shows some leaves in the wrong order.
        /// </summary>
        private Material WithHoles(Look look, Texture2D picture)
        {
            if (_cutout == null)
            {
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                    if (m.shader != null && m.shader.name == "Standard" && m.IsKeywordEnabled("_ALPHATEST_ON"))
                    {
                        _cutout = new Material(m.shader) { name = "Holes", renderQueue = 2450 };
                        _cutout.EnableKeyword("_ALPHATEST_ON");
                        _cutout.SetFloat("_Mode", 1f);
                        _cutout.SetFloat("_Cutoff", 0.4f);
                        _cutout.SetFloat("_Glossiness", 0f);
                        break;
                    }
                if (_cutout == null)
                    _cutout = _seeThrough(Color.white);
                else
                    _made.Add(_cutout);
                ClientPlugin.Log.LogInfo("Shader for leaves and fences: " + _cutout.shader.name);
            }
            float light = _cutout.shader.name == "Standard" ? 1f : 0.7f;
            var material = new Material(_cutout) { mainTexture = picture, color = new Color(look.R / 255f * light, look.G / 255f * light, look.B / 255f * light) };
            _made.Add(material);
            return material;
        }

        private Material FromPack(Look look, Texture2D texture, bool clear)
        {
            _made.Add(texture);
            look.R = look.G = look.B = 255;
            look.Picture = 1;
            if (!clear)
                return look.Block.Holes ? WithHoles(look, texture) : Opaque(look, texture);
            // This shader knows no light, so make it a little darker than white.
            Material material = _seeThrough(new Color(0.85f, 0.85f, 0.85f, 1f));
            material.mainTexture = texture;
            return material;
        }

        private Material Opaque(Look look, Texture2D texture)
        {
            var material = new Material(_shader) { name = "Block", mainTexture = texture };
            // A drawn texture has the colour in it already.
            if (look.Picture != 0 && material.HasProperty("_Color"))
                material.color = new Color32(look.R, look.G, look.B, 255);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", look.Pattern == Pattern.Metal ? 0.35f : 0f);
            if (look.Picture == 0)
                _made.Add(texture);
            _made.Add(material);
            return material;
        }

        private Mesh Make(QuadGroup g, bool drawn, bool textured)
        {
            int n = g.Count * 4;
            var corners = new Vector3[n];
            var triangles = new int[g.Count * 6];
            Vector3[] normals = drawn ? new Vector3[n] : null;
            Vector2[] uv = drawn ? new Vector2[n] : null;
            for (int i = 0; i < n; i++)
            {
                V3 c = g.Corner(i);
                corners[i] = new Vector3(c.X, c.Y, c.Z);
            }
            for (int q = 0; q < g.Count; q++)
            {
                int i = q * 4, t = q * 6;
                triangles[t] = i; triangles[t + 1] = i + 1; triangles[t + 2] = i + 2;
                triangles[t + 3] = i; triangles[t + 4] = i + 2; triangles[t + 5] = i + 3;
                if (!drawn)
                    continue;
                Vector3 normal = Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).normalized;
                for (int k = i; k < i + 4; k++)
                {
                    // One texture to a block; blocks are centred on the map's centre.
                    Vector3 c = corners[k];
                    normals[k] = normal;
                    if (textured)
                    {
                        // Both count from the picture's first row, so nothing has to be turned over.
                        uv[k] = new Vector2(g.Coordinates[k] * g.CoordinateStep, g.Coordinates[n + k] * g.CoordinateStep);
                        continue;
                    }
                    uv[k] = Mathf.Abs(normal.y) > 0.5f ? new Vector2(c.x + 0.5f, c.z + 0.5f)
                        : Mathf.Abs(normal.x) > 0.5f ? new Vector2(c.z + 0.5f, c.y) : new Vector2(c.x + 0.5f, c.y);
                }
            }
            var mesh = new Mesh { name = "Map", indexFormat = IndexFormat.UInt32, vertices = corners };
            if (drawn)
            {
                mesh.normals = normals;
                mesh.uv = uv;
            }
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            _made.Add(mesh);
            return mesh;
        }
    }
}
