using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HungerGames.Race
{
    /// <summary>Place, lap, item, a small map, the countdown and the results.</summary>
    internal sealed class Hud
    {
        private GUIStyle _style;
        private Texture2D _map, _dot, _puff;
        private readonly List<KeyValuePair<string, float>> _notices = new List<KeyValuePair<string, float>>();
        private float _scale;

        internal void Clear() => _notices.Clear();
        internal void Tell(string text, float seconds)
        {
            _notices.Add(new KeyValuePair<string, float>(text, Time.unscaledTime + seconds));
            if (_notices.Count > 4)
                _notices.RemoveAt(0);
        }

        internal static string NameOf(Item item)
        {
            switch (item)
            {
                case Item.Turbo: return "Турбо";
                case Item.TripleTurbo: return "Турбо";
                case Item.Shield: return "Щит";
                case Item.Rocket: return "Ракета";
                case Item.Ball: return "Ядро";
                case Item.Mine: return "Міна";
                case Item.Oil: return "Калюжа оливи";
                case Item.Smoke: return "Димова завіса";
                case Item.Storm: return "Магнітна буря";
                case Item.MixedWheel: return "Переплутане кермо";
                default: return "";
            }
        }

        private static string About(Item item)
        {
            switch (item)
            {
                case Item.Turbo: case Item.TripleTurbo: return "ривок уперед";
                case Item.Shield: return "захищає від одного влучання, 10 с";
                case Item.Rocket: return "сама наздоганяє того, хто попереду";
                case Item.Ball: return "летить уперед по трасі";
                case Item.Mine: return "залишається позаду, розкручує";
                case Item.Oil: return "залишається позаду, заносить";
                case Item.Smoke: return "усі попереду погано бачать";
                case Item.Storm: return "усі попереду їдуть повільніше";
                case Item.MixedWheel: return "у лідера ліво і право міняються місцями";
                default: return "";
            }
        }

        internal static string Clock(float tenths) => (int)(tenths / 600) + ":" + ((int)(tenths / 10) % 60).ToString("00") + "." + (int)(tenths % 10);

        internal void Draw()
        {
            _notices.RemoveAll(n => n.Value < Time.unscaledTime);
            if (!Driver.InMatch && _notices.Count == 0)
                return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, richText = false };
            _scale = Screen.height / 1080f;
            if (Driver.InMatch && Driver.Driving)
                Race();
            else if (Driver.InMatch)
                Text("Перегони, кіл: " + Driver.Race.Value.Laps, 0.5f, 0.06f, 28, Color.white);
            for (int i = 0; i < _notices.Count; i++)
                Text(_notices[i].Key, 0.5f, 0.2f + i * 0.045f, 30, Color.white);
        }

        private void Race()
        {
            Picture now = Driver.Now;
            Picture.Car me = now.Cars.Find(c => c.Id == Driver.Me);
            bool racing = now.Cars.Any(c => c.Id == Driver.Me);
            float left = Mathf.Max(0f, now.SecondsLeft - (Time.unscaledTime - Driver.NowAt));
            if (Driver.Has(Effect.Smoke))
                Smoke(Driver.Left(Effect.Smoke));
            if (now.Phase == Phase.Over || racing && me.Tenths > 0)
            {
                Results(now);
                if (now.Phase == Phase.Race && left > 0f)
                    Text("Кінець перегонів за " + Mathf.CeilToInt(left) + " с", 0.5f, 0.86f, 26, Color.white);
                return;
            }
            Map(now);
            if (racing)
            {
                Text(me.Place + " / " + now.Cars.Count, 0.07f, 0.86f, 74, me.Place == 1 ? new Color(1f, 0.82f, 0.25f) : Color.white);
                Text("Коло " + me.Lap + " з " + Driver.Race.Value.Laps, 0.07f, 0.94f, 32, Color.white);
            }
            Car car = Driver.MyCar;
            if (car != null)
                Text(Mathf.RoundToInt(car.mainRig.velocity.magnitude * 3.6f) + " км/год", 0.93f, 0.94f, 32, Color.white);
            if (Driver.Held != Item.None)
            {
                Text(NameOf(Driver.Held) + (Driver.Charges > 1 ? " x" + Driver.Charges : ""), 0.5f, 0.86f, 44, new Color(1f, 0.85f, 0.3f));
                Text("[ " + Key(Plugin.UseKey.Value) + " ]  " + About(Driver.Held), 0.5f, 0.915f, 24, Color.white);
            }
            var states = new List<string>();
            if (Driver.Has(Effect.Shield)) states.Add("Щит " + Mathf.CeilToInt(Driver.Left(Effect.Shield)));
            if (Driver.Has(Effect.Slow)) states.Add("Буря: повільніше");
            if (Driver.Has(Effect.Reversed)) states.Add("Кермо навпаки!");
            if (states.Count > 0)
                Text(string.Join("   ", states), 0.5f, 0.8f, 28, new Color(0.6f, 0.9f, 1f));
            if (now.Phase == Phase.Grid)
            {
                Text("Чекаємо, поки всі сядуть у машини", 0.5f, 0.35f, 36, Color.white);
                Help();
            }
            else if (now.Phase == Phase.Countdown)
            {
                Text(Mathf.CeilToInt(left).ToString(), 0.5f, 0.35f, 150, left < 3f ? new Color(1f, 0.6f, 0.2f) : Color.white);
                Help();
            }
            else if (_started == 0f || _phase != now.Phase)
                _started = Time.unscaledTime;
            _phase = now.Phase;
            if (now.Phase == Phase.Race && Time.unscaledTime - _started < 1.2f)
                Text("СТАРТ!", 0.5f, 0.35f, 130, new Color(0.4f, 1f, 0.4f));
            else if (now.Phase == Phase.Race && Driver.WrongWay)
                Text("Не туди!", 0.5f, 0.35f, 70, new Color(1f, 0.35f, 0.3f));
            if (now.Phase == Phase.Race && left > 0f)
                Text("Переможець уже на фініші! Лишилося " + Mathf.CeilToInt(left) + " с", 0.5f, 0.06f, 28, Color.white);
        }

        private float _started;
        private Phase _phase;

        private void Help() => Text("Предмет: " + Key(Plugin.UseKey.Value) + "   Занос: ручне гальмо   На дорогу: " + Key(Plugin.ResetKey.Value) + "   Камера: " + Key(Plugin.CameraKey.Value), 0.5f, 0.5f, 26, Color.white);

        private static string Key(KeyCode key) => key == KeyCode.Mouse0 ? "ліва кнопка миші" : key == KeyCode.Mouse1 ? "права кнопка миші" : key.ToString();

        private void Results(Picture now)
        {
            Text("Результати", 0.5f, 0.22f, 48, new Color(1f, 0.85f, 0.3f));
            int row = 0;
            foreach (Picture.Car car in now.Cars.OrderBy(c => c.Place))
                Text(car.Place + ".  " + Driver.NameOf(car.Id) + "   " + (car.Tenths > 0 ? Clock(car.Tenths) : now.Phase == Phase.Over ? "не доїхав" : "їде"), 0.5f, 0.29f + row++ * 0.038f, 30,
                    car.Id == Driver.Me ? new Color(0.6f, 0.9f, 1f) : Color.white);
        }

        private void Text(string text, float x, float y, int size, Color colour)
        {
            _style.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * _scale));
            Vector2 wide = _style.CalcSize(new GUIContent(text));
            // Never beyond the edge of the screen.
            float left = Mathf.Clamp(Screen.width * x - wide.x / 2f, 16f * _scale, Mathf.Max(16f * _scale, Screen.width - wide.x - 16f * _scale));
            var where = new Rect(left, Screen.height * y - wide.y / 2f, wide.x + 4f, wide.y);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(where.x + 2f * _scale, where.y + 2f * _scale, where.width, where.height), text, _style);
            _style.normal.textColor = colour;
            GUI.Label(where, text, _style);
        }

        // ------------------------------------------------------------------ pictures

        private const int MapSize = 200;

        private static Texture2D Round(int size, float hard)
        {
            var pixels = new Color32[size * size];
            float middle = (size - 1) / 2f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float far = new Vector2(i % size - middle, i / size - middle).magnitude / (size / 2f);
                pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - far) * hard));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D DrawMap(Track track)
        {
            var pixels = new Color32[MapSize * MapSize];
            // Dark first, then the road on it.
            foreach (KeyValuePair<float, Color32> pass in new[] { new KeyValuePair<float, Color32>(6.5f, new Color32(0, 0, 0, 170)), new KeyValuePair<float, Color32>(4f, new Color32(235, 235, 235, 230)) })
                foreach (Track.Slice s in track.Slices)
                {
                    float x = (s.At.X + 128f) / 256f * MapSize, y = (s.At.Z + 128f) / 256f * MapSize;
                    for (int v = Mathf.Max(0, (int)(y - pass.Key)); v <= Mathf.Min(MapSize - 1, (int)(y + pass.Key)); v++)
                        for (int u = Mathf.Max(0, (int)(x - pass.Key)); u <= Mathf.Min(MapSize - 1, (int)(x + pass.Key)); u++)
                            if ((u - x) * (u - x) + (v - y) * (v - y) < pass.Key * pass.Key)
                                pixels[v * MapSize + u] = pass.Value;
                }
            var texture = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void Map(Picture now)
        {
            if (_map == null)
                _map = DrawMap(Driver.Track);
            if (_dot == null)
                _dot = Round(24, 5f);
            float size = 260f * _scale;
            var where = new Rect(Screen.width - size - 24f * _scale, 24f * _scale, size, size);
            GUI.DrawTexture(where, _map);
            foreach (Picture.Car car in now.Cars.OrderBy(c => c.Id == Driver.Me).ThenByDescending(c => c.Place))
            {
                float dot = (car.Id == Driver.Me ? 20f : 15f) * _scale;
                GUI.color = car.Id == Driver.Me ? new Color(0.2f, 0.7f, 1f) : car.Place == 1 ? new Color(1f, 0.75f, 0.1f) : new Color(0.95f, 0.25f, 0.2f);
                GUI.DrawTexture(new Rect(where.x + (car.At.X + 128f) / 256f * size - dot / 2f, where.y + (1f - (car.At.Z + 128f) / 256f) * size - dot / 2f, dot, dot), _dot);
            }
            GUI.color = Color.white;
        }

        private void Smoke(float left)
        {
            if (_puff == null)
                _puff = Round(64, 1.6f);
            float strength = Mathf.Clamp01(left / 0.8f);
            for (int i = 0; i < 18; i++)
            {
                float size = Screen.height * (0.5f + i * 7 % 5 * 0.08f), t = Time.unscaledTime * (0.05f + i % 3 * 0.03f) + i * 0.37f;
                float x = Mathf.Repeat(i * 0.618f + t * 0.3f, 1.2f) - 0.1f, y = 0.2f + i * 5 % 9 / 9f * 0.6f + Mathf.Sin(t * 3f) * 0.04f;
                float grey = 0.35f + i % 4 * 0.07f;
                GUI.color = new Color(grey, grey, grey + 0.02f, 0.62f * strength);
                GUI.DrawTexture(new Rect(Screen.width * x - size / 2f, Screen.height * y - size / 2f, size, size), _puff);
            }
            GUI.color = Color.white;
        }
    }
}
