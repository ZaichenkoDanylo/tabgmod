using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>Those who sit in a vehicle: where, and that they don't stand in its way.</summary>
    internal sealed partial class Vehicle
    {
        /// <summary>Where the hips are, seen from the point that the game puts on the seat. Measured on whoever sits, and kept as the first guess for the next.</summary>
        private static Vector3 _hip = new Vector3(0f, -0.5f, 0f);
        private const float Forgets = 1.5f;

        /// <summary>Who sits here or has just left, and when they were last seen in a seat.</summary>
        private readonly Dictionary<Transform, float> _people = new Dictionary<Transform, float>();
        private float _nextPeople, _againstAt = -1f;
        private string _against;
        private bool _toldHip;
        private Collider[] _solids;
        private Vector3[] _restAt;
        private Quaternion[] _restTurn;

        /// <summary>The unseen wheels and doors come off their joints. They are carried along instead, so they can't hold the vehicle back.</summary>
        private void Loosen()
        {
            foreach (Seat seat in Car.GetComponentsInChildren<Seat>(true))
                seat.door = null;
            // A door asks for its joint.
            foreach (CarDoor door in Car.GetComponentsInChildren<CarDoor>(true))
            {
                door.enabled = false;
                DestroyImmediate(door);
            }
            foreach (Joint joint in Car.GetComponentsInChildren<Joint>(true))
                DestroyImmediate(joint);
            _others = Car.GetComponentsInChildren<Rigidbody>(true).Where(r => r != _main).ToArray();
            Transform main = _main.transform;
            Quaternion back = Quaternion.Inverse(main.rotation);
            _restAt = _others.Select(r => back * (r.transform.position - main.position)).ToArray();
            _restTurn = _others.Select(r => back * r.transform.rotation).ToArray();
        }

        /// <summary>
        /// The game holds everyone who sits quite still, like a wall, and puts them on the seat again every frame. Its own cars
        /// are hollow; ours are solid boxes, and would be stopped by their own driver.
        /// </summary>
        private void HoldPeople()
        {
            bool check = Time.time > _nextPeople;
            if (check)
                _nextPeople = Time.time + 0.25f;
            for (int i = 0; i < _seats.Length; i++)
            {
                Seat seat = _seats[i];
                if (seat.occupant == null)
                    continue;
                Transform root = seat.occupant.root;
                bool isNew = !_people.ContainsKey(root);
                _people[root] = Time.time;
                // Again and again, because they may take another weapon in their hands.
                if (isNew || check)
                    LetThrough(root, true);
                PutHips(seat, _places[i]);
            }
            if (!check || _people.Count == 0)
                return;
            foreach (Transform root in _people.Where(p => p.Key == null || Time.time - p.Value > Forgets).Select(p => p.Key).ToList())
            {
                _people.Remove(root);
                if (root != null)
                    LetThrough(root, false);
            }
        }

        private void LetThrough(Transform root, bool through)
        {
            if (_solids == null)
                _solids = _body.GetComponentsInChildren<Collider>(true);
            foreach (Collider part in root.GetComponentsInChildren<Collider>(true))
                foreach (Collider solid in _solids)
                    if (solid != null && part != solid)
                        Physics.IgnoreCollision(solid, part, through);
        }

        /// <summary>Moves the seat so that the hips come to the right place, wherever the game has them.</summary>
        private void PutHips(Seat seat, Vector3 place)
        {
            if (!seat.transform.IsChildOf(_body))
                return;
            var sitting = seat.occupant.GetComponent<Sitting>();
            Transform body = seat.occupant.Find("Body");
            Hip hip = seat.occupant.GetComponentInChildren<Hip>();
            // Right after sitting down the body isn't there yet.
            if (sitting == null || !sitting.isSeated || sitting.sinceLeftSeat < 0.2f || body == null || hip == null || Quaternion.Angle(body.rotation, seat.transform.rotation) > 45f)
                return;
            Vector3 now = Quaternion.Inverse(body.rotation) * (hip.transform.position - body.position);
            if (now.magnitude > 4f)
                return;
            _hip = Vector3.Lerp(_hip, now, 1f - Mathf.Exp(-12f * Time.deltaTime));
            seat.transform.position = _body.position + _main.transform.rotation * place - seat.transform.rotation * _hip;
            if (_toldHip || (_hip - now).magnitude > 0.05f)
                return;
            _toldHip = true;
            Plugin.Log.LogInfo(What + " " + Number + ": the hips are at " + now + " from the seat, wanted at " + place + ", at " + _body.InverseTransformPoint(hip.transform.position) + " now.");
        }
    }
}
