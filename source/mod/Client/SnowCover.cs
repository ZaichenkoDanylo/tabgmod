using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace HungerGames.Client
{
    /// <summary>
    /// Snow over the whole of the game's own map.
    ///
    /// Nothing of the map is changed. The game draws its world in two steps: first what every
    /// pixel is (colour, direction, distance), then the light on it. Between the two, this lays
    /// snow on every pixel that looks at the sky, so roofs, trees, rocks, cars and roads are all
    /// covered the same way and the sun and the shadows fall on the snow by themselves.
    ///
    /// What is open to the sky is read from a height map of the world seen from above. It is
    /// drawn in squares around the player, a square at a time, so it costs next to nothing.
    /// </summary>
    internal sealed class SnowCover : MonoBehaviour
    {
        private const int Tiles = 8;            // squares across the height map
        private const float Tile = 64f;         // metres in a square
        private const int Pixels = 512;         // pixels in a square
        private const float High = 420f, Deep = 480f;
        private const int Solid = 1 << 9 | 1 << 12;       // Map, Terrain

        private static Shader snow;
        private static bool looked;
        private static Texture2D noise;

        private Material material;
        private Shader flat;
        private Camera above;
        private RenderTexture top;
        private Mesh screen;
        private readonly Dictionary<Camera, CommandBuffer> cameras = new Dictionary<Camera, CommandBuffer>();
        private readonly HashSet<Camera> turned = new HashSet<Camera>();
        private readonly Dictionary<Vector2Int, float> drawn = new Dictionary<Vector2Int, float>();
        private readonly Vector2Int[] holds = new Vector2Int[Tiles * Tiles];

        /// <summary>How much snow there is, 0 to 1.</summary>
        public float Amount = 1f;

        public static Shader Load()
        {
            if (looked) return snow;
            looked = true;
            using (var s = typeof(SnowCover).Assembly.GetManifestResourceStream("snow.bundle"))
            {
                if (s == null) return null;
                var bytes = new byte[s.Length];
                int at = 0, n;
                while (at < bytes.Length && (n = s.Read(bytes, at, bytes.Length - at)) > 0) at += n;
                var pack = AssetBundle.LoadFromMemory(bytes);
                if (pack == null) return null;
                var all = pack.LoadAllAssets<Shader>();
                if (all.Length > 0 && all[0].isSupported) snow = all[0];
                pack.Unload(false);
            }
            return snow;
        }

        /// <summary>Puts the snow on; null if this computer's graphics can't show it.</summary>
        public static SnowCover Create()
        {
            if (Load() == null || Shader.Find("Unlit/Color") == null) return null;
            var go = new GameObject("WinterSnow") { hideFlags = HideFlags.DontSave };
            return go.AddComponent<SnowCover>();
        }

        private void Awake()
        {
            flat = Shader.Find("Unlit/Color");
            material = new Material(Load()) { hideFlags = HideFlags.DontSave };
            if (noise == null) noise = Noise(256);
            material.SetTexture("_SnowNoise", noise);

            top = new RenderTexture(Tiles * Pixels, Tiles * Pixels, 24, RenderTextureFormat.Depth)
            { name = "WinterTop", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, useMipMap = false };
            top.Create();
            var before = RenderTexture.active;
            Graphics.SetRenderTarget(top);
            GL.Clear(true, false, Color.black);
            RenderTexture.active = before;
            material.SetTexture("_SnowTop", top);

            var eye = new GameObject("WinterAbove") { hideFlags = HideFlags.DontSave };
            eye.transform.SetParent(transform, false);
            eye.transform.rotation = Quaternion.Euler(90, 0, 0);
            above = eye.AddComponent<Camera>();
            above.enabled = false;
            above.orthographic = true;
            above.orthographicSize = Tile / 2;
            above.aspect = 1;
            above.nearClipPlane = 0;
            above.farClipPlane = Deep;
            above.cullingMask = Solid;
            above.clearFlags = CameraClearFlags.Depth;
            above.renderingPath = RenderingPath.Forward;
            above.allowHDR = above.allowMSAA = false;
            above.useOcclusionCulling = false;
            above.depthTextureMode = DepthTextureMode.None;
            above.targetTexture = top;
            above.SetReplacementShader(flat, "");

            screen = new Mesh { name = "WinterScreen", hideFlags = HideFlags.DontSave };
            screen.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 3, 0), new Vector3(3, -1, 0) };
            screen.uv = new[] { Vector2.zero, Vector2.up * 2, Vector2.right * 2 };
            screen.triangles = new[] { 0, 1, 2 };
            screen.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);

            material.SetVector("_SnowMap", new Vector4(1f / (Tiles * Tile), 1f / (Tiles * Pixels), High - Deep, Deep));
            material.SetVector("_SnowRange", new Vector4(Tile * (Tiles / 2 - 1) - 24f, 1f / 24f, Tiles * Pixels, 0));
            for (int i = 0; i < holds.Length; i++) holds[i] = new Vector2Int(int.MinValue, 0);
            Frost();
        }

        private void OnEnable() { Camera.onPreRender += Before; }

        private void OnDisable()
        {
            Camera.onPreRender -= Before;
            foreach (var c in cameras) if (c.Key != null) c.Key.RemoveCommandBuffer(CameraEvent.BeforeLighting, c.Value);
            foreach (var c in cameras) c.Value.Release();
            cameras.Clear();
            foreach (var c in turned) if (c != null) c.renderingPath = RenderingPath.UsePlayerSettings;
            turned.Clear();
        }

        private readonly Dictionary<TerrainData, DetailPrototype[]> grass = new Dictionary<TerrainData, DetailPrototype[]>();

        /// <summary>Grass and wheat stand above the snow; they get hoarfrost by their own colours.</summary>
        private void Frost()
        {
            foreach (var t in FindObjectsOfType<Terrain>(true))
            {
                var data = t.terrainData;
                if (data == null || grass.ContainsKey(data)) continue;
                grass[data] = data.detailPrototypes;
                var white = data.detailPrototypes;
                foreach (var d in white)
                {
                    bool wheat = d.healthyColor.r > d.healthyColor.g;
                    d.healthyColor = wheat ? new Color(0.38f, 0.38f, 0.36f) : new Color(0.25f, 0.36f, 0.45f);
                    d.dryColor = wheat ? new Color(0.46f, 0.48f, 0.51f) : new Color(0.33f, 0.45f, 0.57f);
                }
                data.detailPrototypes = white;
            }
        }

        private void OnDestroy()
        {
            foreach (var g in grass) if (g.Key != null) g.Key.detailPrototypes = g.Value;
            if (top != null) { top.Release(); Destroy(top); }
            Destroy(material);
            Destroy(screen);
        }

        /// <summary>Draws the height map around a place: one square a frame, or all that are missing.</summary>
        public void Look(Vector3 from, bool all = false)
        {
            var middle = new Vector2Int(Mathf.FloorToInt(from.x / Tile), Mathf.FloorToInt(from.z / Tile));
            int around = Tiles / 2 - 1;
            for (int guard = all ? Tiles * Tiles : 1; guard > 0; guard--)
            {
                var best = Vector2Int.zero;
                float want = 0;
                for (int x = -around; x <= around; x++)
                    for (int y = -around; y <= around; y++)
                    {
                        var t = new Vector2Int(middle.x + x, middle.y + y);
                        int far = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                        float w;
                        if (holds[Slot(t)] != t) w = 1000 - far;
                        else
                        {
                            // the game switches houses on as one comes near: look again now and then
                            float age = Time.unscaledTime - drawn[t], due = far == 0 ? 2f : far == 1 ? 4f : far == 2 ? 30f : 60f;
                            w = all || age < due ? 0 : age / due;
                        }
                        if (w > want) { want = w; best = t; }
                    }
                if (want <= 0) return;
                Draw(best);
            }
        }

        private static int Slot(Vector2Int t) { return ((t.x % Tiles + Tiles) % Tiles) + ((t.y % Tiles + Tiles) % Tiles) * Tiles; }

        private void Draw(Vector2Int t)
        {
            int slot = Slot(t);
            above.rect = new Rect((slot % Tiles) / (float)Tiles, (slot / Tiles) / (float)Tiles, 1f / Tiles, 1f / Tiles);
            above.aspect = 1;
            above.transform.position = new Vector3((t.x + 0.5f) * Tile, High, (t.y + 0.5f) * Tile);
            var shadows = QualitySettings.shadows;
            float lod = QualitySettings.lodBias;
            QualitySettings.shadows = ShadowQuality.Disable;
            QualitySettings.lodBias = 100f;
            // From up there the game would draw hills roughly, and their tops would stick out of the map.
            Terrain ground = null;
            float rough = 0;
            foreach (var g in Terrain.activeTerrains)
            {
                Vector3 from = above.transform.position - g.transform.position, size = g.terrainData != null ? g.terrainData.size : Vector3.zero;
                if (from.x >= 0 && from.z >= 0 && from.x < size.x && from.z < size.z) { ground = g; break; }
            }
            if (ground != null) { rough = ground.heightmapPixelError; ground.heightmapPixelError = 0.5f; }
            try { above.Render(); }
            finally
            {
                QualitySettings.shadows = shadows;
                QualitySettings.lodBias = lod;
                if (ground != null) ground.heightmapPixelError = rough;
            }
            drawn.Remove(holds[slot]);
            holds[slot] = t;
            drawn[t] = Time.unscaledTime;
        }

        private readonly Vector2Int[] parts = new Vector2Int[3];

        private void LateUpdate()
        {
            var main = Camera.main;
            if (main == null) return;
            Vector3 at = main.transform.position;
            // The game shows and hides the map by its own squares; what was seen from above is old then.
            var stream = WilhelmStreaming.instance;
            if (stream != null && (Part(0, stream.worldChunks, at) | Part(1, stream.midChunks, at) | Part(2, stream.propChunks, at)))
                for (int i = 0; i < holds.Length; i++)
                    if (drawn.ContainsKey(holds[i])) drawn[holds[i]] = Time.unscaledTime - 1000f;
            Look(at);
        }

        private bool Part(int i, WilhelmChunker chunks, Vector3 at)
        {
            if (chunks == null || chunks.chunksSize <= 0) return false;
            var now = new Vector2Int(Mathf.FloorToInt(at.x / chunks.chunksSize), Mathf.FloorToInt(at.z / chunks.chunksSize));
            if (parts[i] == now) return false;
            parts[i] = now;
            return true;
        }

        private void Before(Camera cam)
        {
            if (cam == above || cam.orthographic || cam.cameraType != CameraType.Game) return;
            if ((cam.cullingMask & Solid) == 0) return;
            if (cam.actualRenderingPath != RenderingPath.DeferredShading)
            {
                // A rifle's scope has a camera of its own, drawn the other way. From the next frame it is like the main one.
                if (cam.renderingPath == RenderingPath.UsePlayerSettings && turned.Add(cam)) cam.renderingPath = RenderingPath.DeferredShading;
                return;
            }
            if (!cameras.ContainsKey(cam))
            {
                var cmd = Commands();
                cam.AddCommandBuffer(CameraEvent.BeforeLighting, cmd);
                cameras[cam] = cmd;
            }
            var view = cam.worldToCameraMatrix;
            view.SetColumn(3, new Vector4(0, 0, 0, 1));
            var back = (GL.GetGPUProjectionMatrix(cam.projectionMatrix, true) * view).inverse;
            material.SetVector("_SnowRay0", back.GetRow(0));
            material.SetVector("_SnowRay1", back.GetRow(1));
            material.SetVector("_SnowRay2", back.GetRow(2));
            material.SetVector("_SnowRay3", back.GetRow(3));
            Vector4 eye = cam.transform.position;
            eye.w = Amount;
            material.SetVector("_SnowEye", eye);
            material.SetVector("_SnowColor", new Vector4(0.40f, 0.47f, 0.58f, 1));
            material.SetVector("_SnowShade", new Vector4(0.25f, 0.33f, 0.45f, 1));
            Color sky = RenderSettings.ambientMode == AmbientMode.Flat ? RenderSettings.ambientLight.linear
                : RenderSettings.ambientMode == AmbientMode.Trilight ? RenderSettings.ambientSkyColor.linear : Probe();
            material.SetVector("_SnowAmbient", sky);
        }

        private static readonly Vector3[] up = { Vector3.up };
        private static readonly Color[] light = new Color[1];
        private static Color Probe() { RenderSettings.ambientProbe.Evaluate(up, light); return light[0]; }

        private CommandBuffer Commands()
        {
            var cmd = new CommandBuffer { name = "Winter snow" };
            int normals = Shader.PropertyToID("_SnowNormals");
            cmd.GetTemporaryRT(normals, -1, -1, 0, FilterMode.Point, RenderTextureFormat.ARGB2101010, RenderTextureReadWrite.Linear);
            cmd.Blit(BuiltinRenderTextureType.GBuffer2, normals);
            cmd.SetRenderTarget(new RenderTargetIdentifier[] { BuiltinRenderTextureType.GBuffer0, BuiltinRenderTextureType.GBuffer1,
                BuiltinRenderTextureType.GBuffer2, BuiltinRenderTextureType.CameraTarget }, BuiltinRenderTextureType.CameraTarget);
            cmd.DrawMesh(screen, Matrix4x4.identity, material, 0, 0);
            cmd.ReleaseTemporaryRT(normals);
            return cmd;
        }

        /// <summary>Tiling noise: x soft clouds, y grains, z and w the slope of the clouds.</summary>
        private static Texture2D Noise(int n)
        {
            var rnd = new System.Random(2027);
            var h = new float[n * n];
            float total = 0;
            for (int cells = 4, k = 0; cells <= 64; cells *= 2, k++)
            {
                float a = Mathf.Pow(0.55f, k);
                total += a;
                var g = new float[cells * cells];
                for (int i = 0; i < g.Length; i++) g[i] = (float)rnd.NextDouble();
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float fx = x * cells / (float)n, fy = y * cells / (float)n;
                        int ix = (int)fx, iy = (int)fy;
                        float tx = Mathf.SmoothStep(0, 1, fx - ix), ty = Mathf.SmoothStep(0, 1, fy - iy);
                        int jx = (ix + 1) % cells, jy = (iy + 1) % cells;
                        h[y * n + x] += a * Mathf.Lerp(Mathf.Lerp(g[iy * cells + ix], g[iy * cells + jx], tx),
                                                       Mathf.Lerp(g[jy * cells + ix], g[jy * cells + jx], tx), ty);
                    }
            }
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float v in h) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float c = (h[y * n + x] - lo) / (hi - lo);
                    float dx = (h[y * n + (x + n - 1) % n] - h[y * n + (x + 1) % n]) / (hi - lo);
                    float dy = (h[((y + n - 1) % n) * n + x] - h[((y + 1) % n) * n + x]) / (hi - lo);
                    px[y * n + x] = new Color32((byte)(c * 255), (byte)rnd.Next(256),
                        (byte)(Mathf.Clamp01(0.5f + dx * 5f) * 255), (byte)(Mathf.Clamp01(0.5f + dy * 5f) * 255));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            { name = "WinterNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
