using System;
using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HungerGames.Tablet
{
    /// <summary>
    /// Shows revealed players: their body in red through walls when they are near, a mark with name and distance from
    /// anywhere, and a dot on the map. The server sends the place, because a player's game doesn't know those far away.
    /// </summary>
    internal static class Marks
    {
        private static readonly Color Red = new Color(1f, 0.22f, 0.16f);

        private sealed class Mark
        {
            internal string Name;
            internal bool Self;
            internal Vector3 Heard, Shown;
            internal float Until, HeardAt;
            internal GameObject Body;
            internal readonly List<GameObject> Glow = new List<GameObject>();
            internal Transform Dot;
        }

        private static readonly Dictionary<byte, Mark> All = new Dictionary<byte, Mark>();
        private static Material _through;
        private static Texture2D _diamond;
        private static MapHandler _map;
        private static bool _noMap;

        internal static void Clear()
        {
            foreach (Mark mark in All.Values)
                Remove(mark);
            All.Clear();
        }

        private static void Remove(Mark mark)
        {
            foreach (GameObject glow in mark.Glow)
                if (glow != null)
                    UnityEngine.Object.Destroy(glow);
            mark.Glow.Clear();
            if (mark.Dot != null)
                UnityEngine.Object.Destroy(mark.Dot.gameObject);
        }

        internal static void Seen(PhotonServerHandler game, Message m)
        {
            var at = new Vector3(m.X, m.Y, m.Z);
            if (!All.TryGetValue(m.First, out Mark mark))
                All[m.First] = mark = new Mark { Shown = at };
            mark.Name = m.Name;
            mark.Self = game.LocalPlayer != null && game.LocalPlayer.PlayerIndex == m.First;
            mark.Heard = at;
            mark.HeardAt = Time.unscaledTime;
            mark.Until = Time.unscaledTime + m.Seconds;
        }

        internal static void Update()
        {
            if (All.Count == 0)
                return;
            PhotonServerHandler game = PhotonServerHandler.instance;
            // Nothing heard for a while: the player died, left, or the match is over.
            foreach (byte gone in All.Where(a => game == null || Time.unscaledTime > a.Value.Until || Time.unscaledTime - a.Value.HeardAt > 1.5f).Select(a => a.Key).ToList())
            {
                Remove(All[gone]);
                All.Remove(gone);
            }
            foreach (KeyValuePair<byte, Mark> a in All)
            {
                Mark mark = a.Value;
                if (mark.Self)
                    continue;
                NetworkPlayer body = game.GetPlayer(a.Key)?.NetworkPlayerHandler;
                if (body != null && body.m_Hip != null)
                    mark.Shown = body.m_Hip.position;
                else
                    mark.Shown = Vector3.Distance(mark.Shown, mark.Heard) > 25f ? mark.Heard : Vector3.Lerp(mark.Shown, mark.Heard, 8f * Time.deltaTime);
                if (body != null && mark.Body != body.gameObject)
                {
                    foreach (GameObject glow in mark.Glow)
                        if (glow != null)
                            UnityEngine.Object.Destroy(glow);
                    mark.Glow.Clear();
                    mark.Body = body.gameObject;
                    Light(mark);
                }
                OnMap(mark);
            }
        }

        // ------------------------------------------------------------------ through walls

        /// <summary>A second, red copy of all that is drawn of the player, which nothing hides.</summary>
        private static void Light(Mark mark)
        {
            if (_through == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null)
                    return;
                _through = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 4000, color = new Color(1f, 0.15f, 0.1f, 0.45f) };
                _through.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _through.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _through.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
                _through.SetInt("_ZWrite", 0);
                _through.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            foreach (Renderer drawn in mark.Body.GetComponentsInChildren<Renderer>())
            {
                if (!drawn.enabled || !(drawn is SkinnedMeshRenderer || drawn is MeshRenderer))
                    continue;
                var glow = new GameObject("TabletGlow") { layer = drawn.gameObject.layer };
                glow.transform.SetParent(drawn.transform, false);
                Material[] red = Enumerable.Repeat(_through, Mathf.Max(1, drawn.sharedMaterials.Length)).ToArray();
                if (drawn is SkinnedMeshRenderer skin)
                {
                    var copy = glow.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh = skin.sharedMesh;
                    copy.bones = skin.bones;
                    copy.rootBone = skin.rootBone;
                    copy.localBounds = skin.localBounds;
                    copy.sharedMaterials = red;
                }
                else
                {
                    var filter = drawn.GetComponent<MeshFilter>();
                    if (filter != null)
                    {
                        glow.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                        glow.AddComponent<MeshRenderer>().sharedMaterials = red;
                    }
                }
                mark.Glow.Add(glow);
            }
        }

        // ------------------------------------------------------------------ on the map

        private static void OnMap(Mark mark)
        {
            if (_noMap)
                return;
            try
            {
                if (_map == null)
                    _map = UnityEngine.Object.FindObjectOfType<MapHandler>();
                if (_map == null)
                    return;
                if (mark.Dot == null)
                {
                    mark.Dot = UnityEngine.Object.Instantiate(_map.playerBalls[0].gameObject, _map.playerBalls[0].parent).transform;
                    mark.Dot.gameObject.SetActive(true);
                    foreach (Image image in mark.Dot.GetComponentsInChildren<Image>(true))
                        image.color = Red;
                    foreach (TextMeshProUGUI text in mark.Dot.GetComponentsInChildren<TextMeshProUGUI>(true))
                    {
                        text.text = mark.Name;
                        text.color = Red;
                    }
                }
                mark.Dot.localPosition = new Vector3(mark.Shown.x, mark.Shown.z, 0f) * (_map.mapScale * _map.mapRescale);
            }
            catch (Exception e)
            {
                _noMap = true;
                Plugin.Log.LogWarning("Revealed players aren't shown on the map: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ on the screen

        internal static void Draw()
        {
            if (All.Count == 0 || Event.current.type != EventType.Repaint)
                return;
            float scale = Screen.height / 1080f;
            Camera camera = Eye();
            foreach (Mark mark in All.Values)
            {
                if (mark.Self)
                {
                    Pen.Text("Тебе бачать усі: " + Mathf.CeilToInt(mark.Until - Time.unscaledTime) + " с", 0.24f, 26, Red);
                    continue;
                }
                if (camera == null)
                    continue;
                Vector3 seen = camera.WorldToViewportPoint(mark.Shown + Vector3.up * 1.4f);
                // Behind one's back the picture is mirrored; the mark then waits at the lower edge.
                if (seen.z < 0f)
                    seen = new Vector3(1f - seen.x, 0f, 1f);
                var at = new Vector2(Mathf.Clamp(seen.x, 0.04f, 0.96f) * Screen.width, (1f - Mathf.Clamp(seen.y, 0.10f, 0.92f)) * Screen.height);
                float size = 26f * scale;
                Color before = GUI.color;
                GUI.color = Red;
                GUI.DrawTexture(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), Diamond());
                GUI.color = before;
                Pen.Text(mark.Name + ", " + Mathf.RoundToInt(Vector3.Distance(camera.transform.position, mark.Shown)) + " м", at + Vector2.down * (30f * scale), 20, Red);
            }
        }

        internal static Camera Eye()
        {
            Player player = Player.localPlayer;
            Camera own = player != null && player.m_playerCamera != null ? player.m_playerCamera.GetComponent<Camera>() : null;
            return own != null && own.isActiveAndEnabled ? own : Camera.main;
        }

        private static Texture2D Diamond()
        {
            if (_diamond != null)
                return _diamond;
            const int Size = 32;
            _diamond = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    _diamond.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Size / 2f - Mathf.Abs(x + 0.5f - Size / 2f) - Mathf.Abs(y + 0.5f - Size / 2f))));
            _diamond.Apply();
            return _diamond;
        }
    }
}
