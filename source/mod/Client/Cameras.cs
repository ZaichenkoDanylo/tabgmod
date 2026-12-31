using TABGInput;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>
    /// How the dead watch: through the eyes of the player, from behind them or flying freely. The game moves its camera with
    /// the player's head, and that stays so. This only puts it elsewhere while a picture is drawn, and back before the next frame.
    /// </summary>
    internal static class Cameras
    {
        internal enum View { Eyes, Behind, Free }

        internal static View Now { get; private set; }
        /// <summary>Someone is watched right now, so the player can choose.</summary>
        internal static bool CanChoose { get; private set; }

        internal const KeyCode Key = KeyCode.C;
        private const float Speed = 12f, FastSpeed = 36f, Reach = 250f, AboveTorso = 0.6f, Thick = 0.25f;

        private static Player _target;
        private static Camera _camera;
        private static float _yaw, _pitch, _distance = 4f, _arrowAt = -10f;
        private static Vector3 _focus, _place;
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        // What the game had, while the camera is elsewhere.
        private static bool _moved;
        private static Vector3 _wasAt;
        private static Quaternion _wasTurned;
        private static float _wasWide;

        internal static void Start()
        {
            Camera.onPreCull += Move;
        }

        /// <summary>Where the free camera is and which way it looks.</summary>
        internal static bool Flying(out Vector3 place, out float yaw)
        {
            place = _place;
            yaw = _yaw;
            return CanChoose && Now == View.Free;
        }

        /// <summary>Puts the camera back where the game had it.</summary>
        internal static void Restore()
        {
            if (!_moved)
                return;
            _moved = false;
            if (_camera == null)
                return;
            _camera.transform.localPosition = _wasAt;
            _camera.transform.localRotation = _wasTurned;
            _camera.fieldOfView = _wasWide;
        }

        internal static void Update()
        {
            Restore();
            Player target = Chests.Try(Watched, null);
            CanChoose = target != null;
            if (target == null)
            {
                Now = View.Eyes;
                _target = null;
                _camera = null;
                return;
            }
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow))
                _arrowAt = Time.unscaledTime;
            // Teammates who are still in the match must not look around for each other.
            if (Now == View.Free && !Watch.Anyone)
                Now = View.Behind;
            Vector3 middle = target.m_torso.transform.position + Vector3.up * AboveTorso;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_target != target)
            {
                bool chosen = _target != null && Time.unscaledTime - _arrowAt < 2f;
                _target = target;
                _focus = middle;
                // Whoever picks another player wants to see them; after a death the free camera stays where it is.
                if (Now == View.Free && (chosen || (_place - middle).magnitude > Reach && ClientPlugin.Map == null))
                    _place = Behind();
            }
            _focus = (_focus - middle).sqrMagnitude > 25f ? middle : Vector3.Lerp(_focus, middle, 1f - Mathf.Exp(-12f * seconds));

            if (Chests.Try(Busy, false))
                return;
            if (Input.GetKeyDown(Key))
                Next();
            if (Now == View.Eyes)
                return;
            Vector2 look = Chests.Try(Mouse, Vector2.zero);
            _yaw = Mathf.Repeat(_yaw + look.x, 360f);
            _pitch = Mathf.Clamp(_pitch - look.y, -85f, 85f);
            if (Now == View.Behind)
                _distance = Mathf.Clamp(_distance - Input.GetAxis("Mouse ScrollWheel") * 5f, 1.5f, 12f);
            else
                Fly(seconds, middle);
        }

        private static void Next()
        {
            if (Now == View.Eyes)
            {
                Vector3 angles = _camera.transform.eulerAngles;
                _yaw = angles.y;
                _pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), -60f, 60f);
                Now = View.Behind;
            }
            else if (Now == View.Behind && Watch.Anyone)
            {
                _place = Behind();
                Now = View.Free;
            }
            else
                Now = View.Eyes;
        }

        private static Quaternion Turned => Quaternion.Euler(_pitch, _yaw, 0f);

        /// <summary>As far behind the player as there is room, so that no wall is in between.</summary>
        private static Vector3 Behind()
        {
            Vector3 back = Turned * Vector3.back;
            float far = _distance;
            int hits = Physics.SphereCastNonAlloc(_focus, Thick, back, Hits, _distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                // Players, weapons and vehicles move; the camera doesn't jump because of them.
                if (Hits[i].rigidbody == null && Hits[i].distance > 0f)
                    far = Mathf.Min(far, Hits[i].distance);
            return _focus + back * far;
        }

        private static void Fly(float seconds, Vector3 middle)
        {
            Vector3 way = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) way.z++;
            if (Input.GetKey(KeyCode.S)) way.z--;
            if (Input.GetKey(KeyCode.D)) way.x++;
            if (Input.GetKey(KeyCode.A)) way.x--;
            way = Turned * way;
            if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.E)) way.y++;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.Q)) way.y--;
            _place += Vector3.ClampMagnitude(way, 1f) * (Input.GetKey(KeyCode.LeftShift) ? FastSpeed : Speed) * seconds;
            if (ClientPlugin.InMatch && ClientPlugin.State.Phase != Phase.Lobby)
            {
                MapMesh map = ClientPlugin.Map;
                Vector3 from = _place - ClientPlugin.Centre;
                Vector2 flat = Vector2.ClampMagnitude(new Vector2(from.x, from.z), (map != null ? map.Spots.Radius : Arena.Radius) + 30f);
                float low = map != null ? map.Spots.Low : -15f, high = map != null ? Mathf.Min(map.Spots.High, 110f) : 70f;
                _place = ClientPlugin.Centre + new Vector3(flat.x, Mathf.Clamp(from.y, low, high + 60f), flat.y);
            }
            else
                // The game sends only what is around the watched player.
                _place = middle + Vector3.ClampMagnitude(_place - middle, Reach);
        }

        private static void Move(Camera drawn)
        {
            if (_moved || Now == View.Eyes || drawn != _camera || _camera == null || _target == null)
                return;
            Transform t = _camera.transform;
            _wasAt = t.localPosition;
            _wasTurned = t.localRotation;
            _wasWide = _camera.fieldOfView;
            _moved = true;
            t.position = Now == View.Free ? _place : Behind();
            t.rotation = Turned;
            // The player may be looking through a scope.
            _camera.fieldOfView = Chests.Try(Width, 75f);
        }

        // Each part of the game in a method of its own, see Chests.Try.

        private static Player Watched()
        {
            var game = Landfall.Network.PhotonServerHandler.instance;
            Player player = Player.spectatingPlayer;
            if (game == null || !game.IsSpectating || game.GameEnded || game.LocalPlayer == null || !game.LocalPlayer.IsDead
                || player == null || player.m_torso == null || player.m_playerCamera == null)
                return null;
            if (_target != player || _camera == null)
                _camera = player.m_playerCamera.GetComponent<Camera>();
            return _camera != null && _camera.isActiveAndEnabled ? player : null;
        }

        private static bool Busy() => TABGChat.inChat || Player.IsInterface() || MenuState.CurrentMenuState == MenuState.TABGMenuState.Escape || MenuState.CurrentMenuState == MenuState.TABGMenuState.Options;

        private static Vector2 Mouse()
        {
            // As fast as the player's own view turns without a scope.
            float speed = 0.7f * Mathf.Pow(90f, 0.8f) / 25f;
            Vector2 aim = PlayerActions.Instance.Aim.Value;
            return new Vector2(aim.x * OptionsHolder.SensitivityX, aim.y * OptionsHolder.SensitivityY) * speed;
        }

        private static float Width() => Mathf.Clamp(OptionsHolder.FOV, 50f, 90f);
    }
}
