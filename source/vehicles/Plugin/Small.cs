using System.Linq;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>The motorcycle with its booster, and the rocket that takes its riders somewhere.</summary>
    internal sealed partial class Vehicle
    {
        private static readonly Vector3[] BikePlaces = { P(0f, 0.93f, -0.22f), P(0f, 1.13f, -0.72f) };
        private static readonly Vector3[] RocketPlaces = { P(0f, 1.17f, 0.7f), P(0f, 1.17f, -0.7f), P(0.7f, 1.17f, 0f), P(-0.7f, 1.17f, 0f) };

        /// <summary>The booster's, 0 to 1.</summary>
        internal float Fuel { get; private set; } = 1f;
        /// <summary>Seconds to the start, 0 if it doesn't count.</summary>
        internal int Countdown { get; private set; }

        private Transform _fire, _chute;
        private float _heat, _smoked;
        private bool _boosts, _hoarse;
        // The rocket's flight: when it was started, how long it burns after rising, and where to.
        private float _counted, _burn = -1f, _fly;
        private Vector3 _way;
        private bool _done;
        private int _beeped;

        private void MakeBike()
        {
            Look.Build("BikeBody", SmallModels.Bike, _body);
            for (int i = 0; i < 2; i++)
            {
                _wheels[i] = Look.Build("BikeWheel", SmallModels.BikeWheelModel, _body, BikeHub(i, Rules.Sag));
                _pressed[i] = Rules.Sag;
            }
            MakeFire(new Vector3(SmallModels.BoosterEnd.X, SmallModels.BoosterEnd.Y, SmallModels.BoosterEnd.Z), Quaternion.Euler(90f, 0f, 0f));
            Solid(new Vector3(0f, 0.72f, -0.1f), new Vector3(0.4f, 0.5f, 1.9f), 0.1f);
            Weigh(500f, 0.6f, 1f, 2f);
        }

        private static readonly Vector3[] ClownPlaces = { P(0f, 0.62f, -0.2f) };
        private float _honked = -1f;

        private bool HasFourOrMore => What == What.Btr || What == What.Clown;

        private Vector3 AnyHub(int wheel, float pressed) => What == What.Btr ? Hub(wheel, pressed)
            : new Vector3((wheel % 2 == 0 ? -1f : 1f) * SmallModels.ClownWheelX, SmallModels.ClownWheel - Rules.Sag + pressed, (wheel < 2 ? 1f : -1f) * SmallModels.ClownAxle);

        private void MakeClown()
        {
            Look.Build("ClownCar", SmallModels.Clown, _body);
            for (int i = 0; i < 4; i++)
            {
                _wheels[i] = Look.Build("ClownWheel", SmallModels.ClownWheelModel, _body, AnyHub(i, Rules.Sag));
                _pressed[i] = Rules.Sag;
            }
            Solid(new Vector3(0f, 0.66f, 0f), new Vector3(0.95f, 0.5f, 1.8f), 0.1f);
            Weigh(500f, 1.1f, 1f, 1.9f);
        }

        internal void Honk()
        {
            if (Time.time - _honked < 0.35f)
                return;
            _honked = Time.time;
            Noises.Honk(Middle, UnityEngine.Random.Range(0.92f, 1.1f));
        }

        // ------------------------------------------------------------------ the helicopter's rockets

        internal int Rockets { get; private set; }
        internal int Missiles { get; private set; }
        private Transform[] _loads;

        /// <summary>Eight small ones in two pods, and the guided one under the belly, which comes last.</summary>
        internal static Transform[] Loads(Transform body)
        {
            var made = new Transform[Rules.MostRockets + 1];
            for (int i = 0; i < Rules.MostRockets; i++)
                made[i] = Look.Build("SmallRocket", SmallModels.SmallRocket, body, V(SmallModels.Tube(i)));
            made[Rules.MostRockets] = Look.Build("Missile", SmallModels.Missile, body, V(SmallModels.Belly));
            return made;
        }

        private static Vector3 V(P3 p) => new Vector3(p.X, p.Y, p.Z);

        /// <summary>Shows only those that are still there.</summary>
        internal void Load(int rockets, int missiles)
        {
            Rockets = rockets;
            Missiles = missiles;
            if (_loads != null)
                Show(_loads, rockets, missiles);
        }

        internal static void Show(Transform[] loads, int rockets, int missiles)
        {
            for (int i = 0; i < loads.Length; i++)
                loads[i].gameObject.SetActive(i < Rules.MostRockets ? i < rockets : missiles > 0);
        }

        /// <summary>Where the next one leaves.</summary>
        internal Vector3 Muzzle(bool guided) => _body.TransformPoint(V(guided ? SmallModels.Belly : SmallModels.Tube(Mathf.Clamp(Rockets - 1, 0, Rules.MostRockets - 1))) + Vector3.forward * 0.9f);

        internal Vector3 Ahead => _main.transform.forward;

        /// <summary>How far its hull is from there.</summary>
        internal float Far(Vector3 at)
        {
            if (_solids == null)
                _solids = _body.GetComponentsInChildren<Collider>(true);
            // One that is switched off would call every point its own.
            return _solids.Where(s => s != null && s.enabled && s.gameObject.activeInHierarchy).Select(s => Vector3.Distance(s.ClosestPoint(at), at)).DefaultIfEmpty(float.MaxValue).Min();
        }

        private void MakeRocket()
        {
            Look.Build("Rocket", SmallModels.Rocket, _body);
            MakeFire(new Vector3(SmallModels.RocketEnd.X, SmallModels.RocketEnd.Y, SmallModels.RocketEnd.Z), Quaternion.identity);
            _chute = Look.Build("Parachutes", Models.Parachutes, _body, new Vector3(0f, SmallModels.RocketTop - 0.1f, 0f));
            _chute.gameObject.SetActive(false);
            Solid(new Vector3(0f, 2.6f, 0f), new Vector3(0.95f, 4.8f, 0.95f), 0.3f);
            Solid(new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.5f, 1.6f), 0.8f);
            Weigh(1200f, 1.6f, 5f, 1.6f);
        }

        private void MakeFire(Vector3 at, Quaternion turned)
        {
            _fire = Look.Build("Fire", SmallModels.Fire, _body, at);
            _fire.localRotation = turned;
            _fire.gameObject.SetActive(false);
        }

        internal static Vector3 BikeHub(int wheel, float pressed) =>
            new Vector3(0f, SmallModels.BikeWheel - Rules.Sag + pressed, (wheel == 0 ? 1f : -1f) * SmallModels.BikeAxle);

        // ------------------------------------------------------------------ the motorcycle

        private void Ride()
        {
            float dt = Time.fixedDeltaTime;
            Transform main = _main.transform;
            Feel(true, out int touching, out bool swims);
            _touching = touching;
            Vector3 velocity = _main.velocity, up = main.up, forward = main.forward, right = main.right;
            float gas = Input.z, wheel = Input.x;
            bool wants = Car.isSimulatedByMe && Driven && !TABGChat.inChat && UnityEngine.Input.GetKey(KeyCode.LeftShift);
            // Once it is empty it needs a moment, or it would stutter.
            if (Fuel <= 0f)
                _hoarse = true;
            else if (Fuel > 0.25f)
                _hoarse = false;
            _boosts = wants && !_hoarse;
            Fuel = Rules.Fuel(Fuel, _boosts, dt);
            _main.useGravity = true;
            float speed = Vector3.Dot(velocity, forward), aside = Vector3.Dot(velocity, right);
            if (touching > 0)
            {
                float wanted = Rules.Ride(speed, gas, _boosts, swims, dt);
                if (Car.isSimulatedByMe && Car.input.space)
                    wanted = Mathf.MoveTowards(speed, 0f, 20f * dt);
                if (forward.y * gas > 0.7f && !_boosts)
                    wanted = Mathf.Min(speed, wanted);
                _main.velocity = velocity + forward * (wanted - speed) - right * (aside * (1f - Mathf.Exp((swims ? -3f : -9f) * dt)));
            }
            else if (_boosts)
                // In the air the booster carries: a jump goes far.
                _main.velocity = velocity + forward * (Mathf.Max(0f, Rules.Ride(speed, 1f, true, false, dt) - speed)) - Physics.gravity * (0.55f * dt);
            // It never falls over: it leans into the turn and follows the ground between its wheels.
            float yaw = wheel * Rules.BikeTurn(speed) * (touching > 0 ? 1f : 0.5f);
            Vector3 ahead = Vector3.ProjectOnPlane(forward, Vector3.up).normalized, level = Vector3.Cross(Vector3.up, ahead);
            Vector3 stand = Vector3.ProjectOnPlane(up, level).normalized;
            if (touching == 0)
                stand = Vector3.Slerp(stand, Quaternion.AngleAxis(Mathf.Clamp(-velocity.y, -20f, 20f) * 1.2f, level) * Vector3.up, 0.5f);
            if (stand.y < 0.3f)
                stand = Vector3.up;
            Vector3 lean = (stand + level * Mathf.Clamp(yaw * speed * 0.035f, -0.75f, 0.75f)).normalized;
            Vector3 turning = _main.angularVelocity;
            // The springs nod it; leaning and turning are set.
            float nod = Vector3.Dot(turning, right) * (1f - 2f * dt);
            Vector3 set = Vector3.Cross(up, lean) * 9f;
            _main.angularVelocity = right * (touching > 0 ? nod : Vector3.Dot(set, right) * 0.4f) + forward * Mathf.Lerp(Vector3.Dot(turning, forward), Vector3.Dot(set, forward), 1f - Mathf.Exp(-14f * dt))
                + up * Mathf.MoveTowards(Vector3.Dot(turning, up), yaw, 12f * dt);
            BackOnWheels();
        }

        // ------------------------------------------------------------------ the rocket

        private void Launch()
        {
            float dt = Time.fixedDeltaTime;
            Transform main = _main.transform;
            float low = Rules.RocketMiddle - 0.4f;
            Height = Mathf.Max(0f, Down(main.position - Vector3.up * low, Vector3.down, 600f, 0.4f, out bool water, out bool _) - 0.4f);
            Vector3 velocity = _main.velocity;
            if (_burn < 0f)
            {
                // It stands. Whoever has flown must get off before it starts again.
                _main.useGravity = !(water && Height < 0.3f);
                _main.velocity = new Vector3(velocity.x * (1f - 4f * dt), water && Height < 0.3f ? Mathf.MoveTowards(velocity.y, 0.3f, 10f * dt) : velocity.y, velocity.z * (1f - 4f * dt));
                Upright(Vector3.up, 5f);
                if (!Driven)
                {
                    _done = false;
                    _counted = 0f;
                }
                else if (!_done && (_counted += dt) >= Rules.CountSeconds)
                {
                    _burn = 0f;
                    _done = true;
                    _fly = Random.Range(Rules.FlyLeast, Rules.FlyMost);
                    _way = Somewhere(main.position, _fly);
                    Plugin.Log.LogInfo("Rocket " + Number + " starts at " + main.position + ", flies " + _fly.ToString("0.0") + " s towards " + _way + ".");
                }
                return;
            }
            _burn += dt;
            _main.useGravity = false;
            bool burns = Rules.Thrust(_burn, _fly, out float up, out float aside);
            Vector3 flat = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), _way * aside, (burns ? 16f : 12f) * dt);
            // Hills on the way: it rises again.
            if (burns && _burn > Rules.RiseSeconds && Height < 45f)
                up = 20f;
            _main.velocity = new Vector3(flat.x, Mathf.MoveTowards(velocity.y, up, (burns ? 14f : 16f) * dt), flat.z);
            Upright(burns ? (Vector3.up * 26f + flat).normalized : Vector3.up, 2.5f);
            if (!burns && (Height < 0.25f || velocity.magnitude < 0.5f && Height < 6f || _burn > Rules.RiseSeconds + _fly + 60f))
            {
                _burn = -1f;
                _counted = 0f;
                Plugin.Log.LogInfo("Rocket " + Number + " is down at " + main.position + ".");
            }
        }

        /// <summary>Someone else moves it now, so what was going on here is over.</summary>
        private void Forget()
        {
            _burn = -1f;
            _counted = 0f;
            _done = _boosts = false;
        }

        private void Upright(Vector3 up, float strength)
        {
            Vector3 wish = Vector3.Cross(_main.transform.up, up) * strength;
            _main.angularVelocity = Vector3.Lerp(_main.angularVelocity, wish, 1f - Mathf.Exp(-5f * Time.fixedDeltaTime));
        }

        /// <summary>Any way that ends on dry land inside the zone, if there is one.</summary>
        private static Vector3 Somewhere(Vector3 from, float fly)
        {
            Vector3 way = Vector3.forward;
            TheRing ring = TheRing.Instance;
            for (int i = 0; i < 40; i++)
            {
                way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 end = from + way * Rules.Range(fly);
                if (ring != null && Vector2.Distance(new Vector2(end.x, end.z), new Vector2(ring.currentBluePosition.x, ring.currentBluePosition.z)) > ring.currentBlueSize * 0.5f - 20f)
                    continue;
                if (Physics.Raycast(new Vector3(end.x, 1500f, end.z), Vector3.down, out RaycastHit hit, 2500f, Ground, QueryTriggerInteraction.Ignore) && hit.point.y > MapSettings.currentWaterHeight + 0.5f)
                    break;
            }
            return way;
        }

        // ------------------------------------------------------------------ what is seen and heard

        /// <summary>Those who only watch know no more than how it moves, and that is enough.</summary>
        private void ShowSmall(float dt)
        {
            Vector3 speed = Speed;
            bool burns;
            if (What == What.Motorcycle)
            {
                burns = IsMine ? _boosts : Driven && speed.magnitude > Rules.BikeSpeed + 3f;
                float along = Vector3.Dot(speed, _main.transform.forward);
                _roll = (_roll + along * dt / SmallModels.BikeWheel * Mathf.Rad2Deg) % 360f;
                float steer = Car.input != null ? Car.input.inputDirection.x * 18f : 0f;
                for (int i = 0; i < 2; i++)
                {
                    _wheels[i].localPosition = Vector3.Lerp(_wheels[i].localPosition, BikeHub(i, Mathf.Clamp(_pressed[i], 0.08f, 0.4f)), 15f * dt);
                    _wheels[i].localRotation = Quaternion.Euler(0f, i == 0 ? steer : 0f, 0f) * Quaternion.Euler(_roll, 0f, 0f);
                }
            }
            else
            {
                bool sinks = IsMine ? _burn >= 0f && !Rules.Thrust(_burn, _fly, out float _, out float _) : speed.y < -4f;
                burns = !sinks && (IsMine ? _burn >= 0f : speed.magnitude > 3f);
                if (_chute.gameObject.activeSelf != sinks)
                    _chute.gameObject.SetActive(sinks);
                CountDown();
            }
            _heat = Mathf.MoveTowards(_heat, burns ? 1f : 0f, dt * 5f);
            bool shows = _heat > 0.02f;
            if (_fire.gameObject.activeSelf != shows)
                _fire.gameObject.SetActive(shows);
            if (!shows)
            {
                Noises.Stop(ref _sound);
                return;
            }
            float wide = What == What.Motorcycle ? 0.55f : 1.5f, flicker = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 18f, Number);
            _fire.localScale = new Vector3(wide * _heat, wide * 2.4f * _heat * flicker, wide * _heat);
            if (_sound == null)
                _sound = Noises.Fire(Middle);
            Noises.Tune(ref _sound, Middle, What == What.Motorcycle ? 1.25f : 0.8f, _heat * (What == What.Motorcycle ? 0.45f : 0.8f));
            if (Time.time - _smoked > 0.12f)
            {
                _smoked = Time.time;
                Falling.Smoke(_fire.position - _fire.up * wide * 2f, What == What.Motorcycle ? 0.2f : 0.55f, false);
            }
        }

        private float _shownSince = -1f;

        /// <summary>Everyone near sees and hears the same count, from when the first seat is taken.</summary>
        private void CountDown()
        {
            bool counts = Driven && (IsMine ? !_done : _speed.magnitude < 1f && _shownSince > -2f);
            if (!counts)
            {
                // -2: has counted for this rider already.
                _shownSince = Driven ? -2f : -1f;
                Countdown = 0;
                return;
            }
            if (_shownSince < 0f)
            {
                _shownSince = Time.time;
                _beeped = 0;
            }
            float left = IsMine ? Rules.CountSeconds - _counted : Rules.CountSeconds - (Time.time - _shownSince);
            Countdown = left > 0f ? Mathf.CeilToInt(left) : 0;
            if (Countdown == 0 && !IsMine)
                _shownSince = -2f;
            if (Countdown == 0 || Countdown == _beeped)
                return;
            _beeped = Countdown;
            Noises.Beep(Middle, Countdown == 1 ? 1.5f : 1f);
        }
    }
}
