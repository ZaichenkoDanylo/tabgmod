using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>
    /// The helicopter's rockets in a player's game. Whoever fired one says where it is and what it meets; the server counts them
    /// and says how much they hurt; every game hurts its own player.
    /// </summary>
    internal static class Shots
    {
        private const KeyCode RocketKey = KeyCode.Q, MissileKey = KeyCode.R;

        private sealed class Shot
        {
            internal byte Number;
            internal bool Guided, Mine, Over;
            internal Vehicle From;
            internal Transform Body, Fire;
            internal Vector3 At, Way, HeardAt, HeardWay;
            internal float Age, NextPuff, NextWord, HeardTime = -1f;
            internal FMOD.Channel? Sound;
        }

        private static readonly List<Shot> All = new List<Shot>();
        private static float _nextFire;
        // The camera flies with the missile, and stays a moment where it burst.
        private static Vector3 _seen;
        private static float _seenUntil;

        internal static void Clear()
        {
            foreach (Shot shot in All)
                Remove(shot);
            All.Clear();
            _seenUntil = 0f;
        }

        private static void Remove(Shot shot)
        {
            Noises.Stop(ref shot.Sound);
            if (shot.Body != null)
                Object.Destroy(shot.Body.gameObject);
            shot.Body = null;
        }

        /// <summary>The missile that this player steers from this helicopter now.</summary>
        private static Shot Steered(Vehicle of) => of == null ? null : All.Find(s => s.Guided && s.Mine && !s.Over && s.From == of);

        /// <summary>While the pilot steers a missile, the helicopter hangs still.</summary>
        internal static bool Steers(Vehicle of) => Steered(of) != null;

        /// <summary>How much of its fuel the steered missile still has, 0 to 1.</summary>
        internal static float Left(Vehicle of)
        {
            Shot shot = Steered(of);
            return shot == null ? 0f : 1f - Mathf.Clamp01(shot.Age / Rules.MissileSeconds);
        }

        /// <summary>What the pilot's camera should look at instead of the helicopter.</summary>
        internal static bool Eye(Vehicle of, out Vector3 at)
        {
            Shot shot = Steered(of);
            if (shot != null)
            {
                _seen = shot.At;
                _seenUntil = Time.time + 0.8f;
            }
            at = _seen;
            return Time.time < _seenUntil;
        }

        // ------------------------------------------------------------------ firing

        internal static void Update(Vehicle sat)
        {
            Player me = Player.localPlayer;
            if (sat != null && !sat.Gone && sat.What == What.Helicopter && sat.Drives(me) && !TABGChat.inChat)
                Keys(sat);
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Shot shot = All[i];
                Move(shot, Time.deltaTime);
                // Others wait a moment for the word of where it burst.
                if (shot.Age <= (shot.Guided ? Rules.MissileSeconds : Rules.RocketSeconds) + 2f)
                    continue;
                Remove(shot);
                All.RemoveAt(i);
            }
        }

        private static void Keys(Vehicle sat)
        {
            Shot steered = Steered(sat);
            if (steered != null)
            {
                if (Input.GetKeyDown(MissileKey))
                    Burst(steered, steered.At);
                return;
            }
            if (Time.time < _nextFire)
                return;
            bool guided = Input.GetKeyDown(MissileKey);
            if (!guided && !Input.GetKeyDown(RocketKey) || (guided ? sat.Missiles : sat.Rockets) <= 0)
                return;
            _nextFire = Time.time + (guided ? 1f : 0.25f);
            Vector3 at = sat.Muzzle(guided);
            Chase.Aim(sat, out Vector3 from, out Vector3 look);
            Vector3 way = Allowed(sat, (Target(sat, from, look) - at).normalized);
            Client.Send(Word(Message.Kind.Fires, 0, guided, sat.Number, at, way), true);
        }

        /// <summary>What lies under the crosshair.</summary>
        private static Vector3 Target(Vehicle sat, Vector3 from, Vector3 look) =>
            Meets(sat, from + look * 4f, look, 350f, 0.05f, out Vector3 met) ? met : from + look * 350f;

        /// <summary>The tubes look ahead: it can't fire backwards.</summary>
        private static Vector3 Allowed(Vehicle sat, Vector3 way) => Vector3.RotateTowards(sat.Ahead, way, Rules.AimDegrees * Mathf.Deg2Rad, 0f).normalized;

        internal static bool CanAim(Vehicle sat)
        {
            Chase.Aim(sat, out Vector3 _, out Vector3 look);
            return Vector3.Angle(sat.Ahead, look) <= Rules.AimDegrees;
        }

        private static Message Word(Message.Kind kind, byte shot, bool guided, int car, Vector3 at, Vector3 way)
        {
            Vector3 turn = Quaternion.LookRotation(way).eulerAngles;
            return new Message { Type = kind, Shot = shot, Guided = guided, Pitch = turn.x, Things = new[] { new Thing { Car = car, What = What.Helicopter, X = at.x, Y = at.y, Z = at.z, Turn = turn.y } } };
        }

        // ------------------------------------------------------------------ what the server says

        internal static void Hear(Message m, Vector3 at, Vehicle from)
        {
            Vector3 way = Quaternion.Euler(m.Pitch, m.Things[0].Turn, 0f) * Vector3.forward;
            Shot shot = All.Find(s => s.Number == m.Shot);
            PhotonServerHandler game = PhotonServerHandler.instance;
            bool mine = game != null && game.LocalPlayer != null && game.LocalPlayer.PlayerIndex == m.Number;
            switch (m.Type)
            {
                case Message.Kind.Flies:
                    if (shot != null)
                    {
                        Remove(shot);
                        All.Remove(shot);
                    }
                    shot = new Shot { Number = m.Shot, Guided = m.Guided, From = from, Mine = mine, At = at, Way = way };
                    shot.Body = m.Guided ? Look.Build("Missile", SmallModels.Missile, null) : Look.Build("SmallRocket", SmallModels.SmallRocket, null);
                    shot.Fire = Look.Build("Fire", SmallModels.Fire, shot.Body, new Vector3(0f, 0f, m.Guided ? -0.72f : -0.36f));
                    shot.Fire.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    shot.Fire.localScale = m.Guided ? new Vector3(0.45f, 1.1f, 0.45f) : new Vector3(0.3f, 0.8f, 0.3f);
                    shot.Body.SetPositionAndRotation(at, Quaternion.LookRotation(way));
                    Noises.Whoosh(at, m.Guided ? 0.75f : Random.Range(0.95f, 1.15f));
                    if (m.Guided)
                        shot.Sound = Noises.Fire(at);
                    All.Add(shot);
                    break;
                case Message.Kind.Guides:
                    if (shot == null || shot.Mine)
                        break;
                    shot.HeardAt = at;
                    shot.HeardWay = way;
                    shot.HeardTime = Time.time;
                    break;
                case Message.Kind.Bursts:
                    if (shot != null)
                    {
                        Remove(shot);
                        All.Remove(shot);
                    }
                    Flash.Show(at, m.Guided ? 4.5f : 3f, new Color(1f, 0.6f, 0.2f, 0.85f));
                    Noises.Pop(at, m.Guided ? 1.15f : 1.5f);
                    for (int i = 0; i < 3; i++)
                        Falling.Smoke(at + Random.insideUnitSphere, 0.8f, false);
                    float wide = m.Guided ? Rules.MissileRadius : Rules.RocketRadius;
                    Client.HurtMe(at, Rules.Burst(m.Seconds, wide, Client.Far(at)), m.Number, true);
                    if (!mine)
                        break;
                    // Vehicles have no game of their own to do it.
                    foreach (Vehicle near in Vehicle.Everyone.Where(v => !v.Gone))
                    {
                        float cost = Rules.Burst(m.Seconds * Rules.OnHulls, wide, near.Far(at));
                        if (cost > 0f)
                            Client.Hit(near, cost, Message.Blow.Explosion);
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ flying

        private static void Move(Shot shot, float dt)
        {
            shot.Age += dt;
            if (shot.Over || shot.Body == null)
                return;
            if (shot.Guided && shot.Mine && shot.From != null && !shot.From.Gone && shot.From.Drives(Player.localPlayer) && Chase.Looks(out Vector3 look))
                shot.Way = Vector3.RotateTowards(shot.Way, look, Rules.MissileTurn * Mathf.Deg2Rad * dt, 0f).normalized;
            else if (shot.Guided && !shot.Mine && shot.HeardTime > 0f)
                shot.Way = Vector3.Slerp(shot.Way, shot.HeardWay, 1f - Mathf.Exp(-12f * dt)).normalized;
            float speed = shot.Guided ? Rules.MissileSpeed : Rules.RocketSpeed;
            if (shot.Mine)
            {
                if (Meets(shot.From, shot.At, shot.Way, speed * dt, shot.Guided ? 0.2f : 0.15f, out Vector3 met))
                {
                    Burst(shot, met);
                    return;
                }
            }
            else if (Physics.Raycast(shot.At, shot.Way, speed * dt, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
            {
                // It will have burst here; the word of it is on its way.
                Hide(shot);
                return;
            }
            shot.At += shot.Way * (speed * dt);
            if (shot.HeardTime > 0f && !shot.Mine)
            {
                Vector3 now = shot.HeardAt + shot.HeardWay * (speed * Mathf.Min(Time.time - shot.HeardTime, 0.5f));
                shot.At = Vector3.Lerp(shot.At, now, 1f - Mathf.Exp(-8f * dt));
            }
            if (shot.Age > (shot.Guided ? Rules.MissileSeconds : Rules.RocketSeconds) || shot.At.y < MapSettings.currentWaterHeight)
            {
                if (shot.Mine)
                    Burst(shot, shot.At);
                else
                    Hide(shot);
                return;
            }
            shot.Body.SetPositionAndRotation(shot.At, Quaternion.LookRotation(shot.Way));
            Noises.Tune(ref shot.Sound, shot.At, 1.5f, 0.5f);
            if (Time.time > shot.NextPuff)
            {
                shot.NextPuff = Time.time + (shot.Guided ? 0.09f : 0.05f);
                Falling.Smoke(shot.At - shot.Way * 0.8f, 0.25f, false);
            }
            if (shot.Guided && shot.Mine && Time.time > shot.NextWord)
            {
                shot.NextWord = Time.time + 0.1f;
                Client.Send(Word(Message.Kind.Guides, shot.Number, true, shot.From == null ? 0 : shot.From.Number, shot.At, shot.Way), false);
            }
        }

        private static void Hide(Shot shot)
        {
            shot.Over = true;
            Remove(shot);
        }

        /// <summary>Only its owner's game says so. The bang comes when the server has agreed.</summary>
        private static void Burst(Shot shot, Vector3 at)
        {
            Client.Send(Word(Message.Kind.Bursts, shot.Number, shot.Guided, shot.From == null ? 0 : shot.From.Number, at, shot.Way), true);
            Hide(shot);
        }

        private static readonly RaycastHit[] Found = new RaycastHit[64];

        /// <summary>
        /// The first thing in its way: ground, houses, players and vehicles, but not the helicopter that it comes from or those in it.
        /// Anything else may be an unseen wall of the game.
        /// </summary>
        private static bool Meets(Vehicle own, Vector3 from, Vector3 way, float far, float thick, out Vector3 met)
        {
            met = from;
            float nearest = float.MaxValue;
            int solid = LayerMask.GetMask("Map", "Terrain");
            // The ground by a line, or a tight gap would stop it.
            if (Physics.Raycast(from, way, out RaycastHit ground, far, solid, QueryTriggerInteraction.Ignore))
            {
                nearest = ground.distance;
                met = ground.point + ground.normal * 0.2f;
            }
            int count = Physics.SphereCastNonAlloc(from, thick, way, Found, far, ~solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Found[i];
                if (hit.distance >= nearest)
                    continue;
                Vehicle vehicle = hit.collider.GetComponentInParent<Vehicle>();
                Player player = vehicle != null ? null : hit.collider.transform.root.GetComponent<Player>();
                if (vehicle == null && player == null && hit.collider.GetComponentInParent<Car>() == null
                    || vehicle != null && (vehicle == own || vehicle.Gone) || player != null && own != null && Vehicle.Of(player) == own)
                    continue;
                nearest = hit.distance;
                // If it is inside from the start, the game gives no point.
                met = hit.distance <= 0f ? from : hit.point;
            }
            return nearest < float.MaxValue;
        }
    }
}
