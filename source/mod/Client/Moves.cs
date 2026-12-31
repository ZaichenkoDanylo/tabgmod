using HarmonyLib;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>Ladders, which TABG doesn't have: walk into one to climb it, stand still to slide down slowly.</summary>
    internal sealed class Climbing
    {
        private const float Up = 3.4f, Down = -2f;

        private Player _player;
        private Hip _hip;
        private InputHandler _input;
        private RigidbodyHolder _body;
        private StandingDataHandler _standing;
        private PlayerDeath _death;

        internal void FixedUpdate(MapMesh map, Vector3 centre)
        {
            Player player = Player.localPlayer;
            if (player == null)
                return;
            if (player != _player)
            {
                _player = player;
                _hip = player.GetComponentInChildren<Hip>();
                _input = player.GetComponent<InputHandler>();
                _body = player.GetComponent<RigidbodyHolder>();
                _standing = player.GetComponent<StandingDataHandler>();
                _death = player.GetComponent<PlayerDeath>();
            }
            if (_hip == null || _input == null || _body == null || _standing == null || _death != null && _death.dead)
                return;
            Vector3 at = _hip.transform.position - centre;
            if (!map.LadderAt(at.x, at.y, at.z, out Ladder ladder))
                return;
            Vector3 wish = _input.inputMovementDirection;
            wish.y = 0f;
            bool climbs = wish.sqrMagnitude > 0.01f && Vector3.Dot(wish.normalized, new Vector3(ladder.WallX, 0f, ladder.WallZ)) > 0.4f;
            if (!climbs && _standing.isGrounded)
                return;
            float least = climbs ? Up : Down;
            foreach (Rigidbody part in _body.AllRigs)
                if (part != null && part.velocity.y < least)
                    part.velocity = new Vector3(part.velocity.x, least, part.velocity.z);
            // Hanging on a ladder isn't falling.
            _standing.sinceGrounded = Mathf.Min(_standing.sinceGrounded, 0.2f);
        }
    }

    /// <summary>The game swims in one sea; the map has a lake and rivers high above it.</summary>
    [CanDoWithout("Swimming on the map")]
    [HarmonyPatch(typeof(MapSettings), nameof(MapSettings.GetCurrentWaterHeight), typeof(Vector3))]
    internal static class SwimInTheMap
    {
        private static void Postfix(Vector3 pos, ref float __result)
        {
            MapMesh map = ClientPlugin.Map;
            if (map == null)
                return;
            Vector3 at = pos - ClientPlugin.Centre;
            if (map.WaterAt(at.x, at.y, at.z, out float surface))
                __result = ClientPlugin.Centre.y + surface;
        }
    }
}
