namespace HungerGames.Admin
{
    public static class Texts
    {
        public static readonly string[] Titles = { "Попередження", "Ляпас", "Підкинути в небо", "Банка", "Забрати зброю", "Прокляття", "Клеймо", "Мут у чаті", "Убити", "Вигнати", "Забанити" };
        public static readonly string[] Hints =
        {
            "Великий червоний напис на екрані", "Збиває з ніг і болить, але не вбиває", "Навіть із будинку, крізь дах", "Скляна банка, з якої не вийти",
            "Уся зброя зникає, набої лишаються", "Обери яке", "Напис над головою до кінця матчу", "Ніхто не бачить його повідомлень",
            "Одразу, без можливості підняти", "До наступного матчу не зайде", "Більше не зайде, доки не розбаниш"
        };
        public static readonly string[] Warnings = { "Не поводься як бидло", "Досить ображати інших", "Не заважай іншим грати", "Останнє попередження, далі вигнання" };

        /// <summary>Needs a living player in a running match.</summary>
        public static bool OnBody(Punishment what)
        {
            switch (what)
            {
                case Punishment.Slap:
                case Punishment.Toss:
                case Punishment.Jar:
                case Punishment.Disarm:
                case Punishment.Curse:
                case Punishment.Kill:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Asks once more, because it can't be taken back or ends the match for the player.</summary>
        public static bool Asks(Punishment what) => what == Punishment.Kill || what == Punishment.Kick || what == Punishment.Ban;

        public static string News(Punishment what, string name, string text, byte extra, bool off, bool mine)
        {
            if (what == Punishment.Stamp)
                return off ? (mine ? "Адмін зняв із тебе клеймо" : "Адмін зняв клеймо: " + name) : mine ? "Адмін поставив на тебе клеймо: " + text : "Нове клеймо «" + text + "»: " + name;
            if (what == Punishment.Mute)
                return off ? (mine ? "Ти знову можеш писати в чат" : "Знову може писати в чат: " + name) : mine ? "Адмін забрав у тебе чат" : "Без чату: " + name;
            if (mine)
                switch (what)
                {
                    case Punishment.Kick: return "Адмін вигнав тебе до наступного матчу";
                    case Punishment.Ban: return "Адмін забанив тебе на цьому сервері";
                    case Punishment.Warn: return "Попередження: " + (extra < Warnings.Length ? Warnings[extra] : "");
                }
            string punished = Titles[(int)what].ToLowerInvariant() + (what == Punishment.Curse ? ", " + text.ToLowerInvariant() : "");
            return mine ? "Покарання від адміна: " + punished : "Адмін карає гравця " + name + ": " + punished;
        }

        public static string Why(Refusal no)
        {
            switch (no)
            {
                case Refusal.None: return "Готово";
                case Refusal.Gone: return "Цього гравця вже немає на сервері";
                case Refusal.Dead: return "Цей гравець уже мертвий";
                case Refusal.Duel: return "Цей гравець зараз у дуелі";
                case Refusal.InJar: return "Цей гравець сидить у банці";
                case Refusal.EmptyHands: return "У цього гравця немає зброї";
                case Refusal.HasCurse: return "Це прокляття вже діє, обери інше";
                case Refusal.Yourself: return "Себе вигнати не можна";
                case Refusal.NotNow: return "Зараз не вийде: гравець має бути в матчі й на ногах";
                default: return "Не вийшло. Деталі в журналі сервера";
            }
        }
    }
}
