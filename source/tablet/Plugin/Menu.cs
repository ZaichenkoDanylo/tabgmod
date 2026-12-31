using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>The tablet's screen: first what, then to whom.</summary>
    internal static class Menu
    {
        private const float Wide = 760f, High = 560f;

        internal static bool Open { get; private set; }
        private static Choice[] _players;
        private static Effect? _effect;
        private static CurseOffer[] _curses;
        private static CurseOffer? _curse;
        internal static bool OfCurses => _curses != null;
        private static List<WeaponGroup> _weapons;
        /// <summary>Which of the tablets shows this.</summary>
        internal static int Tablet => _weapons != null ? Item.WeaponsId : OfCurses ? Item.CursedId : Item.Id;
        private static byte? _first;
        private static Vector2 _scroll;

        internal static void Show(Choice[] players, CurseOffer[] curses = null)
        {
            _weapons = null;
            _curses = curses;
            _curse = null;
            _players = players;
            _effect = null;
            _first = null;
            _scroll = Vector2.zero;
            Open = true;
        }

        internal static void Show(int[] weapons)
        {
            Show(new Choice[0]);
            _weapons = WeaponGroup.Of(weapons);
        }

        internal static void Close() => Open = false;

        internal static void Draw()
        {
            if (!Open)
                return;
            Event now = Event.current;
            if (now.type == EventType.KeyDown && now.keyCode == KeyCode.Escape || now.type == EventType.MouseDown && now.button == 1)
            {
                now.Use();
                Close();
                return;
            }
            Matrix4x4 before = GUI.matrix;
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                var frame = new Rect((Screen.width / scale - Wide) / 2f, (1080f - High) / 2f, Wide, High);
                Pen.Box(new Rect(frame.x - 26f, frame.y - 26f, Wide + 52f, High + 52f), new Color(0.06f, 0.06f, 0.07f));
                Pen.Box(frame, new Color(0.10f, 0.15f, 0.24f));
                GUI.BeginGroup(frame);
                Page();
                GUI.EndGroup();
            }
            finally
            {
                GUI.matrix = before;
            }
        }

        private static void Page()
        {
            bool begins = _weapons != null || (OfCurses ? _curse == null : _effect == null);
            string title = _weapons != null ? "Яку зброю?" : OfCurses ? (begins ? "Яке прокляття?" : _curse.Value.Title + ": кому?") : _effect == null ? "Що зробити?" : Texts.Titles[(int)_effect.Value] + (_first == null ? ": кого?" : ": з ким?");
            GUI.Label(new Rect(28f, 16f, Wide - 220f, 50f), title, Pen.Style(32, TextAnchor.MiddleLeft, FontStyle.Bold));
            if (Pen.Button(new Rect(Wide - 178f, 20f, 150f, 42f), begins ? "Закрити" : "Назад", new Color(0.24f, 0.30f, 0.42f), 22))
            {
                if (begins)
                    Close();
                else if (OfCurses)
                    _curse = null;
                else if (_first != null)
                    _first = null;
                else
                    _effect = null;
                return;
            }
            if (_weapons != null)
                AllWeapons();
            else if (begins && OfCurses)
                AllCurses();
            else if (begins)
                Effects();
            else
                Players();
        }

        private static readonly Color[] Colours = { new Color(0.77f, 0.17f, 0.13f), new Color(0.84f, 0.48f, 0.13f), new Color(0.40f, 0.26f, 0.64f), new Color(0.08f, 0.50f, 0.53f), new Color(0.68f, 0.52f, 0.10f), new Color(0.22f, 0.42f, 0.72f), new Color(0.60f, 0.22f, 0.46f), new Color(0.28f, 0.52f, 0.60f) };

        private static void Effects()
        {
            for (int i = 0; i < (int)Effect.Count; i++)
            {
                var where = new Rect(28f, 78f + i * 59f, Wide - 56f, 54f);
                bool pressed = Pen.Button(where, "", Colours[i], 28);
                GUI.Label(new Rect(where.x + 24f, where.y + 1f, where.width - 48f, 30f), Texts.Titles[i], Pen.Style(22, TextAnchor.MiddleLeft, FontStyle.Bold));
                GUI.Label(new Rect(where.x + 24f, where.y + 29f, where.width - 48f, 22f), Texts.Hints[i], Pen.Style(16, TextAnchor.MiddleLeft, FontStyle.Normal));
                if (pressed)
                    _effect = (Effect)i;
            }
        }

        /// <summary>Four in a row, those with the same ammunition together.</summary>
        private static void AllWeapons()
        {
            const int inRow = 4;
            const float title = 40f, high = 112f;
            var window = new Rect(28f, 84f, Wide - 56f, High - 112f);
            float wide = (window.width - 24f) / inRow, y = 0f;
            var all = new Rect(0f, 0f, window.width - 24f, _weapons.Sum(g => title + (g.Weapons.Count + inRow - 1) / inRow * high));
            int? chosen = null;
            _scroll = GUI.BeginScrollView(window, _scroll, all);
            foreach (WeaponGroup group in _weapons)
            {
                GUI.Label(new Rect(4f, y, all.width, title), group.Title, Pen.Style(22, TextAnchor.MiddleLeft, FontStyle.Bold));
                y += title;
                for (int i = 0; i < group.Weapons.Count; i++)
                {
                    WeaponGroup.One one = group.Weapons[i];
                    var where = new Rect(i % inRow * wide, y + i / inRow * high, wide - 8f, high - 8f);
                    if (where.yMax < _scroll.y || where.y > _scroll.y + window.height)
                        continue;
                    if (Pen.Button(where, "", new Color(0.19f, 0.27f, 0.20f), 20))
                        chosen = one.Item;
                    Pen.Picture(new Rect(where.x + 10f, where.y + 6f, where.width - 20f, where.height - 40f), one.Icon);
                    GUI.Label(new Rect(where.x + 4f, where.yMax - 32f, where.width - 8f, 28f), one.Name, Pen.Style(one.Name.Length > 16 ? 14 : 18, TextAnchor.MiddleCenter, FontStyle.Bold));
                }
                y += (group.Weapons.Count + inRow - 1) / inRow * high;
            }
            GUI.EndScrollView();
            if (_weapons.Count == 0)
                GUI.Label(window, "Зброї немає", Pen.Style(26, TextAnchor.MiddleCenter, FontStyle.Normal));
            if (chosen == null)
                return;
            Close();
            Client.UseWeapon(chosen.Value);
        }

        private static Color Of(CurseOffer curse) => curse.Seconds >= 60 ? new Color(0.16f, 0.45f, 0.25f) : curse.Seconds > 30 ? Colours[1] : Colours[0];

        /// <summary>The mildest and longest first; the colour says how bad it is.</summary>
        private static void AllCurses()
        {
            var window = new Rect(28f, 84f, Wide - 56f, High - 112f);
            var all = new Rect(0f, 0f, window.width - 24f, _curses.Length * 60f);
            _scroll = GUI.BeginScrollView(window, _scroll, all);
            for (int i = 0; i < _curses.Length; i++)
            {
                var where = new Rect(0f, i * 60f, all.width, 52f);
                bool pressed = Pen.Button(where, "", Of(_curses[i]), 24);
                GUI.Label(new Rect(20f, where.y, where.width - 140f, where.height), _curses[i].Title, Pen.Style(25, TextAnchor.MiddleLeft, FontStyle.Bold));
                GUI.Label(new Rect(where.width - 120f, where.y, 100f, where.height), _curses[i].Seconds + " с", Pen.Style(24, TextAnchor.MiddleRight, FontStyle.Normal));
                if (!pressed)
                    continue;
                _curse = _curses[i];
                _scroll = Vector2.zero;
                break;
            }
            GUI.EndScrollView();
            if (_curses.Length == 0)
                GUI.Label(window, "Проклять немає", Pen.Style(26, TextAnchor.MiddleCenter, FontStyle.Normal));
        }

        private static void Players()
        {
            Choice[] shown = _players.Where(p => p.Index != _first).ToArray();
            var window = new Rect(28f, 84f, Wide - 56f, High - 112f);
            var all = new Rect(0f, 0f, window.width - 24f, shown.Length * 66f);
            _scroll = GUI.BeginScrollView(window, _scroll, all);
            for (int i = 0; i < shown.Length; i++)
            {
                Choice p = shown[i];
                string name = p.Name + (p.Self ? " (ти)" : p.Friend ? " (твоя команда)" : "");
                if (!Pen.Button(new Rect(0f, i * 66f, all.width, 58f), name, OfCurses ? Of(_curse.Value) : Colours[(int)_effect.Value], 26))
                    continue;
                if (_effect != null && Texts.ForTwo(_effect.Value) && _first == null)
                {
                    _first = p.Index;
                    _scroll = Vector2.zero;
                    break;
                }
                Close();
                if (OfCurses)
                    Client.UseCurse(_curse.Value.Code, p.Index);
                else if (_first != null)
                    Client.Use(_effect.Value, _first.Value, p.Index);
                else
                    Client.Use(_effect.Value, p.Index, byte.MaxValue);
                break;
            }
            GUI.EndScrollView();
            if (shown.Length == 0)
                GUI.Label(window, "Нема кого обрати", Pen.Style(26, TextAnchor.MiddleCenter, FontStyle.Normal));
        }
    }

    /// <summary>Weapons with the same ammunition, or without any.</summary>
    internal sealed class WeaponGroup
    {
        internal struct One { internal int Item; internal string Name; internal Sprite Icon; }

        internal string Title;
        internal List<One> Weapons;

        internal static List<WeaponGroup> Of(int[] weapons) => weapons.Where(LootDatabase.Instance.HasDataEntry).Select(i => LootDatabase.Instance.GetDataEntry(i))
            .GroupBy(Kind).OrderBy(g => g.Key == Other).ThenBy(g => g.Key == Melee).ThenBy(g => g.Key)
            .Select(g => new WeaponGroup
            {
                Title = g.Key,
                Weapons = g.Select(e => new One { Item = e.pickup.m_itemIndex, Name = string.IsNullOrEmpty(e.pickup.itemName) ? e.prefab.name : e.pickup.itemName, Icon = e.icon != null ? e.icon : e.weaponIcon }).OrderBy(o => o.Name).ToList()
            }).ToList();

        private const string Melee = "Ближній бій", Other = "Інша зброя";

        private static string Kind(ItemDataEntry e)
        {
            Gun gun = e.pickup.Gun;
            if (gun == null)
                return Melee;
            Pickup ammo = gun.m_ammoType != null ? gun.m_ammoType.GetComponent<Pickup>() : null;
            return ammo == null || string.IsNullOrEmpty(ammo.itemName) ? Other : "Набої: " + ammo.itemName;
        }
    }

    /// <summary>Plain drawing for the menu and the marks.</summary>
    internal static class Pen
    {
        private static GUIStyle _style, _button;

        internal static GUIStyle Style(int size, TextAnchor anchor, FontStyle font)
        {
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = false };
            _style.fontSize = size;
            _style.alignment = anchor;
            _style.fontStyle = font;
            _style.normal.textColor = Color.white;
            return _style;
        }

        internal static void Box(Rect where, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(where, Texture2D.whiteTexture);
            GUI.color = before;
        }

        internal static bool Button(Rect where, string text, Color colour, int size)
        {
            if (_button == null)
                _button = new GUIStyle();
            bool over = where.Contains(Event.current.mousePosition);
            Box(where, over ? Color.Lerp(colour, Color.white, 0.18f) : colour);
            bool pressed = GUI.Button(where, GUIContent.none, _button);
            if (text.Length > 0)
                GUI.Label(where, text, Style(size, TextAnchor.MiddleCenter, FontStyle.Bold));
            return pressed;
        }

        /// <summary>One of the game's pictures, as large as fits. The name stands beside it, so it may be missing.</summary>
        internal static void Picture(Rect where, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null || Event.current.type != EventType.Repaint || sprite.packed && sprite.packingMode == SpritePackingMode.Tight)
                return;
            Rect part = sprite.textureRect;
            if (part.width < 1f || part.height < 1f)
                return;
            float scale = Mathf.Min(where.width / part.width, where.height / part.height);
            var size = new Vector2(part.width * scale, part.height * scale);
            GUI.DrawTextureWithTexCoords(new Rect(where.center - size / 2f, size), sprite.texture,
                new Rect(part.x / sprite.texture.width, part.y / sprite.texture.height, part.width / sprite.texture.width, part.height / sprite.texture.height));
        }

        /// <summary>A line across the screen, readable on anything.</summary>
        internal static void Text(string text, float height, int size, Color colour) =>
            Text(text, new Vector2(Screen.width * 0.5f, Screen.height * height), size, colour);

        internal static void Text(string text, Vector2 middle, int size, Color colour)
        {
            float scale = Screen.height / 1080f;
            GUIStyle style = Style(Mathf.Max(10, Mathf.RoundToInt(size * scale)), TextAnchor.MiddleCenter, FontStyle.Bold);
            var where = new Rect(middle.x - Screen.width * 0.4f, middle.y - size * scale, Screen.width * 0.8f, size * scale * 2f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(where.x + 2f * scale, where.y + 2f * scale, where.width, where.height), text, style);
            style.normal.textColor = colour;
            GUI.Label(where, text, style);
        }
    }
}
