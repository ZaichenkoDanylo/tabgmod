using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>One line in the menu of the cursed tablet.</summary>
    public struct CurseOffer
    {
        /// <summary>The number in the game's list, or from Ours on one of the weapons plugin's.</summary>
        public byte Code;
        public ushort Seconds;
        public string Title;
    }

    public static class CurseTexts
    {
        /// <summary>The worse, the shorter. By the game's own English name, because its list differs between versions.</summary>
        public static CurseOffer Of(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            Func<string, bool> has = n.Contains;
            if (has("gravity")) return Offer("Важка гравітація", 30);
            if (has("mag")) return Offer("Малий магазин", 45);
            if (has("bullet")) return Offer("Повільні кулі", 45);
            if (has("reload")) return Offer("Довга перезарядка", 45);
            if (has("medic") || has("heal")) return Offer("Повільні аптечки", 90);
            if (has("recoil")) return Offer("Сильна віддача", 45);
            if (has("spread")) return Offer("Криві кулі", 45);
            if (has("jump")) return Offer("Низькі стрибки", 60);
            if (has("gun") || has("fire")) return Offer("Повільна зброя", 30);
            if (has("big")) return Offer("Велетень", 60);
            return Offer(string.IsNullOrEmpty(name) ? "Прокляття" : name, 30);
        }

        public static CurseOffer Offer(string title, int seconds) => new CurseOffer { Title = title, Seconds = (ushort)seconds };

        public static string News(string victim, string title, float seconds, bool mine) =>
            (mine ? "Тебе прокляли: " : "Гравця " + victim + " прокляли: ") + title + ", " + Mathf.RoundToInt(seconds) + " с";
    }

    /// <summary>On the server: every curse that can be given for a while, the game's and those of the weapons plugin.</summary>
    internal static class Curses
    {
        internal const byte Ours = 200;
        private static List<CurseOffer> _all;
        private static readonly Dictionary<KeyValuePair<byte, byte>, float> Running = new Dictionary<KeyValuePair<byte, byte>, float>();
        private static Func<byte, int, float, bool> _give;

        internal static void Clear()
        {
            _all = null;
            Running.Clear();
        }

        /// <summary>The mildest first.</summary>
        internal static List<CurseOffer> All()
        {
            if (_all != null)
                return _all;
            var all = new List<CurseOffer>();
            CurseDatabase game = CurseDatabase.Instance;
            for (int i = 0; game != null && i < Mathf.Min(game.CurseCount, Ours); i++)
            {
                Curse curse = game.GetCurseDataEntry(i).curse;
                if (!Fair(curse))
                    continue;
                CurseOffer one = Describe(curse);
                one.Code = (byte)i;
                all.Add(one);
            }
            // Those work in Standard+ only.
            if (Server.On)
                all.AddRange(OfWeapons());
            _all = all.GroupBy(c => c.Title).Select(g => g.First()).OrderByDescending(c => c.Seconds).ThenBy(c => c.Title).Take(100).ToList();
            Plugin.Log.LogInfo("Curses: " + string.Join(", ", _all.Select(c => c.Title + " " + c.Seconds + " s").ToArray()) + ".");
            return _all;
        }

        private static CurseOffer Describe(Curse curse)
        {
            if (curse is Curse_LookRight) return CurseTexts.Offer("Дивись лише праворуч", 20);
            if (curse is Curse_RandomShooting shooting) return shooting.alwaysShoot ? CurseTexts.Offer("Стрільба без упину", 20) : CurseTexts.Offer("Зброя стріляє сама", 30);
            if (curse is Curse_NoJump jump) return jump.jumpType == Curse_NoJump.JumpType.AlwaysJump ? CurseTexts.Offer("Жаба: весь час стрибаєш", 25) : CurseTexts.Offer("Без стрибків", 45);
            return CurseTexts.Of(curse.curseName);
        }

        private static IEnumerable<CurseOffer> OfWeapons()
        {
            _give = null;
            Type hexes = AccessTools.TypeByName("HungerGames.Weapons.Hexes");
            if (hexes == null)
                yield break;
            System.Reflection.MethodInfo give = AccessTools.Method(hexes, "GiveFor", new[] { typeof(byte), typeof(int), typeof(float) }), name = AccessTools.Method(hexes, "Name", new[] { typeof(int) });
            object count = AccessTools.Field(hexes, "Count")?.GetRawConstantValue();
            if (give == null || !give.IsStatic || give.ReturnType != typeof(bool) || name == null || !(count is int))
            {
                Plugin.Log.LogWarning("The weapons plugin is too old or too new for its curses, so the tablet does without them.");
                yield break;
            }
            _give = (Func<byte, int, float, bool>)Delegate.CreateDelegate(typeof(Func<byte, int, float, bool>), give);
            for (int i = 1; i <= Mathf.Min((int)count, 50); i++)
            {
                CurseOffer one = CurseTexts.Offer((string)name.Invoke(null, new object[] { i }), i < Lasts.Length ? Lasts[i] : 45);
                one.Code = (byte)(Ours + i);
                yield return one;
            }
        }

        // Cat, goose, upside down, leaky pocket, allergy, ice, clown: the worse, the shorter. The cat comes only now and then, so it needs long.
        private static readonly int[] Lasts = { 0, 240, 90, 40, 60, 60, 30, 120 };

        internal static bool Has(byte player, byte code) => Running.TryGetValue(new KeyValuePair<byte, byte>(player, code), out float until) && Time.unscaledTime < until;

        /// <summary>Any that this player isn't known to have.</summary>
        internal static CurseOffer? Any(byte player)
        {
            List<CurseOffer> left = All().Where(c => !Has(player, c.Code)).ToList();
            // As often one of the game's as one of ours.
            bool ours = UnityEngine.Random.value < 0.5f;
            List<CurseOffer> half = left.Where(c => c.Code >= Ours == ours).ToList();
            if (half.Count > 0)
                left = half;
            return left.Count == 0 ? (CurseOffer?)null : left[UnityEngine.Random.Range(0, left.Count)];
        }

        /// <param name="tell">Sends a message to everyone.</param>
        internal static bool Give(byte player, CurseOffer curse, Action<Message> tell)
        {
            if (Has(player, curse.Code))
                return false;
            if (curse.Code >= Ours)
            {
                // That plugin tells everyone itself.
                if (_give == null || !_give(player, curse.Code - Ours, curse.Seconds))
                    return false;
            }
            else
                tell(new Message { What = Message.Kind.Cursed, First = player, Number = curse.Code, Seconds = curse.Seconds, Name = curse.Title });
            Running[new KeyValuePair<byte, byte>(player, curse.Code)] = Time.unscaledTime + curse.Seconds;
            return true;
        }

        /// <summary>Left out: those that slow or freeze the whole game, one that looks like a bad connection, and one that does nothing in a match.</summary>
        private static bool Fair(Curse curse)
        {
            if (!(curse is Blessing_CharacterStats stats))
                return curse is Curse_NoJump || curse is Curse_RandomShooting || curse is Curse_LookRight;
            CharacterStatMods s = stats.statMods;
            // Changed health would heal or kill, and the game divides by the factors when it takes them back.
            return s != null && s.healthAdd == 0f && s.healthMultiplier == 1f && new[]
            {
                s.speedMultiplier, s.jumpMultiplier, s.gravityMultiplier, s.recoilMultiplier, s.healingMultipier, s.healingSpeedMultipier, s.knockbackMultiplier, s.selfKnockbackMultiplier,
                s.sizeMultiplier, s.bulletSpeedMultiplier, s.fireRateMultiplier, s.spreadMultiplier, s.stoppingPowerMultiplier, s.magSizeMultiplier, s.reloadSpeedMultiplier, s.bulletDmgMultiplier
            }.All(f => f > 0.001f && !float.IsInfinity(f));
        }
    }
}
