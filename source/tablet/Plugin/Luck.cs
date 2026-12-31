namespace HungerGames.Tablet
{
    /// <summary>What a lucky block or a slot machine gives. The numbers travel over the network.</summary>
    public enum Luck : byte { Guns, Rain, Grenades, Buffs, Medicine, Treasure, Tablet, Heal, Cars, Toss, Visit, Swap, Reveal, Curse, Dynamite, Revive, AnyWeapon, Nothing, Count }

    public static class Odds
    {
        // In the order of Luck, without Nothing's end mark. About half of what a block does is good.
        public static readonly int[] Block = { 14, 5, 9, 10, 8, 3, 4, 5, 6, 9, 6, 5, 6, 9, 8, 5, 5, 0 };
        /// <summary>On the maps of the Hunger Games: no nasty tablets and no cars, and friends are missed there sooner.</summary>
        public static readonly int[] ArenaBlock = { 14, 5, 9, 10, 8, 3, 0, 5, 0, 7, 6, 5, 6, 9, 8, 8, 5, 0 };
        /// <summary>A machine only has what fits on its reels.</summary>
        public static readonly int[] Machine = { 20, 0, 14, 16, 12, 3, 0, 8, 0, 0, 0, 0, 0, 15, 0, 0, 0, 14 };

        /// <param name="roll">0 to 1.</param>
        public static Luck Pick(int[] odds, double roll)
        {
            int all = 0;
            foreach (int o in odds)
                all += o;
            double left = roll * all;
            for (int i = 0; i < odds.Length; i++)
            {
                left -= odds[i];
                if (left < 0 && odds[i] > 0)
                    return (Luck)i;
            }
            return Luck.Guns;
        }

        /// <summary>The pictures on the reels, and which stands for what: three equal ones win.</summary>
        public static readonly Luck[] Reel = { Luck.Guns, Luck.Curse, Luck.Buffs, Luck.Grenades, Luck.Treasure, Luck.Medicine, Luck.Heal };

        /// <summary>Where the three reels stop.</summary>
        public static int[] Stops(Luck luck, int chance)
        {
            int at = System.Array.IndexOf(Reel, luck);
            if (at >= 0)
                return new[] { at, at, at };
            // Two equal ones and then a third that isn't.
            int two = chance % Reel.Length;
            return new[] { two, two, (two + 1 + chance / Reel.Length % (Reel.Length - 1)) % Reel.Length };
        }
    }

    public static class LuckTexts
    {
        /// <summary>For the one who opened it.</summary>
        public static string Mine(Luck luck, bool machine)
        {
            switch (luck)
            {
                case Luck.Guns: return "Зброя!";
                case Luck.Rain: return "Дощ із речей!";
                case Luck.Grenades: return "Гранати!";
                case Luck.Buffs: return machine ? "Баф!" : "Бафи!";
                case Luck.Medicine: return "Аптечки й броня!";
                case Luck.Treasure: return machine ? "ДЖЕКПОТ!" : "Скарб!";
                case Luck.Tablet: return "Планшет! Комусь зараз буде весело";
                case Luck.Heal: return "Ти знову цілий";
                case Luck.Cars: return "На тебе летять 3 машини, тікай!";
                case Luck.Toss: return "Полетіли!";
                case Luck.Visit: return "Ти в гостях. Поводься чемно";
                case Luck.Swap: return "Ти помінявся місцями з іншим гравцем";
                case Luck.Reveal: return "Тебе засвітило!";
                case Luck.Curse: return "Прокляття!";
                case Luck.AnyWeapon: return "Планшет зброї! Обери собі будь-яку";
                case Luck.Revive: return "Ти воскресив усіх мертвих гравців!";
                case Luck.Dynamite: return "Це динаміт! ТІКАЙ!";
                default: return "Нічого. Спробуй ще";
            }
        }

        /// <summary>For those who stand near, and for everyone if the dead come back. Null: not worth telling.</summary>
        public static string Theirs(Luck luck, string name)
        {
            switch (luck)
            {
                case Luck.Treasure: return "Джекпот у гравця " + name + "!";
                case Luck.Revive: return name + " воскрешає всіх мертвих гравців!";
                case Luck.Dynamite: return name + " відкриває динаміт. Тікай!";
                case Luck.Curse: return "Прокляття на гравцеві " + name;
                default: return null;
            }
        }
    }
}
