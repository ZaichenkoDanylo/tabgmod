using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HungerGames.Client
{
    /// <summary>The arena in the player's world: meshes, colliders, cages and the zone's wall.</summary>
    internal sealed class ArenaView
    {
        internal readonly ArenaConfig Config;
        internal bool Alive => _root != null;

        private readonly GameObject _root, _cages, _wall;
        private readonly Dictionary<Mat, Material> _materials = new Dictionary<Mat, Material>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly MapView _map;
        private readonly List<ChestSpot> _chests;
        private readonly Snowfall _snow;
        private float _radius;

        /// <summary>The converted map, once it is loaded.</summary>
        internal MapMesh Map => _map?.Map;
        /// <summary>The chests that players can open, once they stand there.</summary>
        internal List<ChestSpot> Chests => _map != null ? _map.Map?.Spots.Chests : _chests;
        /// <summary>The map from above, once it is painted.</summary>
        internal Overview Overview => _map != null ? _map.Overview : _painting != null && _painting.Status == TaskStatus.RanToCompletion ? _painting.Result : null;
        private readonly Task<Overview> _painting;
        internal bool Failed => _map != null && _map.Failed;
        internal string Error => _map?.Error;

        internal ArenaView(ArenaConfig config)
        {
            Config = config;
            _radius = Arena.Radius + 2f;
            float low = -15f, high = 70f;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _root = new GameObject("HungerGamesArena");
            _root.transform.position = new Vector3(config.Centre.X, config.Centre.Y, config.Centre.Z);
            Builder cages;
            if (config.Map != MapFile.Island)
            {
                _map = new MapView(config.Map, _root.transform, _made, PlainShader(), SeeThrough);
                cages = new Builder();
                MapSpots spots = MapSpots.Load(config.Map);
                _radius = spots.Radius;
                low = spots.Low - 5f;
                // Some borders are far higher than anyone gets.
                high = Mathf.Min(spots.High, 110f) + 15f;
                if (ClientPlugin.Mode.Cages)
                    foreach (V3 start in spots.Starts)
                        cages.Cage(start);
                // Invisible, just inside the map's own glass border.
                var border = new Builder();
                border.Tube(Mat.Barrier, Kind.Solid, new V3(0, low, 0), _radius - 0.4f, high - low, 72);
                Add(border.Parts[0], _root.transform);
            }
            else
            {
                var arena = new Arena(config.Seed);
                foreach (Part part in arena.World.Parts)
                    Add(part, _root.transform);
                _painting = Task.Run(() => Overview.Of(arena, Textures.Colour));
                cages = arena.Cages;
                _chests = arena.Chests;
                var material = new Material(PlainShader()) { name = "Chest", mainTexture = Textures.Make(TexturePack.ChestSheet(null)) };
                if (material.HasProperty("_Glossiness"))
                    material.SetFloat("_Glossiness", 0f);
                _made.Add(material.mainTexture);
                _made.Add(material);
                Client.Chests.Build(_chests, _root.transform, material, _made);
                float amount = Mathf.Clamp(ClientPlugin.Snow.Value, 0f, 2f);
                if (amount > 0f)
                    try
                    {
                        _snow = new Snowfall(_root.transform, amount, Shader.Find("Sprites/Default") ?? PlainShader());
                    }
                    catch (Exception e)
                    {
                        // The match goes on without it.
                        ClientPlugin.Log.LogError(e);
                    }
            }

            _cages = new GameObject("Cages");
            _cages.transform.SetParent(_root.transform, false);
            foreach (Part part in cages.Parts)
                Add(part, _cages.transform);

            var tube = new Builder();
            tube.Tube(Mat.Barrier, Kind.Soft, new V3(0, low, 0), 1f, high - low, 72);
            _wall = Add(tube.Parts[0], _root.transform, SeeThrough(new Color(1f, 0.25f, 0.12f, 0.22f)));
            _wall.SetActive(false);
            ClientPlugin.Log.LogInfo("Built the arena in " + watch.ElapsedMilliseconds + " ms.");
        }

        internal void Update(MatchState state)
        {
            _map?.Continue();
            _snow?.Update();
            Twinkle();
            bool caged = state.Phase == Phase.Lobby || state.Phase == Phase.Freeze;
            if (_cages.activeSelf != caged)
                _cages.SetActive(caged);
            bool zone = state.Phase >= Phase.Grace && state.Phase != Phase.Open;
            if (_wall.activeSelf != zone)
                _wall.SetActive(zone);
            // The server reports twice a second; glide between its reports.
            _radius = Mathf.Lerp(_radius, state.Radius, 1f - Mathf.Exp(-4f * Time.deltaTime));
            _wall.transform.localScale = new Vector3(_radius, 1f, _radius);
        }

        internal void Destroy()
        {
            _snow?.Destroy();
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            foreach (UnityEngine.Object made in _made)
                if (made != null)
                    UnityEngine.Object.Destroy(made);
            _made.Clear();
        }

        /// <summary>The coloured lights grow brighter and dimmer in turns.</summary>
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

        // ------------------------------------------------------------------ building

        private GameObject Add(Part part, Transform parent, Material material = null)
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

            var thing = new GameObject(mesh.name);
            thing.transform.SetParent(parent, false);
            // The game's players walk on both layers; its ground checks look at "Terrain".
            int layer = LayerMask.NameToLayer(part.Kind == Kind.Ground ? "Terrain" : "Map");
            thing.layer = layer < 0 ? 0 : layer;
            if (part.Mat != Mat.Barrier || material != null)
            {
                thing.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = thing.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material != null ? material : MaterialOf(part.Mat);
                bool clear = material != null || part.Mat == Mat.Glass || part.Mat == Mat.Water || part.Mat == Mat.Wire || Paint.Glows(part.Mat);
                renderer.shadowCastingMode = clear ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            if (part.Kind != Kind.Soft)
                thing.AddComponent<MeshCollider>().sharedMesh = mesh;
            return thing;
        }

        private Material MaterialOf(Mat mat)
        {
            if (_materials.TryGetValue(mat, out Material material))
                return material;
            if (mat == Mat.Glass)
                material = SeeThrough(new Color(0.75f, 0.93f, 1f, 0.2f));
            else if (mat == Mat.Water)
                material = SeeThrough(new Color(0.16f, 0.4f, 0.85f, 0.75f));
            else if (Paint.Glows(mat))
            {
                byte[] c = Paint.Base(mat);
                material = SeeThrough(new Color32(c[0], c[1], c[2], 255));
                // After the sky, which would paint over them, and before the glass tubes and the zone.
                material.renderQueue = 2600;
            }
            else
            {
                material = new Material(PlainShader()) { name = "Arena " + mat, mainTexture = Textures.Make(mat), mainTextureScale = Vector2.one / Paint.Metres(mat) };
                if (WinterMap.White(mat))
                    material.color = WinterMap.Dim;
                if (material.HasProperty("_Glossiness"))
                    material.SetFloat("_Glossiness", Paint.Gloss(mat));
                if (mat == Mat.Gold && material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", 0.35f);
                _made.Add(material.mainTexture);
                _made.Add(material);
            }
            _materials[mat] = material;
            return material;
        }

        private static Shader _plain;

        internal static Shader PlainShader()
        {
            if (_plain != null)
                return _plain;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material material = cube.GetComponent<MeshRenderer>().sharedMaterial;
            Shader own = material != null ? material.shader : null;
            UnityEngine.Object.Destroy(cube);
            if (own != null && own.isSupported && own.name != "Hidden/InternalErrorShader")
                _plain = own;
            else
                _plain = Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default");
            ClientPlugin.Log.LogInfo("Arena shader: " + _plain.name);
            return _plain;
        }

        private Material SeeThrough(Color colour)
        {
            Shader shader = Shader.Find("Sprites/Default");
            var material = new Material(shader != null ? shader : Shader.Find("Hidden/Internal-Colored")) { color = colour };
            material.renderQueue = 3000;
            _made.Add(material);
            return material;
        }
    }
}
