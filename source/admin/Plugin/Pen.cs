using UnityEngine;

namespace HungerGames.Admin
{
    /// <summary>Plain drawing for the panel and the brands.</summary>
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
