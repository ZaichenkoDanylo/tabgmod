using System;
using System.Collections.Generic;
using System.Linq;
using FMOD;
using HarmonyLib;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>
    /// Turns one of the game's cars into a carrier or a helicopter, in a player's game. Seats, getting in and out and the
    /// network stay the game's; what is seen, what others bump into and how it moves are ours. The game's own body and
    /// wheels stay attached, unseen and touching nothing, because its code asks for them all the time.
    /// Sits on the car's main body, so that hits and crashes arrive here.
    /// </summary>
    internal sealed partial class Vehicle : MonoBehaviour
    {
        private static readonly Dictionary<int, Vehicle> ByNumber = new Dictionary<int, Vehicle>();
        private static readonly AccessTools.FieldRef<Car, bool> SendsAfterLeaving = AccessTools.FieldRefAccess<Car, bool>("m_SendingTempUpdates");
        private static readonly AccessTools.FieldRef<Car, Coroutine> Sending = AccessTools.FieldRefAccess<Car, Coroutine>("m_TempUpdates");
        private static readonly Action<Car, Vector3> SetReceived = (Action<Car, Vector3>)Delegate.CreateDelegate(typeof(Action<Car, Vector3>), AccessTools.PropertySetter(typeof(Car), "recievedPosition"));

        internal Car Car;
        internal What What;
        internal int Number;
        internal float Hull = 1f;
        internal bool Gone;
        /// <summary>The rotor's speed, 0 to 1.</summary>
        internal float Spool { get; private set; }
        internal float Height { get; private set; }

        private Rigidbody _main;
        private Rigidbody[] _others;
        private Transform _body, _rotor, _tail;
        private readonly Transform[] _wheels = new Transform[8];
        private readonly float[] _pressed = new float[8];
        private Seat[] _seats;
        private float _roll, _onRoof, _crashed;
        private bool _onGround;
        private int _touching;
        // What was last heard of it, if someone else drives.
        private Vector3 _heardAt, _speed;
        private float _heardTime = -10f;
        private Channel? _sound;

        internal Vector3 Middle => _main.position;
        internal Vector3 Speed => IsMine ? _main.velocity : _speed;
        internal bool IsMine => Car.isSimulatedByMe || SendsAfterLeaving(Car);
        internal bool Driven => Car.driverSeat != null && Car.driverSeat.occupant != null;
        internal int Seats => _seats.Length;
        internal int Free => _seats.Count(s => s.occupant == null);

        internal static Vehicle Of(Car car) => car != null && car.mainRig != null ? car.mainRig.GetComponent<Vehicle>() : null;
        internal static Vehicle Of(int number) => ByNumber.TryGetValue(number, out Vehicle v) && v != null ? v : null;
        internal static Vehicle Of(Player player)
        {
            Seat seat = player != null && player.m_sitting != null && player.m_sitting.isSeated ? player.m_sitting.currentSeat : null;
            return seat != null ? Of(seat.GetComponentInParent<Car>()) : null;
        }

        internal bool Drives(Player player) => player != null && Car.driverSeat != null && Car.driverSeat.occupant == player.transform;
        internal static IEnumerable<Vehicle> Everyone => ByNumber.Values.Where(v => v != null);
        internal static void Clear() => ByNumber.Clear();

        // ------------------------------------------------------------------ making it

        internal static void Convert(Car car, Thing thing)
        {
            Vehicle old = Of(car);
            if (old != null)
                return;
            Vehicle made = car.mainRig.gameObject.AddComponent<Vehicle>();
            made.Car = car;
            made.What = thing.What;
            made.Number = thing.Car;
            made.Hull = thing.Hull;
            made.Rockets = thing.Rockets;
            made.Missiles = thing.Missiles;
            ByNumber[thing.Car] = made;
            made.Make();
            if (thing.Hull <= 0f)
                made.Vanish();
        }

        private void Make()
        {
            _main = Car.mainRig;
            Transform main = _main.transform;
            Collider[] theirs = Car.GetComponentsInChildren<Collider>(true);
            Collider largest = theirs.Where(c => c.enabled && !c.isTrigger && c.attachedRigidbody == _main).OrderByDescending(c => c.bounds.size.sqrMagnitude).FirstOrDefault()
                ?? theirs.FirstOrDefault(c => !c.isTrigger);
            float ground = 0f;
            foreach (Wheel wheel in Car.GetComponentsInChildren<Wheel>())
            {
                var tyre = wheel.GetComponentInChildren<SphereCollider>();
                if (tyre != null)
                    ground = Mathf.Min(ground, Vector3.Dot(tyre.transform.TransformPoint(tyre.center) - main.position, main.up) - tyre.radius * tyre.transform.lossyScale.y);
            }

            foreach (Collider c in theirs)
                c.enabled = false;
            foreach (LODGroup far in Car.GetComponentsInChildren<LODGroup>(true))
                far.enabled = false;
            int hidden = Hide();
            foreach (Light l in Car.GetComponentsInChildren<Light>(true))
                l.enabled = false;
            foreach (MonoBehaviour push in Car.GetComponentsInChildren<HoverRaycaster>(true).Cast<MonoBehaviour>()
                .Concat(Car.GetComponentsInChildren<RaycastHover>(true)).Concat(Car.GetComponentsInChildren<KeepUpUsingDot>(true)))
                push.enabled = false;

            Car.baseForce = Car.baseTorque = Car.followVel = Car.antiGrav = Car.lean = Car.sideDrag = Car.flatDrag = Car.flatFlatDrag = Car.flatAngularDrag = 0f;
            Car.additionalSideDragPerAngle = AnimationCurve.Constant(0f, 180f, 0f);
            Loosen();
            foreach (Rigidbody rig in _others)
            {
                rig.mass = 1f;
                rig.useGravity = false;
            }

            var body = new GameObject("HG_" + What) { layer = largest != null ? largest.gameObject.layer : gameObject.layer };
            _body = body.transform;
            _body.SetParent(main, false);
            Vector3 scale = main.lossyScale;
            _body.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            _body.position = main.position - main.up * Rules.Middle(What);
            switch (What)
            {
                case What.Btr: MakeBtr(); break;
                case What.Helicopter: MakeHelicopter(); break;
                case What.Motorcycle: MakeBike(); break;
                case What.Clown: MakeClown(); break;
                default: MakeRocket(); break;
            }
            SeatPeople();
            Plugin.Log.LogInfo(What + " " + Number + " is made from " + Car.name + ": " + hidden + " pictures hidden, " + theirs.Length + " colliders off, " + _others.Length + " other bodies, "
                + _seats.Length + " seats, layer " + LayerMask.LayerToName(_body.gameObject.layer) + ", road " + ground.ToString("0.00") + ", scale " + scale + ", at " + main.position + ".");

            // Explosions look for this on the body they hit. What it does is decided in Client.Struck.
            Damagable skin = GetComponent<Damagable>() ?? gameObject.AddComponent<Damagable>();
            skin.highExplosive = true;
            skin.isMainDamagableOnBody = false;
            _main.sleepThreshold = 0f;
            _main.drag = _main.angularDrag = 0f;
            _main.maxAngularVelocity = 7f;
            _main.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (What == What.Helicopter || What == What.Rocket)
                // They have a sound of their own.
                Car.GetComponent<VehicleSoundHandler>().MovementLoopEvent = "";
        }

        /// <summary>All that is seen of the game's car. Returns how much was still seen.</summary>
        private int Hide()
        {
            int count = 0;
            foreach (Renderer r in Car.GetComponentsInChildren<Renderer>(true))
            {
                if (_body != null && r.transform.IsChildOf(_body) && r.GetComponentInParent<Seat>() == null || r.forceRenderingOff && !r.enabled)
                    continue;
                r.enabled = false;
                r.forceRenderingOff = true;
                count++;
            }
            return count;
        }

        private float _nextLook;
        private bool _toldLook;

        /// <summary>Something in the game may show its car again, or add a part to it later.</summary>
        private void LateUpdate()
        {
            if (Gone || Time.time < _nextLook)
                return;
            _nextLook = Time.time + 0.5f;
            int again = Hide();
            if (again == 0 || _toldLook)
                return;
            _toldLook = true;
            Plugin.Log.LogWarning(again + " parts of the game's car showed again on " + What + " " + Number + ".");
        }

        private void Weigh(float mass, float wide, float high, float along)
        {
            _main.mass = mass;
            _main.centerOfMass = Vector3.zero;
            _main.inertiaTensorRotation = Quaternion.identity;
            _main.inertiaTensor = new Vector3(high * high + along * along, wide * wide + along * along, wide * wide + high * high) * (mass / 12f);
        }

        private void MakeBtr()
        {
            Look.Build("BtrHull", Models.Btr, _body);
            for (int i = 0; i < 8; i++)
            {
                _wheels[i] = Look.Build("BtrWheel", Models.Wheel, _body, Hub(i, Rules.Sag));
                _pressed[i] = Rules.Sag;
            }
            Solid(new Vector3(0f, 1.22f, 0f), new Vector3(2.5f, 1.0f, 5.75f), 0.1f);
            Solid(new Vector3(0f, 1.83f, -0.6f), new Vector3(2.1f, 0.3f, 4.2f), 0.1f);
            Solid(new Vector3(0f, 2.12f, 0.35f), new Vector3(1.0f, 0.35f, 1.0f), 0.1f);
            Weigh(4000f, 2.6f, 2.0f, 6f);
        }

        private void MakeHelicopter()
        {
            Look.Build("HeliBody", Models.Helicopter, _body);
            _rotor = Look.Build("HeliRotor", Models.Rotor, _body, new Vector3(Models.Mast.X, Models.Mast.Y, Models.Mast.Z));
            _tail = Look.Build("HeliTail", Models.TailRotor, _body, new Vector3(Models.TailHub.X, Models.TailHub.Y, Models.TailHub.Z));
            _loads = Loads(_body);
            Load(Rockets, Missiles);
            Solid(new Vector3(0f, 1.35f, 0.25f), new Vector3(1.8f, 1.7f, 3.4f), 0.3f);
            Solid(new Vector3(0f, 1.72f, -3.3f), new Vector3(0.45f, 0.5f, 3.8f), 0.3f);
            Solid(new Vector3(0f, 0.15f, 0.2f), new Vector3(2.0f, 0.3f, 3.0f), 0.8f);
            Weigh(1800f, 2.4f, 2.4f, 5f);
        }

        private void Solid(Vector3 at, Vector3 size, float friction)
        {
            var part = new GameObject("HG_Solid") { layer = _body.gameObject.layer };
            part.transform.SetParent(_body, false);
            // In its middle, because explosions ask whether they can see this point.
            part.transform.localPosition = at;
            var box = part.AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = new PhysicMaterial("HG_Vehicle") { staticFriction = friction, dynamicFriction = friction, bounciness = 0f, frictionCombine = friction < 0.2f ? PhysicMaterialCombine.Minimum : PhysicMaterialCombine.Average, bounceCombine = PhysicMaterialCombine.Minimum };
            part.AddComponent<Hatch>().Vehicle = this;
        }

        // Where the hips of those who sit are, from our body's floor.
        private static readonly Vector3[] BtrPlaces = { P(-0.5f, 0.95f, 1.15f), P(0.5f, 0.95f, 1.15f), P(-0.5f, 0.95f, 0.1f), P(0.5f, 0.95f, 0.1f), P(-0.5f, 0.95f, -0.95f), P(0.5f, 0.95f, -0.95f), P(-0.5f, 0.95f, -2f), P(0.5f, 0.95f, -2f) };
        private static readonly Vector3[] HelicopterPlaces = { P(-0.4f, 1.1f, 0.75f), P(0.4f, 1.1f, 0.75f), P(-0.42f, 1.1f, -0.6f), P(0.42f, 1.1f, -0.6f), P(0f, 1.1f, -0.65f) };
        private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        private Vector3[] _places;

        private void SeatPeople()
        {
            _seats = Car.GetComponentsInChildren<Seat>().OrderBy(s => s == Car.driverSeat ? 0 : 1).ToArray();
            Vector3[] places = What == What.Btr ? BtrPlaces : What == What.Helicopter ? HelicopterPlaces : What == What.Motorcycle ? BikePlaces : What == What.Clown ? ClownPlaces : RocketPlaces;
            if (What == What.Motorcycle || What == What.Rocket || What == What.Clown)
                // The car's other seats stay empty.
                _seats = _seats.Take(places.Length).ToArray();
            Transform main = _main.transform;
            _places = new Vector3[_seats.Length];
            for (int i = 0; i < _seats.Length; i++)
            {
                Seat seat = _seats[i];
                Vector3 place = _places[i] = places[Mathf.Min(i, places.Length - 1)];
                bool free = seat.transform != main && seat.GetComponent<Car>() == null && seat.GetComponentInChildren<Rigidbody>(true) == null;
                if (free)
                {
                    // Everyone looks ahead, on the rocket with the back to it.
                    seat.transform.SetParent(_body, true);
                    seat.transform.rotation = main.rotation * (What == What.Rocket ? Quaternion.LookRotation(new Vector3(place.x, 0f, place.z)) : Quaternion.identity);
                    seat.transform.position = _body.position + main.rotation * place - seat.transform.rotation * _hip;
                }
                else
                    Plugin.Log.LogInfo("Seat " + seat.name + " stays where it was.");
                seat.inheritVelocityFromRig = _main;
                {
                    var exit = new GameObject("HG_Exit");
                    exit.transform.SetParent(_body, false);
                    seat.exit = exit.AddComponent<SeatExit>();
                    float side = i % 2 == 0 ? -1f : 1f;
                    seat.exit.transform.position = _body.position + main.rotation * new Vector3(side * (What == What.Btr ? 2.1f : What == What.Motorcycle ? 1f : What == What.Clown ? 1.3f : 1.8f), 1.5f, place.z);
                    seat.exit.transform.rotation = main.rotation * Quaternion.Euler(0f, side * 90f, 0f);
                    if (What == What.Rocket)
                    {
                        Vector3 away = new Vector3(place.x, 0f, place.z).normalized;
                        seat.exit.transform.position = _body.position + main.rotation * (away * 1.9f + Vector3.up * 1.5f);
                        seat.exit.transform.rotation = main.rotation * Quaternion.LookRotation(away);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ in and out

        internal void Enter()
        {
            Sitting sitting = Player.localPlayer.m_sitting;
            Seat seat = _seats.FirstOrDefault(s => s.occupant == null);
            if (!Gone && seat != null && sitting.sinceSit > 0.5f && sitting.sinceLeftSeat > 0.25f)
                sitting.SetNewSeat(seat);
        }

        /// <summary>It is destroyed: first out of sight, and off once everyone is out.</summary>
        internal void Vanish()
        {
            if (Gone)
                return;
            Gone = true;
            Hull = 0f;
            Noises.Stop(ref _sound);
            foreach (Seat seat in _seats)
            {
                if (seat.transform.IsChildOf(_body))
                    seat.transform.SetParent(_main.transform, true);
                seat.exit.transform.SetParent(_main.transform, true);
            }
            _body.gameObject.SetActive(false);
            if (SendsAfterLeaving(Car))
                StopSending();
        }

        // ------------------------------------------------------------------ moving

        /// <summary>After the game's own step for this car.</summary>
        internal void Step()
        {
            if (Gone || _main.isKinematic)
                return;
            if (SendsAfterLeaving(Car) && Driven && !Car.isSimulatedByMe)
                StopSending();
            if (!IsMine)
            {
                _main.interpolation = RigidbodyInterpolation.None;
                Follow();
            }
            else
            {
                _main.interpolation = RigidbodyInterpolation.Interpolate;
                if (_main.IsSleeping())
                    _main.WakeUp();
                if (HasFourOrMore)
                    Roll();
                else if (What == What.Helicopter)
                    Fly();
                else if (What == What.Motorcycle)
                    Ride();
                else
                    Launch();
                Note();
            }
            for (int i = 0; i < _others.Length; i++)
            {
                Rigidbody rig = _others[i];
                if (rig != null && !rig.isKinematic)
                {
                    rig.position = _main.position + _main.rotation * _restAt[i];
                    rig.rotation = _main.rotation * _restTurn[i];
                    rig.velocity = _main.GetPointVelocity(rig.position);
                    rig.angularVelocity = _main.angularVelocity;
                }
            }
        }

        private float _noted;
        private int _notes;

        /// <summary>A few lines for the log, in case it doesn't move for someone.</summary>
        private void Note()
        {
            if (_notes >= 20 || Time.time - _noted < 3f || Input == Vector3.zero)
                return;
            _noted = Time.time;
            _notes++;
            string against = Time.time - _againstAt < 0.2f ? ", against " + _against : "";
            Plugin.Log.LogInfo(What + " " + Number + ": gas " + Input.z + ", turn " + Input.x + ", speed " + _main.velocity.magnitude.ToString("0.0") + ", ahead " + Vector3.Dot(_main.velocity, _main.transform.forward).ToString("0.00") + ", slope " + _main.transform.forward.y.ToString("0.00") + ", wheels down " + _touching
                + ", rotor " + Spool.ToString("0.00") + ", height " + Height.ToString("0.0") + ", up " + _main.transform.up.y.ToString("0.00") + ", at " + _main.position + against + ".");
        }

        /// <summary>Someone else drives by now, so what this game says of the car no longer counts.</summary>
        private void StopSending()
        {
            Coroutine sending = Sending(Car);
            if (sending != null)
                Car.StopCoroutine(sending);
            SendsAfterLeaving(Car) = false;
        }

        private Vector3 Input
        {
            get
            {
                bool busy = !Car.isSimulatedByMe || TABGChat.inChat;
                return busy ? Vector3.zero : Car.input.inputDirection;
            }
        }

        private static int Ground => LayerMask.GetMask("Map", "Terrain");

        /// <summary>How far down the ground is, or the water, if that comes first.</summary>
        private static float Down(Vector3 from, Vector3 way, float far, float draught, out bool water, out bool found)
        {
            found = Physics.Raycast(from, way, out RaycastHit hit, far, Ground, QueryTriggerInteraction.Ignore);
            float distance = found ? hit.distance : far;
            water = false;
            if (way.y < -0.3f)
            {
                float wet = Mathf.Max(0f, (from.y - (MapSettings.currentWaterHeight - draught)) / -way.y);
                if (wet < distance)
                {
                    distance = wet;
                    water = found = true;
                }
            }
            return distance;
        }

        internal static Vector3 Hub(int wheel, float pressed) =>
            new Vector3((wheel % 2 == 0 ? -1f : 1f) * Models.WheelX, Models.WheelRadius - Rules.Sag + pressed, Models.AxleZ[wheel / 2]);

        /// <summary>Asks the ground under every wheel, and pushes the hull up if this game moves the carrier.</summary>
        private void Feel(bool push, out int touching, out bool swims)
        {
            touching = 0;
            swims = false;
            Vector3 up = _main.transform.up;
            float gravity = Mathf.Max(1f, -Physics.gravity.y);
            int wheels = What == What.Btr ? 8 : What == What.Clown ? 4 : 2;
            for (int i = 0; i < wheels; i++)
            {
                Vector3 hub = What == What.Motorcycle ? BikeHub(i, 0f) : AnyHub(i, 0f);
                Vector3 from = _body.TransformPoint(new Vector3(hub.x, Rules.SpringTop, hub.z));
                float far = Rules.SpringTop + Rules.Sag;
                float pressed = Mathf.Max(0f, far - Down(from, -up, far, Rules.Draught, out bool wet, out bool found));
                _pressed[i] = pressed;
                if (!found || pressed <= 0f)
                    continue;
                touching++;
                swims |= wet;
                if (push)
                    _main.AddForceAtPosition(up * (Rules.Spring(pressed, Vector3.Dot(_main.GetPointVelocity(from), up), gravity) * _main.mass / wheels), from, ForceMode.Force);
            }
        }

        private void Roll()
        {
            float dt = Time.fixedDeltaTime;
            _main.useGravity = true;
            Feel(true, out int touching, out bool swims);
            _touching = touching;
            Transform main = _main.transform;
            Vector3 up = main.up, velocity = _main.velocity, turning = _main.angularVelocity;
            float gas = Input.z, wheel = Input.x;
            float yaw = Vector3.Dot(turning, up);
            if (touching >= 2)
            {
                Vector3 forward = main.forward, right = main.right;
                float speed = Vector3.Dot(velocity, forward), aside = Vector3.Dot(velocity, right);
                float wanted = Rules.Drive(speed, gas, swims ? Rules.BtrWater : What == What.Clown ? Rules.ClownSpeed : Rules.BtrSpeed, dt);
                if (Car.isSimulatedByMe && Car.input.space)
                    wanted = Mathf.MoveTowards(speed, 0f, 18f * dt);
                // It climbs hills, but no walls.
                if (forward.y * gas > 0.65f)
                    wanted = Mathf.Min(speed, wanted);
                _main.velocity = velocity + forward * (wanted - speed) - right * (aside * (1f - Mathf.Exp((swims ? -2f : -7f) * dt)));
                float wish = wheel * (What == What.Clown ? 2.2f : 1.2f) * Mathf.Clamp(speed / 5f, -1f, 1f);
                turning += up * (Mathf.MoveTowards(yaw, wish, (What == What.Clown ? 10f : 5f) * dt) - yaw);
            }
            // Rolling and nodding die out; in the air it comes back upright.
            Vector3 nod = _main.angularVelocity - up * yaw;
            turning -= nod * Mathf.Min(1f, 2f * dt);
            if (touching < 3)
                turning += Vector3.Cross(up, Vector3.up) * (6f * dt);
            _main.angularVelocity = turning;
            BackOnWheels();
        }

        private void BackOnWheels()
        {
            Transform main = _main.transform;
            _onRoof = main.up.y < 0.35f && _main.velocity.magnitude < 3f ? _onRoof + Time.fixedDeltaTime : 0f;
            if (_onRoof < 1.5f)
                return;
            _onRoof = 0f;
            Vector3 ahead = Vector3.ProjectOnPlane(main.forward, Vector3.up);
            Quaternion turned = Quaternion.LookRotation(ahead.sqrMagnitude > 0.01f ? ahead : Vector3.forward);
            Place(main.position + Vector3.up * 1.5f, turned);
        }

        /// <summary>Puts it and all its unseen parts somewhere, standing still.</summary>
        internal void Place(Vector3 at, Quaternion turned)
        {
            Transform main = _main.transform;
            Vector3[] places = _others.Select(r => main.InverseTransformPoint(r.transform.position)).ToArray();
            Quaternion[] turns = _others.Select(r => Quaternion.Inverse(main.rotation) * r.transform.rotation).ToArray();
            main.SetPositionAndRotation(at, turned);
            for (int i = 0; i < _others.Length; i++)
                _others[i].transform.SetPositionAndRotation(main.TransformPoint(places[i]), turned * turns[i]);
            if (!_main.isKinematic)
                _main.velocity = _main.angularVelocity = Vector3.zero;
        }

        private void Fly()
        {
            float dt = Time.fixedDeltaTime;
            Transform main = _main.transform;
            Vector3 floor = main.position - Vector3.up * (Rules.HelicopterMiddle - 0.6f);
            float height = Down(floor, Vector3.down, 400f, 0.3f, out bool water, out bool _) - 0.6f;
            Height = Mathf.Max(0f, height);
            _onGround = height < 0.25f && !water;
            Vector3 velocity = _main.velocity, up = main.up;
            Vector3 ahead = Vector3.ProjectOnPlane(main.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, ahead);
            float yaw = _main.angularVelocity.y, wishYaw = 0f;
            Vector3 lean = Vector3.up;
            if (Driven && Car.isSimulatedByMe && Spool > 0.85f)
            {
                // While the pilot steers a missile, it hangs where it is.
                bool deaf = TABGChat.inChat || Shots.Steers(this);
                float gas = deaf ? 0f : Input.z, turn = deaf ? 0f : Input.x;
                float lift = deaf ? 0f : (Car.input.space || UnityEngine.Input.GetKey(KeyCode.Space) ? 1f : 0f) - (UnityEngine.Input.GetKey(KeyCode.LeftShift) ? 1f : 0f);
                float climb = Rules.Lift(lift, Height, Plugin.Ceiling.Value);
                if (water && height < 0.3f)
                    climb = Mathf.Max(climb, 0.5f);
                _main.useGravity = false;
                if (_onGround && lift <= 0f)
                {
                    // Stands until it is told to rise.
                    _main.velocity = new Vector3(velocity.x * 0.9f, -0.3f, velocity.z * 0.9f);
                }
                else
                {
                    Vector3 wish = ahead * (gas > 0f ? gas * Rules.FlySpeed : gas * Rules.FlyBack);
                    Vector3 flat = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), wish, (wish.sqrMagnitude > 0.1f ? 10f : 8f) * dt);
                    _main.velocity = new Vector3(flat.x, Mathf.MoveTowards(velocity.y, climb, 12f * dt), flat.z);
                    wishYaw = turn * 1.3f;
                    float along = Vector3.Dot(flat, ahead) / Rules.FlySpeed;
                    lean = Vector3.up + ahead * (gas * 0.18f + along * 0.10f) + right * (turn * Mathf.Max(0f, along) * 0.35f);
                }
            }
            else
            {
                // Without a pilot or enough speed the rotor still brakes the fall.
                _main.useGravity = true;
                float slow = _onGround ? 6f : 0.6f;
                _main.velocity = new Vector3(velocity.x * (1f - slow * dt), Mathf.Max(velocity.y, -Rules.Glide), velocity.z * (1f - slow * dt));
                if (water && height < 0.3f)
                    _main.velocity = new Vector3(_main.velocity.x, Mathf.Max(_main.velocity.y, 0.3f), _main.velocity.z);
            }
            if (_onGround && _main.velocity.y <= 0.1f && up.y > 0.8f)
                _main.angularVelocity *= 1f - Mathf.Min(1f, 6f * dt);
            else
                _main.angularVelocity = Vector3.Lerp(_main.angularVelocity, Vector3.Cross(up, lean.normalized) * 4f + Vector3.up * wishYaw, 1f - Mathf.Exp(-6f * dt));
            BackOnWheels();
        }

        // ------------------------------------------------------------------ when others drive

        /// <summary>The server says where it stands. The game's own code would put its outer frame there, not its middle.</summary>
        internal void Stand(Vector3 at, Quaternion turned)
        {
            Place(at, turned);
            Car.NetworkUpdate(at, turned, Vector3.zero, CarDrivingState.None);
        }

        internal void Heard(Vector3 at)
        {
            float passed = Time.time - _heardTime;
            Vector3 way = at - _heardAt;
            // The same report can come twice.
            if (way.sqrMagnitude < 1e-6f && passed < 0.25f)
                return;
            Vector3 speed = passed > 0.02f && passed < 1f ? way / passed : Vector3.zero;
            _speed = way.magnitude > 15f || speed.magnitude > 60f ? Vector3.zero : Vector3.Lerp(_speed, speed, 0.5f);
            _heardAt = at;
            _heardTime = Time.time;
        }

        /// <summary>The game moves the car to where it was last said to be; this aims at where it is by now.</summary>
        private void Follow()
        {
            Forget();
            float since = Time.time - _heardTime;
            _main.useGravity = false;
            _main.velocity = since < 0.6f ? _speed : Vector3.zero;
            _main.angularVelocity = Vector3.zero;
            if (since < 0.6f)
                SetReceived(Car, _heardAt + _speed * Mathf.Min(since + 0.12f, 0.45f));
            if (What != What.Helicopter && What != What.Rocket)
                Feel(false, out int _, out bool _);
        }

        // ------------------------------------------------------------------ what is seen and heard

        private void Update()
        {
            if (Gone)
            {
                if (Car.gameObject.activeSelf && _seats.All(s => s.occupant == null))
                    Car.gameObject.SetActive(false);
                return;
            }
            HoldPeople();
            float dt = Time.deltaTime;
            if (HasFourOrMore)
            {
                Vector3 speed = Speed;
                _roll = (_roll + Vector3.Dot(speed, _main.transform.forward) * dt / (What == What.Clown ? SmallModels.ClownWheel : Models.WheelRadius) * Mathf.Rad2Deg) % 360f;
                float steer = Car.input != null ? Car.input.inputDirection.x * 24f : 0f;
                for (int i = 0; i < (What == What.Btr ? 8 : 4); i++)
                {
                    Transform wheel = _wheels[i];
                    wheel.localPosition = Vector3.Lerp(wheel.localPosition, AnyHub(i, Mathf.Clamp(_pressed[i], 0f, What == What.Btr ? 0.55f : 0.35f)), 12f * dt);
                    // The outer side is on the right; on the left the wheel is turned around.
                    Quaternion turn = Quaternion.Euler(0f, i < 2 ? steer : i < 4 && What == What.Btr ? steer * 0.6f : 0f, 0f);
                    wheel.localRotation = turn * (i % 2 == 0 ? Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-_roll, 0f, 0f) : Quaternion.Euler(_roll, 0f, 0f));
                }
                return;
            }
            if (What != What.Helicopter)
            {
                ShowSmall(dt);
                return;
            }
            Spool = Mathf.MoveTowards(Spool, Driven ? 1f : 0f, dt / (Driven ? Rules.SpoolSeconds : 6f));
            _rotor.localRotation *= Quaternion.Euler(0f, Spool * 1250f * dt, 0f);
            _tail.localRotation *= Quaternion.Euler(Spool * 1900f * dt, 0f, 0f);
            if (Spool > 0.02f)
            {
                if (_sound == null)
                    _sound = Noises.Rotor(Middle);
                Noises.Tune(ref _sound, Middle, 0.35f + 0.65f * Spool, 0.7f * Spool);
            }
            else
                Noises.Stop(ref _sound);
        }

        private void OnDisable() => Noises.Stop(ref _sound);
        private void OnDestroy() => Noises.Stop(ref _sound);

        private void OnCollisionStay(Collision collision)
        {
            if (Gone || !IsMine || collision.contactCount == 0)
                return;
            if (_people.ContainsKey(collision.transform.root))
            {
                LetThrough(collision.transform.root, true);
                return;
            }
            Vector3 way = _main.transform.forward * Input.z;
            if (Vector3.Dot(collision.GetContact(0).normal, way) > -0.3f)
                return;
            _against = collision.collider.name + " of " + collision.transform.root.name + ", layer " + collision.collider.gameObject.layer;
            _againstAt = Time.time;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Gone || !IsMine || Time.time - _crashed < 0.5f || collision.contactCount == 0 || collision.transform.root.GetComponent<Player>() != null)
                return;
            float cost = Rules.Crash(What, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal)));
            if (cost <= 0f)
                return;
            _crashed = Time.time;
            Client.Hit(this, cost, Message.Blow.Crash);
        }
    }

    /// <summary>On every solid part: pointing at the vehicle anywhere is enough to get in.</summary>
    internal sealed class Hatch : Interactable
    {
        internal Vehicle Vehicle;

        public override void Awake() { }
        public override void OnDestroy() { }
        public override void Interact() => Vehicle.Enter();
        // The game's font has no Cyrillic, so the plugin writes the hint itself.
        public override string GetPrompt() => "";
        public override void LookAt() => Client.LooksAt(Vehicle);
        public override void LookAtEnter() { }
        public override void LookAtExit() { }
    }
}
