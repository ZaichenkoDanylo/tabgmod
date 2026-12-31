using System;
using HarmonyLib;
using Landfall.Network;
using TABGInput;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>The map on the game's own key for it. The game's map shows its island, which is of no use on the arena.</summary>
    internal sealed class MapScreen
    {
        internal static bool Open { get; private set; }

        private const float Height = 0.84f, Middle = 0.505f;
        private static readonly Color ZoneNow = new Color(1f, 0.36f, 0.2f), ZoneNext = Color.white, Gold = new Color(1f, 0.82f, 0.2f);

        private static bool _closing, _wasPressed;
        private Overview _drawn;
        private Texture2D _picture, _arrow;
        private GUIStyle _style;

        internal static void Close()
        {
            if (!Open)
                return;
            Open = false;
            // Only in the next frame, or the Escape that closed the map would open the menu too.
            _closing = true;
        }

        /// <summary>Every frame, in and out of a match.</summary>
        /// <param name="overview">Null while there is no picture of the map yet.</param>
        internal void Update(Overview overview)
        {
            if (_closing)
            {
                _closing = false;
                MapHandler.isMiniMap = false;
            }
            bool pressed = Chests.Try(MapKey, false), now = pressed && !_wasPressed;
            _wasPressed = pressed;
            if (overview == null || !ClientPlugin.InMatch || Chests.Try(Ended, false))
            {
                Close();
                return;
            }
            if (Open && (now && !TABGChat.inChat || Input.GetKeyDown(KeyCode.Escape)))
                Close();
            else if (!Open && now && !Chests.Try(Busy, false))
            {
                Open = true;
                MapHandler.isMiniMap = true;
            }
            if (Open && Input.GetMouseButtonUp(1))
                Mark(overview);
        }

        internal void Draw(Overview overview)
        {
            if (!Open || overview == null || Event.current.type != EventType.Repaint)
                return;
            if (_drawn != overview)
                Load(overview);
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            Rect where = Where();
            float scale = Screen.height / 1080f;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.03f, 0.04f, 0.06f, 0.72f));
            GUI.color = Color.white;
            GUI.DrawTexture(where, _picture);

            MatchState state = ClientPlugin.State;
            if (state.Phase >= Phase.Freeze && state.Phase < Phase.Open)
            {
                if (state.NextRadius < state.Radius - 0.5f)
                    Circle(where, state.NextRadius / overview.Half, 2.5f * scale, ZoneNext);
                Circle(where, state.Radius / overview.Half, 4f * scale, ZoneNow);
            }
            Matrix4x4 before = GUI.matrix;
            Safely(() => DrawPeople(overview, where, scale));
            GUI.matrix = before;
            GUI.color = Color.white;
        }

        /// <summary>Before the arena goes, its picture does.</summary>
        internal void Forget()
        {
            if (_picture != null)
                UnityEngine.Object.Destroy(_picture);
            _picture = null;
            _drawn = null;
        }

        // ------------------------------------------------------------------ what is on it

        private void DrawPeople(Overview overview, Rect where, float scale)
        {
            var chests = ClientPlugin.ChestSpots;
            if (chests != null)
                for (int i = 0; i < chests.Count; i++)
                    if (chests[i].Centre && !Chests.Opened.Contains(i))
                    {
                        Vector2 at = OnScreen(overview, where, ClientPlugin.Centre + new Vector3(chests[i].At.X, 0f, chests[i].At.Z));
                        Square(at, 9f * scale, Color.black);
                        Square(at, 6f * scale, Gold);
                    }

            MarkerHandler marks = MarkerHandler.Instance;
            if (marks != null)
                foreach (Marker mark in marks.markers)
                    if (mark.active)
                    {
                        Vector2 at = OnScreen(overview, where, mark.position);
                        Turned(at, 45f, () =>
                        {
                            Square(at, 17f * scale, Color.black);
                            Square(at, 12f * scale, mark.color);
                        });
                    }

            PhotonServerHandler game = PhotonServerHandler.instance;
            foreach (TABGPlayerClient mate in game.GetTeamMates(false))
                if (mate != null && mate.HasDropped && !mate.IsDead)
                    Person(overview, where, scale, mate.PlayerPosition, mate.PlayerRotation.y, mate.Colour, mate.PlayerName);
            if (game.IsSpectating)
            {
                TABGPlayerClient watched = game.SpectatingPlayer;
                Person(overview, where, scale, watched.PlayerPosition, watched.PlayerRotation.y, watched.Colour, watched.PlayerName);
                if (Cameras.Flying(out Vector3 place, out float yaw))
                    Person(overview, where, scale, place, yaw, Color.white, "Камера");
            }
            else if (Player.localPlayer != null && !game.LocalPlayer.IsDead)
                Person(overview, where, scale, Player.localPlayer.m_torso.transform.position, Player.localPlayer.m_playerCamera.transform.eulerAngles.y, game.LocalPlayer.Colour, null);
        }

        private void Person(Overview overview, Rect where, float scale, Vector3 position, float yaw, Color colour, string name)
        {
            Vector3 from = position - ClientPlugin.Centre;
            // In the lobby everyone is on the game's island.
            if (Mathf.Abs(from.x) > overview.Half * 1.15f || Mathf.Abs(from.z) > overview.Half * 1.15f)
                return;
            Vector2 at = OnScreen(overview, where, position);
            float size = 30f * scale;
            colour.a = 1f;
            Turned(at, yaw, () =>
            {
                GUI.color = colour;
                GUI.DrawTexture(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), Arrow());
            });
            if (string.IsNullOrEmpty(name))
                return;
            GUI.color = Color.white;
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(18 * scale));
            var line = new Rect(at.x - 200f, at.y + size * 0.55f, 400f, 30f * scale);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(line.x + scale, line.y + scale, line.width, line.height), name, _style);
            _style.normal.textColor = colour;
            GUI.Label(line, name, _style);
        }

        /// <summary>The right button sets the player's mark, seen by the team, and takes it away again.</summary>
        private static void Mark(Overview overview) => Safely(() => SetMark(overview));

        private static void SetMark(Overview overview)
        {
            TABGPlayerClient me = PhotonServerHandler.instance.LocalPlayer;
            MarkerHandler marks = MarkerHandler.Instance;
            if (marks == null || me == null || me.IsDead)
                return;
            Rect where = Where();
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            Vector2 from = (mouse - where.center) / (where.height / 2f) * overview.Half;
            if (from.magnitude > overview.Half)
                return;
            Vector3 at = ClientPlugin.Centre + new Vector3(from.x, 0f, -from.y);
            Marker mine = marks.markers[me.PlayerTeamIndex];
            if (mine.active && new Vector2(mine.position.x - at.x, mine.position.z - at.z).magnitude < overview.Half * 0.04f)
            {
                marks.RemoveLocalMarker();
                return;
            }
            if (Physics.Raycast(at + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 400f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                at = hit.point;
            marks.AddMarker(at, Vector3.up);
        }

        private static float _told = -100f;

        /// <summary>A player whose body is just being made anew must not take the map away.</summary>
        private static void Safely(Action what)
        {
            try
            {
                what();
            }
            catch (Exception e)
            {
                if (Time.unscaledTime - _told < 30f)
                    return;
                _told = Time.unscaledTime;
                ClientPlugin.Log.LogWarning("The map on its key: " + e);
            }
        }

        // ------------------------------------------------------------------ drawing

        private static Rect Where()
        {
            float side = Screen.height * Height;
            return new Rect((Screen.width - side) / 2f, Screen.height * Middle - side / 2f, side, side);
        }

        // North is up.
        private static Vector2 OnScreen(Overview overview, Rect where, Vector3 position)
        {
            float metre = where.height / 2f / overview.Half;
            return where.center + new Vector2(position.x - ClientPlugin.Centre.x, ClientPlugin.Centre.z - position.z) * metre;
        }

        private static void Fill(Rect where, Color colour)
        {
            GUI.color = colour;
            GUI.DrawTexture(where, Texture2D.whiteTexture);
        }

        private static void Square(Vector2 at, float size, Color colour) => Fill(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), colour);

        private static void Turned(Vector2 around, float degrees, Action draw)
        {
            Matrix4x4 before = GUI.matrix;
            GUIUtility.RotateAroundPivot(degrees, around);
            draw();
            GUI.matrix = before;
        }

        /// <param name="part">Of half the picture's height.</param>
        private static void Circle(Rect where, float part, float thick, Color colour)
        {
            const int sides = 96;
            float radius = part * where.height / 2f, length = 2f * Mathf.PI * radius / sides + 1f;
            GUI.color = colour;
            Matrix4x4 before = GUI.matrix;
            for (int i = 0; i < sides; i++)
            {
                GUI.matrix = before;
                GUIUtility.RotateAroundPivot(i * 360f / sides, where.center);
                GUI.DrawTexture(new Rect(where.center.x - length / 2f, where.center.y - radius - thick / 2f, length, thick), Texture2D.whiteTexture);
            }
            GUI.matrix = before;
        }

        private void Load(Overview overview)
        {
            Forget();
            _drawn = overview;
            _picture = new Texture2D(Overview.Size, Overview.Size, TextureFormat.RGBA32, true) { name = "Overview", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            // Only the largest of its copies; Unity makes the others.
            var pixels = new Color32[Overview.Size * Overview.Size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(overview.Pixels[i * 4], overview.Pixels[i * 4 + 1], overview.Pixels[i * 4 + 2], overview.Pixels[i * 4 + 3]);
            _picture.SetPixels32(pixels);
            _picture.Apply(true, true);
        }

        /// <summary>Points up; white, with a dark edge.</summary>
        private Texture2D Arrow()
        {
            if (_arrow != null)
                return _arrow;
            const int size = 64;
            _arrow = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Arrow", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Distance into the shape: under both slopes from the tip, over the notch at the bottom.
                    float side = Mathf.Abs(x + 0.5f - size / 2f), up = y + 0.5f;
                    float inside = Mathf.Min((size - 3f - up) * 0.42f - side * 0.91f, (up - 5f) * 0.82f - (size / 2f - side) * 0.35f + 4f);
                    byte light = (byte)(Mathf.Clamp01((inside - 4f) / 1.5f) * 255f);
                    pixels[y * size + x] = new Color32(light, light, light, (byte)(Mathf.Clamp01(inside / 1.5f) * 255f));
                }
            _arrow.SetPixels32(pixels);
            _arrow.Apply(true, true);
            return _arrow;
        }

        // Each part of the game in a method of its own, see Chests.Try.

        private static bool MapKey() => PlayerActions.Instance != null && PlayerActions.Instance.m_OpenMap.IsPressed;
        private static bool Ended() => PhotonServerHandler.instance.GameEnded;
        private static bool Busy() => TABGChat.inChat || Player.IsInterface() || MenuState.CurrentMenuState == MenuState.TABGMenuState.Escape;
    }

    /// <summary>The game's own map stays closed while this mod shows its own.</summary>
    [CanDoWithout("The map on its key")]
    [HarmonyPatch(typeof(MapHandler), "Update")]
    internal static class NoIsland
    {
        private static bool Prefix(GameObject ___images)
        {
            if (!ClientPlugin.InMatch)
                return true;
            if (___images != null && ___images.activeSelf)
            {
                ___images.SetActive(false);
                if (!MapScreen.Open)
                    MapHandler.isMiniMap = false;
            }
            return false;
        }
    }

    /// <summary>The game counts the teams that are left. One that was beaten and comes back is a team again.</summary>
    [CanDoWithout("Counting teams that come back")]
    [HarmonyPatch(typeof(PhotonServerHandler), "RespawnClient")]
    internal static class TeamIsBack
    {
        private static readonly System.Reflection.MethodInfo AddTeam = AccessTools.Method(typeof(PhotonServerHandler), "AddTeam", new[] { typeof(TABGPlayerClient) });

        private static void Postfix(PhotonServerHandler __instance, byte newIndex)
        {
            TABGPlayerClient player = __instance.GetPlayer(newIndex);
            if (AddTeam != null && player != null && __instance.GetPlayersInTeam(player.GroupIndex) == null)
                AddTeam.Invoke(__instance, new object[] { player });
        }
    }
}
