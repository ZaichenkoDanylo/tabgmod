using System.Linq;
using UnityEngine;

namespace HungerGames.Admin
{
    /// <summary>The owner's panel: players on the left, what to do with the chosen one on the right.</summary>
    internal static class Panel
    {
        private const float Wide = 1080f, High = 760f, Left = 380f, Top = 84f, Bottom = 56f, Line = 54f;
        private static readonly Color Dark = new Color(0.10f, 0.12f, 0.16f), Grey = new Color(0.24f, 0.28f, 0.36f), Chosen = new Color(0.20f, 0.42f, 0.70f);
        private static readonly Color Mild = new Color(0.62f, 0.45f, 0.10f), Hard = new Color(0.72f, 0.36f, 0.10f), Worst = new Color(0.70f, 0.15f, 0.12f), Done = new Color(0.16f, 0.45f, 0.25f);

        private enum Page { Punishments, Warnings, Curses, Bans }

        internal static bool Open { get; private set; }
        private static Message _list;
        private static byte? _player;
        private static string _name;
        private static Page _page;
        private static Punishment? _sure;
        private static float _sureUntil, _saidUntil;
        private static string _said;
        private static bool _saidGood;
        private static Vector2 _people, _scroll;

        internal static void Show(Message list)
        {
            if (!Open)
            {
                _player = null;
                _page = Page.Punishments;
                _sure = null;
                _said = null;
                _people = _scroll = Vector2.zero;
            }
            _list = list;
            // Someone else may have got the number since.
            if (_player != null && !list.People.Any(p => p.Index == _player && p.Name == _name))
                Choose(null);
            Open = true;
        }

        internal static void Close() => Open = false;

        internal static void Say(string text, bool good)
        {
            _said = text;
            _saidGood = good;
            _saidUntil = Time.unscaledTime + 4f;
        }

        private static void Choose(Person? player)
        {
            _player = player?.Index;
            _name = player?.Name;
            _sure = null;
            if (_page != Page.Bans || player != null)
                Go(Page.Punishments);
        }

        private static void Go(Page page)
        {
            _page = page;
            _scroll = Vector2.zero;
            _sure = null;
        }

        internal static void Draw()
        {
            if (!Open || _list == null)
                return;
            Event now = Event.current;
            if (now.type == EventType.KeyDown && now.keyCode == KeyCode.Escape)
            {
                now.Use();
                Close();
                return;
            }
            Matrix4x4 before = GUI.matrix;
            // By the narrower side, so that it also fits on a 4:3 screen.
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1200f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                var frame = new Rect((Screen.width / scale - Wide) / 2f, (Screen.height / scale - High) / 2f, Wide, High);
                Pen.Box(frame, Dark);
                GUI.BeginGroup(frame);
                GUI.Label(new Rect(28f, 16f, 500f, 50f), "Адмінська панель", Pen.Style(32, TextAnchor.MiddleLeft, FontStyle.Bold));
                if (Pen.Button(new Rect(Wide - 178f, 20f, 150f, 42f), "Закрити", Grey, 22))
                    Close();
                if (Pen.Button(new Rect(Wide - 400f, 20f, 208f, 42f), "Забанені: " + _list.Bans.Length, _page == Page.Bans ? Chosen : Grey, 22))
                {
                    if (_page == Page.Bans)
                        Go(Page.Punishments);
                    else
                    {
                        Choose(null);
                        Go(Page.Bans);
                    }
                }
                People(new Rect(28f, Top, Left - 28f, High - Top - Bottom));
                Right(new Rect(Left + 20f, Top, Wide - Left - 48f, High - Top - Bottom));
                if (_said != null && Time.unscaledTime < _saidUntil)
                {
                    GUIStyle style = Pen.Style(22, TextAnchor.MiddleLeft, FontStyle.Bold);
                    style.normal.textColor = _saidGood ? new Color(0.55f, 0.95f, 0.6f) : new Color(1f, 0.6f, 0.5f);
                    GUI.Label(new Rect(28f, High - Bottom, Wide - 56f, Bottom), _said, style);
                }
                GUI.EndGroup();
            }
            finally
            {
                GUI.matrix = before;
            }
        }

        private static void People(Rect window)
        {
            Person[] people = _list.People;
            var all = new Rect(0f, 0f, window.width - 20f, people.Length * Line);
            Person? pressed = null;
            _people = GUI.BeginScrollView(window, _people, all);
            for (int i = 0; i < people.Length; i++)
            {
                Person p = people[i];
                var where = new Rect(0f, i * Line, all.width, Line - 6f);
                if (Pen.Button(where, "", p.Index == _player ? Chosen : Grey, 22))
                    pressed = p;
                string state = string.Join(", ", new[] { p.Self ? "це ти" : null, p.Dead ? "мертвий" : null, p.InJar ? "у банці" : null, p.Stamped ? "клеймо" : null, p.Muted ? "мут" : null }.Where(s => s != null).ToArray());
                GUI.Label(new Rect(14f, where.y, where.width - 28f, state.Length > 0 ? 30f : where.height), p.Name, Pen.Style(21, TextAnchor.MiddleLeft, FontStyle.Bold));
                if (state.Length > 0)
                    GUI.Label(new Rect(14f, where.y + 25f, where.width - 28f, 22f), state, Pen.Style(15, TextAnchor.MiddleLeft, FontStyle.Normal));
            }
            GUI.EndScrollView();
            if (pressed != null)
                Choose(pressed);
        }

