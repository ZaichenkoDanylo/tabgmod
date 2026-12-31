using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>What the server tells everyone about the hot potato and the things one uses from the bag.</summary>
    public struct TrickNote
    {
        public const byte Kind = 11, WishKind = 12;
        /// <summary>What happens: the potato has a (new) holder, it is gone, it goes off; a potion gave a curse or a blessing; chili; a box over someone and off again.</summary>
        public const byte Potato = 1, PotatoGone = 2, PotatoBoom = 3, Curse = 4, Blessing = 5, Chili = 6, Box = 7, BoxOff = 8;
        /// <summary>Things that last a while. Each ends with the number after it.</summary>
        public const byte Hex = 9, HexOff = 10, Energy = 11, EnergyOff = 12, Balloon = 13, BalloonOff = 14, Shoes = 15, ShoesOff = 16, Shell = 17, ShellOff = 18;
        /// <summary>Things of a moment: a sneeze, a cat with a bomb, a pigeon that has seen who shot, a star, a dance, a cupcake that takes a curse away.</summary>
        public const byte Sneeze = 19, Gift = 20, Pigeon = 21, Star = 22, Dance = 23, Holy = 24;
        /// <summary>In place of a player: the server takes that only while the things are being tried out.</summary>
        public const byte Nobody = byte.MaxValue;
        private const int Length = 11;

        public byte What, Player;
        /// <summary>The number of the curse or blessing in the game's list, of a curse of ours, or of the other player.</summary>
        public int Which;
        public float Seconds;

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Kind); w.Write(What); w.Write(Player); w.Write(Which); w.Write(Seconds);
            }
            return stream.ToArray();
        }

        public static bool TryRead(byte[] data, out TrickNote n)
        {
            n = default(TrickNote);
            if (data == null || data.Length != Length || data[0] != Kind || data[1] < Potato || data[1] > Holy)
                return false;
            n.What = data[1];
            n.Player = data[2];
            n.Which = BitConverter.ToInt32(data, 3);
            n.Seconds = BitConverter.ToSingle(data, 7);
            return n.Which >= 0 && n.Seconds >= 0f && n.Seconds <= 600f;
        }

        /// <summary>From a player to the server: my potato or doll reached this one, my box is off, I am in my shell or out of it, I have to sneeze.</summary>
        public static byte[] WriteWish(byte what, byte player) => new[] { WishKind, what, player };
        public static bool IsWish(byte[] data) => data != null && data.Length == 3 && data[0] == WishKind && (data[1] == Potato || data[1] == BoxOff || data[1] == Hex || data[1] == Shell || data[1] == ShellOff || data[1] == Sneeze);
    }

    /// <summary>The rules of the potato and the box, apart from the game.</summary>
    public sealed class Tricks
    {
        /// <summary>Seconds: how long the potato ticks, how long a new holder can't be rid of it, and how long they have at least.</summary>
        public const float Ticks = 45f, Sticks = 1f, Least = 6f, BoxLasts = 90f;

        private sealed class Hot { internal float Until, Since; }

        private readonly Dictionary<byte, Hot> _potatoes = new Dictionary<byte, Hot>();
        private readonly Dictionary<byte, float> _boxes = new Dictionary<byte, float>();

        /// <summary>What lasts a while: whose it is, what it is, and until when.</summary>
        private readonly Dictionary<(byte Player, byte What, int Which), float> _spells = new Dictionary<(byte, byte, int), float>();

        public bool HasSpell(byte player, byte what, int which = 0) => _spells.ContainsKey((player, what, which));

        public TrickNote Begin(byte player, byte what, int which, float seconds, float now)
        {
            _spells[(player, what, which)] = now + seconds;
            return new TrickNote { What = what, Player = player, Which = which, Seconds = seconds };
        }

        public IEnumerable<TrickNote> End(byte player, byte what, int which = 0)
        {
            if (_spells.Remove((player, what, which)))
                yield return new TrickNote { What = (byte)(what + 1), Player = player, Which = which };
        }

        /// <summary>Takes one bad thing away, the potato first.</summary>
        public List<TrickNote> Cure(byte player)
        {
            var notes = new List<TrickNote>();
            if (_potatoes.Remove(player))
                notes.Add(new TrickNote { What = TrickNote.PotatoGone, Player = player });
            else
                foreach (int which in _spells.Keys.Where(k => k.Player == player && k.What == TrickNote.Hex).Select(k => k.Which).Take(1).ToArray())
                    notes.AddRange(End(player, TrickNote.Hex, which));
            return notes;
        }

        public bool HasPotato(byte player) => _potatoes.ContainsKey(player);
        public bool HasBox(byte player) => _boxes.ContainsKey(player);

        public IEnumerable<TrickNote> Give(byte player, float now)
        {
            if (HasPotato(player))
                yield break;
            _potatoes[player] = new Hot { Until = now + Ticks, Since = now };
            yield return new TrickNote { What = TrickNote.Potato, Player = player, Seconds = Ticks };
        }

        public IEnumerable<TrickNote> Hide(byte player, float now)
        {
            _boxes[player] = now + BoxLasts;
            yield return new TrickNote { What = TrickNote.Box, Player = player, Seconds = BoxLasts };
        }

        public IEnumerable<TrickNote> Unhide(byte player)
        {
            if (_boxes.Remove(player))
                yield return new TrickNote { What = TrickNote.BoxOff, Player = player };
        }

        /// <summary>One player hurts another. "Rivals" says that they aren't in one team.</summary>
        public List<TrickNote> Hit(byte attacker, byte victim, bool rivals, float now)
        {
            var notes = new List<TrickNote>();
            if (attacker == victim)
                return notes;
            notes.AddRange(Unhide(attacker));
            notes.AddRange(Unhide(victim));
            if (_spells.Remove((victim, TrickNote.Balloon, 0)))
                notes.Add(new TrickNote { What = TrickNote.BalloonOff, Player = victim, Which = 1 });
            if (!rivals || !_potatoes.TryGetValue(attacker, out Hot hot) || now < hot.Since + Sticks || HasPotato(victim))
                return notes;
            _potatoes.Remove(attacker);
            hot.Since = now;
            hot.Until = Math.Max(hot.Until, now + Least);
            _potatoes[victim] = hot;
            notes.Add(new TrickNote { What = TrickNote.PotatoGone, Player = attacker });
            notes.Add(new TrickNote { What = TrickNote.Potato, Player = victim, Seconds = hot.Until - now });
            return notes;
        }

        /// <summary>"Fit": there, alive and on their feet. "Free": also not in a car or a duel, where a box makes no sense.</summary>
        public List<TrickNote> Tick(float now, Func<byte, bool> fit, Func<byte, bool> free)
        {
            var notes = new List<TrickNote>();
            foreach (byte player in _potatoes.Keys.ToArray())
            {
                bool here = fit(player);
                if (here && now < _potatoes[player].Until)
                    continue;
                _potatoes.Remove(player);
                notes.Add(new TrickNote { What = here ? TrickNote.PotatoBoom : TrickNote.PotatoGone, Player = player });
            }
            foreach (byte player in _boxes.Keys.ToArray())
                if (now >= _boxes[player] || !free(player))
                    notes.AddRange(Unhide(player));
            foreach (var spell in _spells.Keys.ToArray())
                if (now >= _spells[spell] || !fit(spell.Player) || spell.What == TrickNote.Balloon && !free(spell.Player))
                    notes.AddRange(End(spell.Player, spell.What, spell.Which));
            return notes;
        }
    }

    /// <summary>The server's side.</summary>
    internal static class TrickServer
    {
        private const float Reach = 130f, Flight = 10f, PotionLasts = 30f;
        private static Tricks _tricks = new Tricks();
        /// <summary>Who threw what, and when: nobody gets a potato or a curse without that.</summary>
        private static readonly Dictionary<(byte, int), float> Thrown = new Dictionary<(byte, int), float>();
        private static readonly Dictionary<(byte, byte), float> Rests = new Dictionary<(byte, byte), float>();
        private static int _trials;
        private static readonly List<TrickNote> News = new List<TrickNote>();
        private static List<TrickNote> _draw;

        internal static void Clear()
        {
            _tricks = new Tricks();
            Thrown.Clear();
            Rests.Clear();
            News.Clear();
            _draw = null;
        }

        internal static void WasThrown(byte player, byte[] message)
        {
            News.AddRange(_tricks.Unhide(player));
            int item = message != null && message.Length >= 5 ? BitConverter.ToInt32(message, 1) : 0;
            if (item == Extras.HotPotato || item == Extras.CursedDoll)
                Thrown[(player, item)] = Time.time;
        }

        internal static bool Wears(TABGPlayerServer player, int blessing) => player != null && Array.IndexOf(player.GetBlessings(), blessing) >= 0;

        /// <summary>True once in so many seconds.</summary>
        private static bool Rested(byte player, byte what, float seconds)
        {
            if (Rests.TryGetValue((player, what), out float until) && Time.time < until)
                return false;
            Rests[(player, what)] = Time.time + seconds;
            return true;
        }

        internal static void Wish(GameRoom room, byte sender, byte what, byte whom)
        {
            if (what == TrickNote.BoxOff)
            {
                News.AddRange(_tricks.Unhide(sender));
                return;
            }
            if (room == null || !Extras.Allowed)
                return;
            TABGPlayerServer thrower = room.FindPlayer(sender);
            if (what == TrickNote.ShellOff)
            {
                News.AddRange(_tricks.End(sender, TrickNote.Shell));
                return;
            }
            if (what == TrickNote.Shell)
            {
                if (Duel.Fit(thrower) && !thrower.IsInsideCar && Wears(thrower, Extras.Turtle) && !_tricks.HasSpell(sender, TrickNote.Shell))
                    News.Add(_tricks.Begin(sender, TrickNote.Shell, 0, 600f, Time.time));
                return;
            }
            if (what == TrickNote.Sneeze)
            {
                if (_tricks.HasSpell(sender, TrickNote.Hex, Hexes.Allergy) && Rested(sender, what, 2f))
                    News.Add(new TrickNote { What = TrickNote.Sneeze, Player = sender });
                return;
            }
            var thing = (sender, what == TrickNote.Hex ? Extras.CursedDoll : Extras.HotPotato);
            if (!Thrown.TryGetValue(thing, out float at) || Time.time > at + Flight)
                return;
            Thrown.Remove(thing);
            // Alone on the server one gets one's own potato, to see it.
            bool trial = whom == TrickNote.Nobody && Plugin.GiveAll.Value;
            TABGPlayerServer victim = trial ? thrower : room.FindPlayer(whom);
            if (thrower == null || !Duel.Fit(victim) || !victim.HasDropped)
                return;
            if (!trial && (thrower.GroupIndex == victim.GroupIndex || Vector3.Distance(thrower.PlayerPosition, victim.PlayerPosition) > Reach || !Duel.MayHurt(thrower, victim)))
                return;
            if (what == TrickNote.Hex)
                // Alone one wants to see them all, one after the other.
                Curse(victim.PlayerIndex, trial ? 1 + _trials++ % Hexes.Count : 0);
            else
                News.AddRange(_tricks.Give(victim.PlayerIndex, Time.time));
        }

        /// <summary>One of our curses; 0 is any that this player doesn't have yet.</summary>
        internal static bool Curse(byte player, int which, float seconds = 0f)
        {
            if (which == 0)
            {
                int[] left = Enumerable.Range(1, Hexes.Count).Where(i => !_tricks.HasSpell(player, TrickNote.Hex, i)).ToArray();
                if (left.Length == 0)
                    return false;
                which = left[UnityEngine.Random.Range(0, left.Length)];
            }
            News.Add(_tricks.Begin(player, TrickNote.Hex, which, seconds > 0f ? seconds : Hexes.Lasts(which), Time.time));
            return true;
        }

        internal static void WasUsed(ServerClient world, TABGPlayerServer player, int item)
        {
            byte index = player.PlayerIndex;
            if (item == Extras.Potion)
            {
                // Now and then it is one of ours, which lasts as long as it does from a doll.
                if (UnityEngine.Random.value < 0.2f && Curse(index, 0))
                    return;
                TrickNote? drawn = Draw();
                if (drawn == null)
                    return;
                TrickNote note = drawn.Value;
                note.Player = index;
                note.Seconds = PotionLasts;
                News.Add(note);
            }
            else if (item == Extras.Chili)
                News.Add(new TrickNote { What = TrickNote.Chili, Player = index, Seconds = Breath.Lasts });
            else if (item == Extras.Box)
                News.AddRange(_tricks.Hide(index, Time.time));
            else if (item == Extras.EnergyDrink)
                News.Add(_tricks.Begin(index, TrickNote.Energy, 0, EnergyRush.Fast + EnergyRush.Slow, Time.time));
            else if (item == Extras.Balloon)
                News.Add(_tricks.Begin(index, TrickNote.Balloon, 0, HeliumBalloon.Lasts, Time.time));
            else if (item == Extras.SuperShoes)
                News.Add(_tricks.Begin(index, TrickNote.Shoes, 0, SuperShoes.Lasts, Time.time));
            else if (item == Extras.Cupcake)
            {
                List<TrickNote> cured = _tricks.Cure(index);
                News.AddRange(cured);
                bool helped = cured.Count > 0;
                List<int> curses = player.GetCurses();
                if (!helped && curses != null && curses.Count > 0 && curses[curses.Count - 1] is int curse && curse >= 0 && curse < byte.MaxValue)
                {
                    // As the game's own altar does it, only without the souls.
                    player.RemoveCurse(curse);
                    world.SendMessageToClients(EventCode.CurseCleansed, new[] { index, (byte)curse }, byte.MaxValue, true);
                    helped = true;
                }
                News.Add(new TrickNote { What = TrickNote.Holy, Player = index, Which = helped ? 1 : 0 });
            }
        }

        internal static bool IsSafe(TABGPlayerServer player) => player != null && _tricks.HasSpell(player.PlayerIndex, TrickNote.Shoes);

        /// <summary>Somebody goes down. The things are those they had until then.</summary>
        internal static void WasBeaten(ServerClient world, TABGPlayerServer victim, TABGPlayerServer killer, bool gift)
        {
            if (!Extras.Allowed || victim == null || killer == null || killer == victim || killer.GroupIndex == victim.GroupIndex)
                return;
            byte who = killer.PlayerIndex;
            if (gift && Duel.Fit(killer) && !Duel.Has(victim.PlayerIndex))
                News.Add(new TrickNote { What = TrickNote.Gift, Player = victim.PlayerIndex, Which = who });
            if (Wears(killer, Extras.Dance))
                News.Add(new TrickNote { What = TrickNote.Dance, Player = who });
            if (!Wears(killer, Extras.StarHour))
                return;
            News.Add(new TrickNote { What = TrickNote.Star, Player = victim.PlayerIndex, Which = who });
            Loot[] prize = Extras.Ordinary != null ? Extras.Ordinary.GetWeaponToSpawn() : null;
            if (prize == null)
                return;
            for (int i = 0; i < prize.Length; i++)
                if (prize[i].loot != null && prize[i].loot.GetComponent<Pickup>() is Pickup thing)
                    Plugin.Drop(world, world.GameRoomReference, thing.m_itemIndex, Mathf.Max(1, prize[i].quanitity), victim.PlayerPosition + Quaternion.Euler(0f, 120f * i, 0f) * Vector3.forward * 0.5f);
        }

        internal static void WasHit(TABGPlayerServer attacker, TABGPlayerServer victim)
        {
            if (attacker == null || !Duel.Fit(victim))
                return;
            if (attacker != victim && Wears(victim, Extras.Pigeon) && Rested(victim.PlayerIndex, TrickNote.Pigeon, 1.5f))
                News.Add(new TrickNote { What = TrickNote.Pigeon, Player = victim.PlayerIndex, Which = attacker.PlayerIndex });
            News.AddRange(_tricks.Hit(attacker.PlayerIndex, victim.PlayerIndex, attacker.GroupIndex != victim.GroupIndex, Time.time));
        }

        internal static void Tick(ServerClient world)
        {
            GameRoom room = world.GameRoomReference;
            if (room == null)
                return;
            News.AddRange(_tricks.Tick(Time.time, i => Duel.Fit(room.FindPlayer(i)), i => room.FindPlayer(i) is TABGPlayerServer p && Duel.Fit(p) && !p.IsInsideCar && !Duel.Has(i)));
            if (News.Count == 0)
                return;
            TrickNote[] news = News.ToArray();
            News.Clear();
            foreach (TrickNote note in news)
                world.SendMessageToClients((EventCode)Catch.EventCode, note.Write(), byte.MaxValue, true);
        }

        /// <summary>A curse or a blessing, each as likely as the other.</summary>
        private static TrickNote? Draw()
        {
            if (_draw == null)
            {
                _draw = new List<TrickNote>();
                CurseDatabase all = CurseDatabase.Instance;
                for (int i = 0; all != null && i < all.CurseCount; i++)
                    if (Lottery.Takes(all.GetCurseDataEntry(i).curse, true))
                        _draw.Add(new TrickNote { What = TrickNote.Curse, Which = i });
                for (int i = 0; all != null && i < all.BlessingCount; i++)
                    if (Lottery.Takes(all.GetBlessingDataEntry(i).curse, false))
                        _draw.Add(new TrickNote { What = TrickNote.Blessing, Which = i });
                Plugin.Log.LogInfo("Lottery Potion: " + _draw.Count(n => n.What == TrickNote.Curse) + " curses and " + _draw.Count(n => n.What == TrickNote.Blessing) + " blessings.");
            }
            if (_draw.Count == 0)
                return null;
            byte kind = UnityEngine.Random.value < 0.5f ? TrickNote.Curse : TrickNote.Blessing;
            TrickNote[] some = _draw.Where(n => n.What == kind).ToArray();
            if (some.Length == 0)
                some = _draw.ToArray();
            return some[UnityEngine.Random.Range(0, some.Length)];
        }
    }

    /// <summary>What a potion may give: only what can be taken back after half a minute without a trace.</summary>
    internal static class Lottery
    {
        internal static bool Takes(Curse curse, bool bad)
        {
            // These hang the game itself, which is no fun.
            if (curse == null || curse is Curse_FreezeFrames || curse is Curse_LowFrameRate || curse is Curse_EnterEscMenu)
                return false;
            if (!(curse is Blessing_CharacterStats stats))
                return bad && (curse is Curse_NoJump || curse is Curse_RandomShooting || curse is Curse_LookRight || curse is Curse_VaryingSensitivity || curse is Curse_RubberBanding || curse is Curse_FloorIsLava);
            CharacterStatMods s = stats.statMods;
            // More or less health for a while would be healing or death; and nothing can be divided by zero when it is taken back.
            return s != null && s.healthAdd == 0f && s.healthMultiplier == 1f && Changes(s) && Factors(s).All(f => f > 0.001f && !float.IsInfinity(f));
        }

        /// <summary>Half a minute of better healing would go unnoticed.</summary>
        private static bool Changes(CharacterStatMods s) => s.speedMultiplier != 1f || s.jumpMultiplier != 1f || s.extraJumps != 0 || s.gravityMultiplier != 1f || s.recoilMultiplier != 1f
            || s.sizeMultiplier != 1f || s.bulletSpeedMultiplier != 1f || s.fireRateMultiplier != 1f || s.spreadMultiplier != 1f || s.magSizeMultiplier != 1f || s.reloadSpeedMultiplier != 1f
            || s.spreadAdd != 0f || s.movementSpeedAdd != 0f || s.lifeStealAdd != 0f || s.regenerationAdd != 0f;

        private static float[] Factors(CharacterStatMods s) => new[]
        {
            s.speedMultiplier, s.jumpMultiplier, s.gravityMultiplier, s.recoilMultiplier, s.healingMultipier, s.healingSpeedMultipier, s.knockbackMultiplier, s.selfKnockbackMultiplier,
            s.sizeMultiplier, s.bulletSpeedMultiplier, s.fireRateMultiplier, s.spreadMultiplier, s.stoppingPowerMultiplier, s.magSizeMultiplier, s.reloadSpeedMultiplier, s.bulletDmgMultiplier
        };
    }

    /// <summary>A thing from the bag is used up: the game does that as for a bandage, and here follows what ours do.</summary>
    [HarmonyPatch(typeof(RequestHealingCommand), nameof(RequestHealingCommand.Run))]
    internal static class SomethingIsUsed
    {
        private static void Prefix(byte[] msgData, ServerClient world, out KeyValuePair<TABGPlayerServer, int> __state)
        {
            __state = default(KeyValuePair<TABGPlayerServer, int>);
            if (msgData == null || msgData.Length < 5)
                return;
            int item = BitConverter.ToInt32(msgData, 1);
            TABGPlayerServer player = Extras.IsTreat(item) ? world.GameRoomReference?.FindPlayer(msgData[0]) : null;
            if (Duel.Fit(player) && player.HasLoot(item) > 0)
                __state = new KeyValuePair<TABGPlayerServer, int>(player, item);
        }

        private static void Postfix(ServerClient world, KeyValuePair<TABGPlayerServer, int> __state)
        {
            if (__state.Key != null)
                TrickServer.WasUsed(world, __state.Key, __state.Value);
        }
    }

    /// <summary>For other plugins, on the server and only in Standard+: our own curses.</summary>
    public static class Hexes
    {
        public const int Cat = 1, Goose = 2, Upside = 3, Leak = 4, Allergy = 5, Ice = 6, Clown = 7, Count = 7;

        /// <returns>False if the player has them all, or in another mode.</returns>
        public static bool Give(byte player, int which = 0) => Extras.Allowed && which >= 0 && which <= Count && TrickServer.Curse(player, which);

        /// <summary>The same for as long as you say, from 1 to 600 seconds. If the player has that curse already, the time begins anew.</summary>
        public static bool GiveFor(byte player, int which, float seconds) =>
            Extras.Allowed && which >= 0 && which <= Count && seconds >= 1f && seconds <= 600f && TrickServer.Curse(player, which, seconds);

        /// <summary>Seconds, if nobody says otherwise.</summary>
        public static float Lasts(int which) => which == Cat ? 240f : which == Clown ? 90f : which == Leak ? 60f : which == Ice ? 45f : 75f;

        public static string Name(int which)
        {
            switch (which)
            {
                case Cat: return "Котик на екрані";
                case Goose: return "Гуска-переслідувачка";
                case Upside: return "Світ догори дриґом";
                case Leak: return "Дірява кишеня";
                case Allergy: return "Алергія на порох";
                case Ice: return "Ковзанка";
                case Clown: return "Клоунські черевики";
                default: return "Прокляття";
            }
        }
    }

    /// <summary>Whoever is knocked down, once each time.</summary>
    [HarmonyPatch(typeof(PlayerDeadWithDownBehaviourCommand), nameof(PlayerDeadWithDownBehaviourCommand.Run))]
    internal static class SomebodyIsBeaten
    {
        private static void Prefix(TABGPlayerServer victimPlayer, out int __state) =>
            __state = victimPlayer == null || victimPlayer.IsDowned ? 0 : TrickServer.Wears(victimPlayer, Extras.FarewellGift) ? 2 : 1;

        // Afterwards, because a duellist is home again by then.
        private static void Postfix(ServerClient world, TABGPlayerServer victimPlayer, TABGPlayerServer damagerPlayer, int __state)
        {
            if (__state == 0)
                return;
            try
            {
                TrickServer.WasBeaten(world, victimPlayer, damagerPlayer, __state == 2);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }
    }

    /// <summary>The magnet reaches a little further than an arm, but only for ammunition.</summary>
    [HarmonyPatch(typeof(RequestPickupCommand), "CanPickUpGun")]
    internal static class MagnetReaches
    {
        private static void Postfix(TABGPlayerServer player, NetworkGun gun, ref bool __result)
        {
            if (__result || !TrickServer.Wears(player, Extras.Magnet) || !LootDatabase.Instance.HasDataEntry(gun.UniqueIdentifier))
                return;
            Pickup thing = LootDatabase.Instance.GetDataEntry(gun.UniqueIdentifier).pickup;
            __result = thing != null && thing.weaponType == Pickup.WeaponType.Ammo && Vector3.Distance(player.PlayerPosition, gun.Position) < Pull.Reach + 4f;
        }
    }
}
