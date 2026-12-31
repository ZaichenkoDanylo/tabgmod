using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace HungerGames.Race
{
    /// <summary>
    /// How cars drive in a race. The game's cars differ a lot from each other, and all of them are made for fields and
    /// not for a track. Here the game keeps what the springs and wheels do, and speed and steering are the race's own.
    /// </summary>
    internal static class Handling
    {
        private const float Pull = 13f, BoostPull = 34f, Brake = 24f, Turn = 1.75f, DriftTurn = 2.5f, Grip = 6f, DriftGrip = 1.6f, BackSpeed = 8f;

        private sealed class Extra
        {
            internal Rigidbody[] Rigs;
            internal Wheel[] Wheels;
            internal float Height;
            internal Vector3 LastAt, Speed;
            internal float LastTime;
        }

        private static readonly ConditionalWeakTable<Car, Extra> Extras = new ConditionalWeakTable<Car, Extra>();
        private static readonly Action<Car, Vector3> SetReceived = AccessTools.PropertySetter(typeof(Car), nameof(Car.recievedPosition)) is System.Reflection.MethodInfo set
            ? (Action<Car, Vector3>)Delegate.CreateDelegate(typeof(Action<Car, Vector3>), set) : null;

        private static Extra Of(Car car) => Extras.GetValue(car, c => new Extra());

        /// <summary>Takes the car's own engine and steering away, once.</summary>
        internal static void Calm(Car car)
        {
            Extra extra = Of(car);
            if (extra.Rigs != null)
                return;
            extra.Rigs = car.GetComponentsInChildren<Rigidbody>();
            extra.Wheels = car.GetComponentsInChildren<Wheel>();
            // Physics puts a car that stands still to sleep, and a sleeping car doesn't notice the road under its wheels.
            // The game's own cars wake up by their lift, which is taken away below.
            foreach (Rigidbody rig in extra.Rigs)
            {
                rig.sleepThreshold = 0f;
                rig.drag = 0f;
            }
            car.baseForce = car.baseTorque = car.followVel = car.sideDrag = car.lean = car.flatDrag = car.flatFlatDrag = car.flatAngularDrag = 0f;
            // Off a ramp the game's cars almost float; here they come down again soon.
            car.antiGrav = Mathf.Max(0f, -Physics.gravity.y - 18f);
            car.additionalSideDragPerAngle = AnimationCurve.Constant(0f, 180f, 0f);
            // How high the middle is over the lowest point.
            float low = float.MaxValue;
            foreach (Collider part in car.GetComponentsInChildren<Collider>())
                if (!part.isTrigger && part.enabled)
                    low = Mathf.Min(low, part.bounds.min.y);
            extra.Height = low == float.MaxValue ? 1.2f : Mathf.Clamp(car.mainRig.position.y - low, 0.2f, 3f) + 0.25f;
        }

        internal static float Height(Car car) => Of(car).Height > 0f ? Of(car).Height : 1.2f;

        /// <summary>Puts the car and all its parts somewhere else, standing still.</summary>
        internal static void Move(Car car, Vector3 at, Quaternion turned)
        {
            Transform main = car.mainRig.transform;
            Rigidbody[] rigs = Of(car).Rigs ?? car.GetComponentsInChildren<Rigidbody>();
            var places = new Vector3[rigs.Length];
            var turns = new Quaternion[rigs.Length];
            for (int i = 0; i < rigs.Length; i++)
                if (rigs[i] != null)
                {
                    places[i] = main.InverseTransformPoint(rigs[i].transform.position);
                    turns[i] = Quaternion.Inverse(main.rotation) * rigs[i].transform.rotation;
                }
            main.SetPositionAndRotation(at, turned);
            for (int i = 0; i < rigs.Length; i++)
                if (rigs[i] != null)
                {
                    rigs[i].transform.SetPositionAndRotation(main.TransformPoint(places[i]), turned * turns[i]);
                    rigs[i].velocity = rigs[i].angularVelocity = Vector3.zero;
                }
        }

        internal static void Drive(Car car)
        {
            Rigidbody main = car.mainRig;
            float dt = Time.fixedDeltaTime;
            if (main.IsSleeping())
                main.WakeUp();
            Slide(car);
            Vector3 up = main.transform.up, velocity = main.velocity;
            if (Driver.Waits)
            {
                // Springs may settle, but nobody rolls away.
                Push(car, new Vector3(-velocity.x, 0f, -velocity.z));
                main.angularVelocity *= 0.8f;
                return;
            }
            bool spins = Driver.Has(Effect.Spin), slips = Driver.Has(Effect.Slip), boost = Driver.Has(Effect.Boost) || OnPad(), drift = car.input.space;
            float gas = car.input.inputDirection.z, wheel = car.input.inputDirection.x;
            bool grounded = car.groundMultiplier > 0.2f || OverRoad(car);
            Tell(car, grounded, gas);
            if (Driver.Now.Phase == Phase.Over)
                gas = 0f;
            else if (boost)
                gas = 1f;
            if (spins)
                gas = 0f;

            Vector3 ground = grounded ? up : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(main.transform.forward, ground).normalized, right = Vector3.Cross(ground, forward);
            float speed = Vector3.Dot(velocity, forward), aside = Vector3.Dot(velocity, right);
            float top = Driver.Race.Value.TopSpeed * (boost ? 1.4f : 1f) * (Driver.Has(Effect.Slow) ? 0.6f : 1f);

            float wanted = speed;
            if (grounded)
            {
                if (spins)
                    wanted = Mathf.MoveTowards(speed, 0f, 16f * dt);
                else if (gas > 0f)
                    wanted = speed < 0f ? speed + Brake * dt : speed < top ? Mathf.Min(top, speed + (boost ? BoostPull : Pull * (1.15f - 0.6f * speed / top)) * dt) : speed;
                else if (gas < 0f)
                    wanted = speed > 0.5f ? speed - Brake * dt : Mathf.Max(-BackSpeed, speed - Pull * dt);
                else
                    wanted = Mathf.MoveTowards(speed, 0f, 5f * dt);
            }
            if (wanted > top)
                wanted = Mathf.Max(top, wanted - 14f * dt);
            float grip = spins ? 0.6f : slips ? 0.4f : drift ? DriftGrip : Grip;
            float keeps = grounded ? Mathf.Exp(-grip * dt) : 1f;
            Push(car, forward * (wanted - speed) + right * (aside * (keeps - 1f)));

            // Steering: slower at a crawl, turned around in reverse.
            float turning = Vector3.Dot(main.angularVelocity, up), wish;
            if (spins)
                wish = 9f;
            else
            {
                wish = wheel * (drift ? DriftTurn : Turn) * Mathf.Clamp(speed / 7f, -1f, 1f);
                if (slips)
                    wish = wish * 0.25f + Mathf.Sin(Time.time * 7f) * 1.6f;
            }
            float change = Mathf.MoveTowards(turning, wish, (grounded || spins ? 11f : 2.5f) * dt) - turning;
            // Upright, softly on the ground and firmly in the air. Sideways and forwards rolling dies out.
            Vector3 rolling = main.angularVelocity - up * turning;
            Vector3 straighten = Vector3.Cross(up, grounded ? RoadUp() : Vector3.up) * (grounded ? 6f : 10f);
            main.angularVelocity += up * change - rolling * Mathf.Min(1f, 3f * dt) + straighten * dt;
        }

        /// <summary>The wheels don't hold the car back: rolling, braking and grip are all worked out in <see cref="Drive"/>.</summary>
        private static void Slide(Car car)
        {
            foreach (Wheel wheel in Of(car).Wheels)
            {
                if (wheel == null || wheel.collider == null)
                    continue;
                PhysicMaterial tyre = wheel.collider.material;
                tyre.staticFriction = tyre.dynamicFriction = 0f;
                tyre.frictionCombine = PhysicMaterialCombine.Minimum;
            }
        }

        /// <summary>Asks the road itself, because the wheels only notice it when they bump into it.</summary>
        private static bool OverRoad(Car car) =>
            Physics.Raycast(car.mainRig.position + Vector3.up * 0.5f, Vector3.down, 0.5f + Height(car) + 0.15f, 1 << View.GroundLayer, QueryTriggerInteraction.Ignore);

        private static float _told;

        /// <summary>For the log, if a car won't drive: a few lines at the start, and later when gas is given in vain.</summary>
        private static void Tell(Car car, bool grounded, float gas)
        {
            bool stuck = gas > 0f && car.mainRig.velocity.magnitude < 1f;
            if (Time.time - _told < (stuck ? 2f : 20f))
                return;
            _told = Time.time;
            Plugin.Log.LogInfo((stuck ? "The car doesn't move" : "The car") + ": gas " + gas + ", wheel " + car.input.inputDirection.x + ", speed " + car.mainRig.velocity.magnitude.ToString("0.0")
                + ", wheels on the ground " + car.groundMultiplier.ToString("0.00") + ", over the road " + grounded + ", kinematic " + car.mainRig.isKinematic + ", control " + car.input.hasControl
                + ", height " + Height(car).ToString("0.00") + ", gravity " + Physics.gravity.y.ToString("0.0") + ", at " + (car.mainRig.position - Driver.Centre));
        }

        /// <summary>Which way is up on the road where the car is.</summary>
        private static Vector3 RoadUp()
        {
            Track.Slice road = Driver.Track.Around(Driver.Total);
            V3 up = V3.Cross(road.Along, road.Right);
            return new Vector3(up.X, up.Y, up.Z);
        }

        private static bool OnPad()
        {
            float along = Driver.Track.Wrap(Driver.Total);
            foreach (Track.Spot pad in Driver.Track.Pads)
                // It pushes a little beyond its end.
                if (along > pad.Along - Track.PadLong / 2f && along < pad.Along + Track.PadLong / 2f + 14f && (along > pad.Along + Track.PadLong / 2f ? _onPad : Mathf.Abs(Driver.Aside - pad.Aside) < Track.PadWide / 2f + 0.6f))
                    return _onPad = true;
            return _onPad = false;
        }

        private static bool _onPad;

        private static void Push(Car car, Vector3 change)
        {
            foreach (Rigidbody rig in Of(car).Rigs)
                if (rig != null && !rig.isKinematic)
                    rig.velocity += change;
        }

        /// <summary>
        /// The game moves other players' cars towards where they last said to be, and so always shows them a little behind.
        /// This aims at where they are by now.
        /// </summary>
        internal static void Guess(Car car, Vector3 at)
        {
            Extra extra = Of(car);
            float passed = Time.time - extra.LastTime;
            Vector3 way = at - extra.LastAt;
            // The same report can come twice.
            if (way.sqrMagnitude < 1e-6f && passed < 0.25f)
            {
                SetReceived?.Invoke(car, at + extra.Speed * 0.3f);
                return;
            }
            extra.LastAt = at;
            extra.LastTime = Time.time;
            Vector3 speed = passed > 0.02f && passed < 1f ? way / passed : Vector3.zero;
            // Nobody is that fast: put somewhere else.
            extra.Speed = way.magnitude > 15f || speed.magnitude > 80f ? Vector3.zero : Vector3.Lerp(extra.Speed, speed, 0.5f);
            SetReceived?.Invoke(car, at + extra.Speed * 0.3f);
        }
    }
}