        private static void Right(Rect window)
        {
            if (_page == Page.Bans)
            {
                AllBans(window);
                return;
            }
            if (_player == null)
            {
                GUI.Label(window, "Обери гравця ліворуч", Pen.Style(26, TextAnchor.MiddleCenter, FontStyle.Normal));
                return;
            }
            Person player = _list.People.First(p => p.Index == _player);
            if (_page == Page.Punishments)
            {
                Punishments(window, player);
                return;
            }
            bool warn = _page == Page.Warnings;
            GUI.Label(new Rect(window.x, window.y, window.width - 170f, 44f), warn ? "За що?" : "Яке прокляття?", Pen.Style(26, TextAnchor.MiddleLeft, FontStyle.Bold));
            if (Pen.Button(new Rect(window.xMax - 150f, window.y, 150f, 40f), "Назад", Grey, 20))
            {
                Go(Page.Punishments);
                return;
            }
            window.yMin += 54f;
            string[] lines = warn ? Texts.Warnings : _list.Curses.Select(c => c.Title + ", " + c.Seconds + " с").ToArray();
            int chosen = Lines(window, lines, warn ? Mild : Hard, "Проклять немає");
            if (chosen < 0)
                return;
            Do(warn ? Punishment.Warn : Punishment.Curse, warn ? (byte)chosen : _list.Curses[chosen].Code);
            Go(Page.Punishments);
        }

        /// <summary>Two in a row, the worst last.</summary>
        private static void Punishments(Rect window, Person player)
        {
            const float gap = 10f;
            float wide = (window.width - gap) / 2f, high = (window.height - gap * 5f) / 6f;
            for (int i = 0; i < (int)Punishment.Count; i++)
            {
                var what = (Punishment)i;
                var where = new Rect(window.x + i % 2 * (wide + gap), window.y + i / 2 * (high + gap), wide, high);
                bool sure = _sure == what && Time.unscaledTime < _sureUntil;
                bool on = what == Punishment.Stamp && player.Stamped || what == Punishment.Mute && player.Muted;
                bool can = !(player.Dead && Texts.OnBody(what)) && !(player.Self && (what == Punishment.Kick || what == Punishment.Ban));
                Color colour = !can ? new Color(0.17f, 0.19f, 0.23f) : on ? Done : Texts.Asks(what) ? Worst : Texts.OnBody(what) ? Hard : Mild;
                bool pressed = Pen.Button(where, "", colour, 24);
                string title = sure ? "Точно? Ще раз" : on ? "Зняти: " + Texts.Titles[i].ToLowerInvariant() : Texts.Titles[i];
                GUI.Label(new Rect(where.x + 16f, where.y + 14f, where.width - 24f, 34f), title, Pen.Style(23, TextAnchor.MiddleLeft, FontStyle.Bold));
                GUI.Label(new Rect(where.x + 16f, where.y + 50f, where.width - 24f, 26f), Texts.Hints[i], Pen.Style(15, TextAnchor.MiddleLeft, FontStyle.Normal));
                if (!pressed || !can)
                    continue;
                if (what == Punishment.Warn)
                    Go(Page.Warnings);
                else if (what == Punishment.Curse)
                    Go(Page.Curses);
                else if (Texts.Asks(what) && !sure)
                {
                    _sure = what;
                    _sureUntil = Time.unscaledTime + 4f;
                }
                else
                    Do(what, 0);
                return;
            }
        }

        private static void Do(Punishment what, byte extra)
        {
            _sure = null;
            if (_player != null)
                Client.Send(new Message { What = Message.Kind.Punish, Number = (byte)what, First = _player.Value, Extra = extra });
        }

        private static void AllBans(Rect window)
        {
            GUI.Label(new Rect(window.x, window.y, window.width, 44f), "Натисни, щоб розбанити", Pen.Style(26, TextAnchor.MiddleLeft, FontStyle.Bold));
            window.yMin += 54f;
            int chosen = Lines(window, _list.Bans.Select(b => b.Name.Length > 0 ? b.Name : b.Id).ToArray(), Done, "Забанених немає");
            if (chosen >= 0)
                Client.Send(new Message { What = Message.Kind.Unban, Text = _list.Bans[chosen].Id });
        }

        /// <returns>Which one was pressed, or -1.</returns>
        private static int Lines(Rect window, string[] lines, Color colour, string none)
        {
            int chosen = -1;
            var all = new Rect(0f, 0f, window.width - 20f, lines.Length * Line);
            _scroll = GUI.BeginScrollView(window, _scroll, all);
            for (int i = 0; i < lines.Length; i++)
                if (Pen.Button(new Rect(0f, i * Line, all.width, Line - 6f), lines[i], colour, 21))
                    chosen = i;
            GUI.EndScrollView();
            if (lines.Length == 0)
                GUI.Label(window, none, Pen.Style(24, TextAnchor.MiddleCenter, FontStyle.Normal));
            return chosen;
        }
    }
}
