using System.Collections.Generic;
using Landfall.Network;
using TABGInput;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>Opens and closes the lid as the server says.</summary>
    internal sealed class MapChest : MonoBehaviour
    {
        internal int Index;
        internal Transform Lid;
        private float _angle;

        private void Update()
        {
            float wanted = Chests.Opened.Contains(Index) ? 100f : 0f;
            if (_angle == wanted)
                return;
            _angle = Mathf.MoveTowards(_angle, wanted, 260f * Time.deltaTime);
            Lid.localRotation = Quaternion.Euler(-_angle, 0f, 0f);
        }
    }

    internal static class Chests
    {
        /// <summary>Those that are open now, as the server reported.</summary>
        internal static readonly HashSet<int> Opened = new HashSet<int>();
        /// <summary>The chest the player looks at from close by, or -1.</summary>
        internal static int LookedAt = -1;

        private const float Reach = 3.6f;
        private static bool _wasPressed, _told;
        private static float _asked = -10f;

        /// <summary>
        /// Every frame. The game has its own search for things to use, but it may pass over what a mod adds, so this one
        /// needs nothing of the game but its camera and its key.
        /// </summary>
        internal static void Look(List<ChestSpot> chests, Vector3 centre)
        {
            LookedAt = -1;
            bool pressed = Try(GameKey, false) || Try(PlainKey, false), now = pressed && !_wasPressed;
            _wasPressed = pressed;
            Player player = Player.localPlayer;
            if (chests == null || player == null || ClientPlugin.State.Phase < Phase.Grace || Try(Busy, false))
                return;
            Camera camera = Try(GameCamera, null);
            if (camera == null)
                camera = Camera.main;
            if (camera == null)
                return;
            Vector3 eye = camera.transform.position, ahead = camera.transform.forward;
            float best = 0.9f;
            if (!_told)
            {
                _told = true;
                ClientPlugin.Log.LogInfo("Looking for chests from " + camera.name + ", " + chests.Count + " on the map, key " + KeyName() + ".");
            }
            for (int i = 0; i < chests.Count; i++)
            {
                Vector3 to = centre + new Vector3(chests[i].At.X, chests[i].At.Y + 0.45f, chests[i].At.Z) - eye;
                if (to.sqrMagnitude > Reach * Reach || Opened.Contains(i))
                    continue;
                float along = Vector3.Dot(to, ahead), aside = (to - ahead * along).magnitude;
                if (along < 0f || aside >= best)
                    continue;
                // Not through a wall or a floor. The chest itself is solid too, so stop short of it.
                float free = to.magnitude - 0.85f;
                if (free > 0f && Physics.Raycast(eye, to, free, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                    continue;
                best = aside;
                LookedAt = i;
            }
            if (!now || LookedAt < 0 || Time.unscaledTime - _asked < 0.3f)
                return;
            _asked = Time.unscaledTime;
            ClientPlugin.Log.LogInfo("Opening chest " + LookedAt + ".");
            ServerConnector.Instance.SendMessageToServer((EventCode)Protocol.EventCode, Protocol.WriteOpen(LookedAt), true);
        }

        private const float P = 1f / 16f;

        // The client's game code was never seen, only the server's. If a part of it is missing here, the rest still has to
        // work, so each of these stands in a method of its own.
        private static readonly HashSet<string> _failed = new HashSet<string>();

        internal static T Try<T>(System.Func<T> ask, T otherwise)
        {
            if (_failed.Contains(ask.Method.Name))
                return otherwise;
            try
            {
                return ask();
            }
            catch (System.Exception e)
            {
                _failed.Add(ask.Method.Name);
                ClientPlugin.Log.LogWarning("The mod does without " + ask.Method.Name + ": " + e.Message);
                return otherwise;
            }
        }

        private static bool GameKey() => PlayerActions.Instance != null && PlayerActions.Instance.m_Interact.IsPressed;
        private static bool PlainKey() => Input.GetKey(KeyCode.F);
        private static bool Busy()
        {
            PlayerDeath death = Player.localPlayer.GetComponent<PlayerDeath>();
            return TABGChat.inChat || death != null && death.dead;
        }
        private static Camera GameCamera() => Player.localPlayer.m_playerCamera != null ? Player.localPlayer.m_playerCamera.GetComponent<Camera>() : null;

        /// <summary>The player's key for using things, for the hint.</summary>
        internal static string KeyName() => Try(GameKeyName, "F");
        private static string GameKeyName() => PlayerActions.GetCurrentBinds(PlayerActions.Instance.m_Interact);

        internal static void Build(List<ChestSpot> spots, Transform parent, Material material, List<Object> made)
        {
            // Local axes: the front is +z, the hinge at the back of the lid.
            Mesh body = Box(new Vector3(-7, 0, -7) * P, new Vector3(7, 9.5f, 7) * P, Vector3.zero, true);
            Mesh lid = Box(new Vector3(-7, 9.5f, -7) * P, new Vector3(7, 14, 7) * P, new Vector3(0, 9.5f, -7) * P, false);
            made.Add(body); made.Add(lid);
            int layer = LayerMask.NameToLayer("Map");
            for (int i = 0; i < spots.Count; i++)
            {
                ChestSpot spot = spots[i];
                var thing = new GameObject("Chest") { layer = layer < 0 ? 0 : layer };
                thing.transform.SetParent(parent, false);
                thing.transform.localPosition = new Vector3(spot.At.X, spot.At.Y, spot.At.Z);
                thing.transform.localRotation = Quaternion.Euler(0f, new[] { 90f, 270f, 180f, 0f }[spot.Facing], 0f);
                thing.AddComponent<MeshFilter>().sharedMesh = body;
                thing.AddComponent<MeshRenderer>().sharedMaterial = material;
                var top = new GameObject("Lid") { layer = thing.layer };
                top.transform.SetParent(thing.transform, false);
                top.transform.localPosition = new Vector3(0, 9.5f, -7) * P;
                top.AddComponent<MeshFilter>().sharedMesh = lid;
                top.AddComponent<MeshRenderer>().sharedMaterial = material;
                var chest = thing.AddComponent<MapChest>();
                chest.Index = i;
                chest.Lid = top.transform;
            }
        }

        /// <summary>A box whose sides show the part of the sheet that is at their height in the closed chest.</summary>
        private static Mesh Box(Vector3 a, Vector3 b, Vector3 origin, bool openTop)
        {
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            // Parts of the sheet: 0 front, 1 side, 2 top, 3 inside.
            void Face(Vector3 normal, Vector3 right, Vector3 up, int part)
            {
                Vector3 middle = (a + b) / 2, half = (b - a) / 2;
                Vector3 centre = middle + Vector3.Scale(normal, half), r = Vector3.Scale(right, half), u = Vector3.Scale(up, half);
                int first = corners.Count;
                foreach (Vector2 k in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
                {
                    Vector3 c = centre + r * k.x + u * k.y;
                    corners.Add(c - origin);
                    normals.Add(normal);
                    float x = 0.5f + Vector3.Dot(c, right), y = Mathf.Abs(normal.y) > 0.5f ? 0.5f + Vector3.Dot(c, up) : c.y;
                    // Keep off the edges, where the neighbouring part would show.
                    x = Mathf.Clamp(x, 0.02f, 0.98f); y = Mathf.Clamp(y, 0.02f, 0.98f);
                    uv.Add(new Vector2((part % 2 + x) / 2, (part / 2 + y) / 2));
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            // Seen from outside, right is what Unity's clockwise front needs.
            Face(Vector3.forward, Vector3.left, Vector3.up, 0);
            Face(Vector3.back, Vector3.right, Vector3.up, 1);
            Face(Vector3.right, Vector3.forward, Vector3.up, 1);
            Face(Vector3.left, Vector3.back, Vector3.up, 1);
            Face(Vector3.up, Vector3.right, Vector3.forward, openTop ? 3 : 2);
            Face(Vector3.down, Vector3.right, Vector3.back, 3);
            var mesh = new Mesh { name = "Chest" };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
