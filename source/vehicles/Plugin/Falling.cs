using System;
using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HungerGames.Vehicles
{
    /// <summary>
    /// What everyone sees of a drop: the vehicle on parachutes with red smoke, a mark on the screen and a dot on the map.
    /// It is only a picture; the real car comes when the server says that it is down.
    /// </summary>
    internal static class Falling
    {
        internal const float Speed = 9f;
        private const float Swing = 5f;
        private static readonly Color Orange = new Color(1f, 0.72f, 0.2f);

        private sealed class Drop
        {
            internal What What;
            internal Vector3 End;
            internal float Lands, DotUntil = float.MaxValue, MarkUntil = float.MaxValue, NextPuff;
            internal Transform Body, Dot;
            internal Vector3 Now;
        }

        private static readonly Dictionary<int, Drop> All = new Dictionary<int, Drop>();
        private static readonly List<Transform> Puffs = new List<Transform>();
        private static MapHandler _map;
        private static bool _noMap;

        internal static void Clear()
        {
            foreach (Drop drop in All.Values)
            {
                Remove(ref drop.Body);
                Remove(ref drop.Dot);
            }
            All.Clear();
            foreach (Transform puff in Puffs)
                if (puff != null)
                    UnityEngine.Object.Destroy(puff.gameObject);
            Puffs.Clear();
        }

        private static void Remove(ref Transform thing)
        {
            if (thing != null)
                UnityEngine.Object.Destroy(thing.gameObject);
            thing = null;
        }

        internal static void Begin(Thing thing, float seconds)
        {
            End(thing);
            if (All.TryGetValue(thing.Car, out Drop old))
                Remove(ref old.Dot);
            var drop = new Drop { What = thing.What, End = new Vector3(thing.X, thing.Y - Rules.Middle(thing.What), thing.Z), Lands = Time.time + seconds };
            drop.Body = new GameObject("HG_Falling").transform;
            drop.Body.rotation = Quaternion.Euler(0f, thing.Turn, 0f);
            if (thing.What == What.Btr)
            {
                Look.Build("BtrHull", Models.Btr, drop.Body);
                for (int i = 0; i < 8; i++)
                    Look.Build("BtrWheel", Models.Wheel, drop.Body, Vehicle.Hub(i, 0f)).localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 180f : 0f, 0f);
            }
            else
            {
                Look.Build("HeliBody", Models.Helicopter, drop.Body);
                Look.Build("HeliRotor", Models.Rotor, drop.Body, new Vector3(Models.Mast.X, Models.Mast.Y, Models.Mast.Z));
                Look.Build("HeliTail", Models.TailRotor, drop.Body, new Vector3(Models.TailHub.X, Models.TailHub.Y, Models.TailHub.Z));
                Vehicle.Show(Vehicle.Loads(drop.Body), thing.Rockets, thing.Missiles);
            }
            Look.Build("Parachutes", Models.Parachutes, drop.Body, new Vector3(0f, thing.What == What.Btr ? 2.3f : 3.1f, 0f));
            All[thing.Car] = drop;
            Move(drop);
        }

        /// <summary>It is down. The dot stays a while, so that those far away can come.</summary>
        internal static void End(Thing thing)
        {
            if (!All.TryGetValue(thing.Car, out Drop drop))
                return;
            Remove(ref drop.Body);
            drop.Now = drop.End;
            drop.MarkUntil = Time.time + (thing.Hull > 0f ? 10f : 0f);
            drop.DotUntil = Time.time + (thing.Hull > 0f ? 120f : 0f);
        }

        private static void Move(Drop drop)
        {
            float left = Mathf.Max(0f, drop.Lands - Time.time);
            drop.Now = drop.End + Vector3.up * (left * Speed);
            float swing = Mathf.Sin(Time.time * 1.1f) * Mathf.Min(Swing, left * 2f);
            drop.Body.SetPositionAndRotation(drop.Now, Quaternion.Euler(swing, drop.Body.eulerAngles.y, swing * 0.6f));
        }

        internal static void Update()
        {
            for (int i = Puffs.Count - 1; i >= 0; i--)
            {
                Transform puff = Puffs[i];
                if (puff != null)
                {
                    puff.localScale += Vector3.one * (0.8f * Time.deltaTime);
                    puff.position += Vector3.up * (0.6f * Time.deltaTime);
                    if (puff.localScale.x < 2.6f)
                        continue;
                    UnityEngine.Object.Destroy(puff.gameObject);
                }
                Puffs.RemoveAt(i);
            }
            if (All.Count == 0)
                return;
            foreach (int over in All.Where(a => Time.time > a.Value.DotUntil).Select(a => a.Key).ToList())
            {
                Drop drop = All[over];
                Remove(ref drop.Dot);
                All.Remove(over);
            }
            foreach (Drop drop in All.Values)
            {
                if (drop.Body != null)
                {
                    Move(drop);
                    if (Time.time > drop.NextPuff)
                    {
                        drop.NextPuff = Time.time + 0.25f;
                        Smoke(drop.Now + UnityEngine.Random.insideUnitSphere * 0.6f, 0.6f, true);
                    }
                }
                OnMap(drop);
            }
        }

        /// <summary>One puff that swells and is gone; red, or white behind a rocket.</summary>
        internal static void Smoke(Vector3 at, float size, bool red)
        {
            if (Puffs.Count > 150)
                return;
            Transform puff = red ? Look.Build("Puff", () => Models.Puff(), null) : Look.Build("WhitePuff", () => Models.Puff(Paint.White), null);
            puff.position = at;
            puff.rotation = UnityEngine.Random.rotation;
            puff.localScale = Vector3.one * size;
            Puffs.Add(puff);
        }

        /// <summary>A copy of the game's own mark of a player.</summary>
        private static void OnMap(Drop drop)
        {
            if (_noMap)
                return;
            try
            {
                if (_map == null)
                    _map = UnityEngine.Object.FindObjectOfType<MapHandler>();
                if (_map == null)
                    return;
                if (drop.Dot == null)
                {
                    drop.Dot = UnityEngine.Object.Instantiate(_map.playerBalls[0].gameObject, _map.playerBalls[0].parent).transform;
                    drop.Dot.gameObject.SetActive(true);
                    foreach (Image image in drop.Dot.GetComponentsInChildren<Image>(true))
                        image.color = Orange;
                    foreach (TextMeshProUGUI text in drop.Dot.GetComponentsInChildren<TextMeshProUGUI>(true))
                    {
                        // The game's font has no Cyrillic.
                        text.text = drop.What == What.Btr ? "BTR" : "HELI";
                        text.color = Orange;
                    }
                }
                drop.Dot.localPosition = new Vector3(drop.Now.x, drop.Now.z, 0f) * (_map.mapScale * _map.mapRescale);
            }
            catch (Exception e)
            {
                _noMap = true;
                Plugin.Log.LogWarning("Drops aren't shown on the map: " + e.Message);
            }
        }

        internal static void Draw()
        {
            Camera camera = Camera.main;
            if (All.Count == 0 || camera == null)
                return;
            foreach (Drop drop in All.Values)
            {
                if (Time.time > drop.MarkUntil)
                    continue;
                Vector3 seen = camera.WorldToViewportPoint(drop.Now + Vector3.up * 3f);
                if (seen.z < 0f)
                    seen = new Vector3(1f - seen.x, 0f, 1f);
                var at = new Vector2(Mathf.Clamp(seen.x, 0.05f, 0.95f) * Screen.width, (1f - Mathf.Clamp(seen.y, 0.12f, 0.92f)) * Screen.height);
                Pen.Text(Texts.Name(drop.What) + ", " + Mathf.RoundToInt(Vector3.Distance(camera.transform.position, drop.Now)) + " м", at, 20, Orange);
            }
        }
    }
}
