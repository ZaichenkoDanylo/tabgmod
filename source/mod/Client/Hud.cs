using System.Collections.Generic;
using UnityEngine;

namespace HungerGames.Client
{
    internal sealed class Hud
    {
        private GUIStyle _style;
        private Phase _lastPhase;
        private float _phaseAt;
        private byte _lastStep;
        // Short messages and when each goes away.
        private static readonly List<KeyValuePair<string, float>> Notices = new List<KeyValuePair<string, float>>();

        internal static void Tell(string text) => Notices.Add(new KeyValuePair<string, float>(text, Time.unscaledTime + 6f));

        private void Prepare()
        {
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
        }

        internal void Download(string map, float progress)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Prepare();
            Text("Завантажую карту " + map + ": " + Mathf.FloorToInt(progress * 100f) + "%", 0.06f, 28, Color.white);
        }

        internal void Draw(string problem, MatchState state, float secondsLeft)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Prepare();
            if (problem != null)
            {
                Text(problem, 0.2f, 34, new Color(1f, 0.4f, 0.3f));
                return;
            }
            if (state.Phase != _lastPhase)
            {
                _lastPhase = state.Phase;
                _phaseAt = Time.unscaledTime;
            }
            if (state.Phase < Phase.Grace)
                Notices.Clear();
            if (state.Step > _lastStep)
                Tell("Зона звужується!" + (state.Damage > 0f ? " Поза нею втрачаєш " + state.Damage.ToString("0.#") + " здоров'я за секунду" : ""));
            _lastStep = state.Step;
            Notices.RemoveAll(n => n.Value < Time.unscaledTime);
            for (int i = 0; i < Notices.Count; i++)
                Text(Notices[i].Key, 0.12f + i * 0.045f, 30, Color.white);
            int seconds = Mathf.CeilToInt(secondsLeft);
            string clock = seconds / 60 + ":" + (seconds % 60).ToString("00");
            // The map's name until the match runs, then the zone's clock.
            switch (state.Phase)
            {
                case Phase.Lobby:
                    MapName();
                    break;
                case Phase.Freeze:
                    MapName();
                    Text("Старт через " + seconds, 0.2f, 56, Color.white);
                    break;
                case Phase.Open:
                    if (Time.unscaledTime - _phaseAt < 4f)
                        MapName();
                    break;
                case Phase.Grace:
                case Phase.Holding:
                    Text("Зона звузиться за " + clock, 0.06f, 24, Color.white);
                    break;
                case Phase.Shrinking:
                    Text("Зона звужується: " + clock, 0.06f, 24, Color.white);
                    break;
            }
        }

        private void MapName() => Text("Карта: " + ClientPlugin.MapTitle, 0.06f, 28, Color.white);

        /// <summary>Which key opens the chest one looks at.</summary>
        internal void Chest()
        {
            if (Event.current.type != EventType.Repaint || _style == null || Chests.LookedAt < 0)
                return;
            Text("[ " + Chests.KeyName() + " ]  Відкрити скриню", 0.62f, 28, Color.white);
        }

        /// <summary>For those who watch; whom they watch is written by the game itself.</summary>
        internal void Watching()
        {
            bool anyone = Watch.Active;
            if (Event.current.type != EventType.Repaint || !anyone && !Cameras.CanChoose)
                return;
            Prepare();
            string text = anyone ? "Ти спостерігаєш.  ←  →  інший гравець" : "";
            if (Cameras.CanChoose)
                text += (anyone ? "    " : "") + "[ " + Cameras.Key + " ]  камера";
            if (Cameras.CanChoose && Cameras.Now == Cameras.View.Free)
                text = "WASD, пробіл, Ctrl  рух    Shift  швидше    ←  →  інший гравець    [ " + Cameras.Key + " ]  камера";
            Text(text, 0.965f, 22, Color.white);
        }

        private void Text(string text, float height, int size, Color colour)
        {
            float scale = Screen.height / 1080f;
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * scale));
            var where = new Rect(Screen.width * 0.1f, Screen.height * height - size * scale, Screen.width * 0.8f, size * scale * 2f);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(where.x + 2 * scale, where.y + 2 * scale, where.width, where.height), text, _style);
            _style.normal.textColor = colour;
            GUI.Label(where, text, _style);
        }
    }
}
