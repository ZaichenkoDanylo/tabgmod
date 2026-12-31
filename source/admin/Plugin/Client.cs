using System.Collections.Generic;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Admin
{
    /// <summary>In a player's game: asks the server for the panel, and shows and does what the server says.</summary>
    internal static class Client
    {
        private const float Patience = 5f, StampReach = 60f, AboveHip = 1.35f;
        private static readonly Color Red = new Color(1f, 0.25f, 0.18f);

        private static float _knocked = -10f, _refreshed, _newsUntil, _bigUntil;
        private static string _news, _big, _stamp = "";
        private static byte[] _stamped = new byte[0];

        internal static void Clear()
        {
            Panel.Close();
            _knocked = -10f;
            _news = _big = null;
            _stamp = "";
            _stamped = new byte[0];
        }

        internal static void Send(Message m) => ServerConnector.Instance.SendMessageToServer((EventCode)Message.EventCode, m.Write(), true);

        private static void Tell(string text, float seconds)
        {
            _news = text;
            _newsUntil = Time.unscaledTime + seconds;
        }

        internal static void Hear(byte[] data)
        {
            Message m = Message.Read(data);
            if (m == null)
                return;
            PhotonServerHandler game = PhotonServerHandler.instance;
            bool asked = Time.unscaledTime - _knocked < Patience;
            switch (m.What)
            {
                case Message.Kind.Question:
                    if (!asked)
                        break;
                    byte[] key = Key.Read(Key.DefaultPath);
                    if (key != null && m.Bytes.Length == Key.Length)
                        Send(new Message { What = Message.Kind.Answer, Bytes = Key.Answer(key, m.Bytes) });
                    else
                        Tell("Адмінська панель лише для власника сервера", 4f);
                    break;
                case Message.Kind.List:
                    if (Panel.Open || asked)
                        Panel.Show(m);
                    _knocked = -10f;
                    break;
                case Message.Kind.Result:
                    Panel.Say(Texts.Why((Refusal)m.Number), m.Number == (byte)Refusal.None);
                    break;
                case Message.Kind.News:
                    var what = (Punishment)m.Number;
                    bool mine = IsMe(game, m.First);
                    // The tablet's own messages tell the victim of the curse and count down the jar.
                    if (mine && (what == Punishment.Warn || what == Punishment.Kick || what == Punishment.Ban))
                    {
                        _big = Texts.News(what, m.Name, m.Text, m.Extra, m.Off, true);
                        _bigUntil = Time.unscaledTime + 7f;
                    }
                    else
                        Tell(Texts.News(what, m.Name, m.Text, m.Extra, m.Off, mine), 5f);
                    break;
                case Message.Kind.Stamps:
                    _stamped = m.Bytes;
                    _stamp = m.Text;
                    break;
                case Message.Kind.Slap:
                    Slap(m.Amount);
                    break;
                case Message.Kind.Silence:
                    Tell("Адмін забрав у тебе чат", 3f);
                    break;
            }
        }

        private static bool IsMe(PhotonServerHandler game, byte player) => game != null && game.LocalPlayer != null && game.LocalPlayer.PlayerIndex == player;

        /// <summary>Sideways and a little up, off the feet.</summary>
        private static void Slap(float damage)
        {
            Player player = Player.localPlayer;
            if (player == null || player.m_playerDeath == null || player.m_playerDeath.dead || player.m_playerDeath.isDown)
                return;
            if (player.m_sitting != null && player.m_sitting.isSeated)
                player.m_sitting.GetOut(null);
            Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            player.GetComponent<RagdollHandler>()?.Fall(2f);
            foreach (Rigidbody rig in player.GetComponent<RigidbodyHolder>().AllRigs)
                if (rig != null && !rig.isKinematic)
                    rig.velocity += way * 9f + Vector3.up * 5f;
            if (damage > 0f && player.m_hip != null)
                player.m_playerDeath.TakeDamage(way * damage, player.m_hip.transform.position, dealSelfDamage: true, netOwner: new InternalNetworkOwner(PhotonServerHandler.instance.LocalPlayer.PlayerIndex), lethal: false);
        }

        // ------------------------------------------------------------------ every frame

        internal static void Update()
        {
            if (PhotonServerHandler.instance == null || !PhotonServerConnector.IsNetworkMatch)
            {
                Panel.Close();
                return;
            }
            float now = Time.unscaledTime;
            if (Input.GetKeyDown(Plugin.PanelKey.Value) && !TABGChat.inChat)
            {
                if (Panel.Open)
                    Panel.Close();
                else if (now - _knocked > 0.5f)
                {
                    _knocked = now;
                    Send(new Message { What = Message.Kind.Knock });
                }
            }
            if (Panel.Open && now - _refreshed > 2f)
            {
                _refreshed = now;
                Send(new Message { What = Message.Kind.Knock });
            }
        }

        internal static void Draw()
        {
            if (Event.current.type == EventType.Repaint)
            {
                Brands();
                if (_big != null && Time.unscaledTime < _bigUntil)
                    Pen.Text(_big, 0.36f, 46, Red);
                if (_news != null && Time.unscaledTime < _newsUntil)
                    Pen.Text(_news, 0.23f, 28, Color.white);
            }
            Panel.Draw();
        }

        private static void Brands()
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (_stamped.Length == 0 || _stamp.Length == 0 || game == null)
                return;
            Camera eye = Eye();
            foreach (byte index in _stamped)
            {
                if (IsMe(game, index))
                {
                    Pen.Text("На тобі клеймо: " + _stamp, 0.955f, 20, Red);
                    continue;
                }
                NetworkPlayer body = game.GetPlayer(index)?.NetworkPlayerHandler;
                if (eye == null || body == null || body.m_Hip == null)
                    continue;
                Vector3 at = body.m_Hip.position + Vector3.up * AboveHip, from = eye.transform.position;
                Vector3 seen = eye.WorldToScreenPoint(at);
                float far = Vector3.Distance(from, at);
                // Not through walls: it is a mockery, not a way to find them.
                if (seen.z <= 0f || far > StampReach || Physics.Linecast(from, at, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                    continue;
                // The picture may be drawn smaller than the screen.
                Pen.Text(_stamp, new Vector2(seen.x / eye.pixelWidth * Screen.width, (1f - seen.y / eye.pixelHeight) * Screen.height), Mathf.RoundToInt(Mathf.Lerp(34f, 16f, far / StampReach)), Red);
            }
        }

        private static Camera Eye()
        {
            Player player = Player.localPlayer;
            Camera own = player != null && player.m_playerCamera != null ? player.m_playerCamera.GetComponent<Camera>() : null;
            return own != null && own.isActiveAndEnabled ? own : Camera.main;
        }
    }
}
