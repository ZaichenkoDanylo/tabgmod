using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HungerGames.Updater
{
    /// <summary>The host's tab: which map comes next, the match's and the server's settings, start and stop.</summary>
    internal sealed class ServerPage : UserControl
    {
        /// <summary>One setting: where it is kept and how the window shows it.</summary>
        private sealed class Field
        {
            public string Section, Key;
            /// <summary>The mod's file it is in. The server reads the files of the weapons, the tablet and the race only when it starts.</summary>
            public string File = ModConfigFile.Arena;
            public Control Control;
            public Func<string> Read;
            public Action<string> Show;
            /// <summary>The file has this key.</summary>
            public bool Exists;
            /// <summary>The value right after loading. Only what differs from it is saved.</summary>
            public string Shown;
            public bool InMod => Section != null;
        }

        private sealed class Choice
        {
            public string Id, Name;
            public override string ToString() => Name;
        }

        /// <summary>A choice of one thing or a random one, and the list that the random one comes from.</summary>
        private sealed class Shuffle
        {
            private const string Random = "Random";
            /// <summary>Still on trial: the server only shuffles these in when the list names them.</summary>
            private static readonly string[] OnlyByName = { "Race" };
            public string Section, Key;
            public readonly ComboBox One = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
            public readonly CheckedListBox Pool = new CheckedListBox { CheckOnClick = true, Width = 260, Height = 112, IntegralHeight = false };
            private Field _pool;

            public string Id => ((Choice)One.SelectedItem)?.Id ?? Random;
            public IEnumerable<string> Ids => Pool.Items.Cast<Choice>().Select(c => c.Id);

            public Field[] Fields()
            {
                One.SelectedIndexChanged += (s, e) => EnablePool();
                _pool = new Field { Section = Section, Key = "RandomFrom", Control = Pool, Read = ReadPool, Show = ShowPool };
                return new[] { new Field { Section = Section, Key = Key, Control = One, Read = () => Id, Show = ShowOne }, _pool };
            }

            public void Fill(string random, IEnumerable<Choice> choices)
            {
                One.Items.Clear();
                Pool.Items.Clear();
                One.Items.Add(new Choice { Id = Random, Name = random });
                foreach (Choice choice in choices)
                {
                    One.Items.Add(choice);
                    Pool.Items.Add(choice);
                }
            }

            public void EnablePool() => Pool.Enabled = _pool.Exists && Id == Random;

            public bool NothingTicked => Pool.Enabled && Pool.CheckedItems.Count == 0;

            private void ShowOne(string text)
            {
                string wanted = text.Replace(" ", "");
                One.SelectedItem = One.Items.Cast<Choice>().FirstOrDefault(c => c.Id.Equals(wanted, StringComparison.OrdinalIgnoreCase)) ?? One.Items[0];
            }

            private void ShowPool(string text)
            {
                var wanted = new HashSet<string>(text.Split(',').Select(m => m.Replace(" ", "")).Where(m => m.Length > 0), StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < Pool.Items.Count; i++)
                    Pool.SetItemChecked(i, wanted.Count == 0 ? !OnlyByName.Contains(((Choice)Pool.Items[i]).Id) : wanted.Contains(((Choice)Pool.Items[i]).Id));
            }

            /// <summary>An empty list means everything but <see cref="OnlyByName"/>, also what comes later.</summary>
            private string ReadPool()
            {
                List<string> ticked = Pool.CheckedItems.Cast<Choice>().Select(c => c.Id).ToList();
                return ticked.SequenceEqual(Ids.Except(OnlyByName)) ? "" : string.Join(", ", ticked);
            }
        }

        private readonly Func<string> _folder, _copyFolder;
        /// <summary>How the files were when they were read.</summary>
        private string _stamp;
        private readonly Downloader _downloader;
        private readonly List<Field> _fields = new List<Field>();
        private readonly ToolTip _tips = new ToolTip { AutoPopDelay = 20000 };

        private readonly Label _state = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 12, 3) };
        private readonly Button _start = Button("Запустити"), _stop = Button("Зупинити"), _restart = Button("Перезапустити");
        private readonly Button _save = Button("Зберегти"), _reload = Button("Скасувати зміни"), _files = Button("Відкрити папку сервера"), _report = Button("Зібрати журнали");
        private readonly Label _message = new Label { AutoSize = true, MaximumSize = new Size(600, 0), Margin = new Padding(3, 6, 3, 6) };
        private readonly Choice _classic = new Choice { Id = "Classic", Name = "Без нової зброї" };
        private readonly Shuffle _modes = new Shuffle { Section = "Modes", Key = "Mode" };
        private readonly Shuffle _maps = new Shuffle { Section = "Maps", Key = "Map" };
        private readonly TableLayoutPanel _table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
        private readonly Timer _timer = new Timer { Interval = 2000 };
        private bool _busy;

        private static Button Button(string text) => new Button { Text = text, AutoSize = true, Height = 32 };

        public ServerPage(Func<string> folder, Func<string> copyFolder, Downloader downloader)
        {
            _folder = folder;
            _copyFolder = copyFolder;
            _downloader = downloader;
            Dock = DockStyle.Fill;

            Heading("Режим");
            Row("Наступний режим", _modes.One, "Якщо вибрана карта не підходить до режиму, сервер візьме іншу. Стандартна карта підходить лише до стандартного режиму.");
            Row("Випадковий обирається з", _modes.Pool, null);
            _modes.Pool.Height = 58;
            _fields.AddRange(_modes.Fields());

            Heading("Карта");
            Row("Наступна карта", _maps.One, null);
            Row("Випадкова обирається з", _maps.Pool, "Якщо позначено все, нові карти теж потраплятимуть у вибір.");
            _fields.AddRange(_maps.Fields());

            Heading("Матч");
            Pick("General", "Weapons", "Зброя", "Стандартний режим завжди без нової зброї.", "Mixed", "Уся, разом із новою", "Medieval", "Ближній бій, луки й арбалети");
            Number("Arena", "ZoneStartRadius", "Радіус зони на початку, м", 0, 1000, "0: уся карта. Для 2–4 гравців спробуй 130.");
            Number("Timing", "FreezeSeconds", "Очікування на п'єдесталах, с", 0, 600, null);
            Number("Timing", "GraceSeconds", "До першого звуження зони, с", 0, 3600, null);
            Number("Timing", "ShrinkSeconds", "Одне звуження триває, с", 1, 3600, null);
            Number("Timing", "HoldSeconds", "Пауза між звуженнями, с", 0, 3600, null);
            Number("Timing", "ZoneDamagePerSecond", "Шкода поза зоною за секунду", 0, 1000, "Під час першого звуження. У гравця 100 здоров'я.", 1);
            Number("Timing", "ZoneDamageGrowth", "Кожне звуження додає шкоди", 0, 1000, "0: шкода завжди однакова.", 1);
            Number("Respawn", "Respawns", "Відроджень на гравця", 0, 10, "Лише в режимі «Голодні ігри». 0: без відродження.");
            Number("Arena", "Seed", "Число для круглої арени", int.MinValue, int.MaxValue, "Інше число дає інший рельєф. 0: новий щоматчу.");
            Check("Test", "SoloTest", "Соло-тест: матч починається з одним гравцем");
            Check("General", "Spectators", "Після вибуття можна дивитися за іншими");
            Check("General", "KickWithoutMod", "Відключати гравців без мода");

            Heading("Лут");
            Number("Loot", "ItemsPerChest", "Речей у кожній скрині", 1, 8, null);
            Number("Loot", "CentreRefillSeconds", "Скрині в центрі оновлюються кожні, с", 0, 3600, "0: ніколи.");

            Heading("Лакі-блоки й автомати в «Голодних іграх»");
            int first = _fields.Count;
            Check("Lucky", "OnHungerGames", "Лакі-блоки й автомати на картах «Голодних ігор»");
            Number("Lucky", "HungerGamesBlocks", "Скільки там лакі-блоків", 0, 100, "Діє лише з галочкою вище.");
            Number("Lucky", "HungerGamesMachines", "Скільки там автоматів", 0, 30, "Теж лише з галочкою.");
            InFile(first, ModConfigFile.Tablet, "Ці налаштування діють після перезапуску сервера.");

            Heading("Стандартна карта TABG");
            Number(null, "CarSpawnRate", "Машини", 0, 1, "Від 0 до 1. 0: машин немає, 1: усі.", 1);
            Check(null, "AllowRespawnMinigame", "Мінігра за відродження");

            Heading("Нова зброя");
            first = _fields.Count;
            Number("Server", "Frequency", "Як часто трапляється", 0, 5, "1: приблизно кожна п'ята зброя, 2: удвічі частіше, 0: вимкнено.", 1);
            Check("Test", "GiveAll", "Тест: уся нова зброя лежить біля кожного гравця на старті");
            Check("Server", "KickWithoutWeapons", "Відключати гравців без нової зброї в моді");
            InFile(first, ModConfigFile.Weapons, "Налаштування нової зброї діють після перезапуску сервера.");

            Heading("Режим «Стандарт+»");
            first = _fields.Count;
            Number("Tablet", "OnePer", "Один планшет на стільки речей", 0, 100000, "Менше число: планшетів більше. 0: планшетів немає.");
            Number("Tablet", "CursedOnePer", "Один проклятий планшет на стільки речей", 0, 100000, "Менше число: планшетів більше. 0: планшетів немає.");
            Number("Tablet", "RevealSeconds", "Засвіченого гравця видно, с", 5, 120, null);
            Check("Test", "GiveTablets", "Тест: по чотири планшети кожного виду, вибрати можна й себе");
            Number("Lucky", "Blocks", "Лакі-блоків на карті", 0, 400, null);
            Number("Lucky", "Machines", "Ігрових автоматів на карті", 0, 100, null);
            Check("Test", "LuckyAtLanding", "Тест: шість лакі-блоків і автомат там, де приземлишся");
            InFile(first, ModConfigFile.Tablet, "Налаштування «Стандарту+» діють після перезапуску сервера.");

            Heading("Транспорт у «Стандарті+»");
            first = _fields.Count;
            Number("Vehicles", "Btrs", "БТР за матч", 0, 6, null);
            Number("Vehicles", "Helicopters", "Вертольотів за матч", 0, 6, null);
            Number("Vehicles", "FirstMinutes", "Перший падає через, хв", 0, 60, "Від початку матчу.", 1);
            Number("Vehicles", "EveryMinutes", "Наступні падають кожні, хв", 0.5m, 60, null, 1);
            Number("Vehicles", "Motorcycles", "Мотоциклів на карті", 0, 40, null);
            Number("Vehicles", "Rockets", "Ракет на карті", 0, 40, null);
            Number("Vehicles", "ClownCars", "Клоунських машин на карті", 0, 40, null);
            Number("Vehicles", "BtrHealth", "Міцність БТР", 100, 20000, "Кулі завдають йому лише третину шкоди.");
            Number("Vehicles", "HelicopterHealth", "Міцність вертольота", 100, 20000, null);
            Number("Vehicles", "HelicopterRockets", "Звичайних ракет у вертольота", 0, 8, null);
            Number("Vehicles", "HelicopterRocketDamage", "Найбільша шкода від такої ракети", 0, 200, "У гравця 100 здоров'я.");
            Number("Vehicles", "HelicopterMissiles", "Керованих ракет у вертольота", 0, 4, "Їх наводить пілот.");
            Number("Vehicles", "HelicopterMissileDamage", "Найбільша шкода від керованої", 0, 200, null);
            Number("Vehicles", "MotorcycleHealth", "Міцність мотоцикла", 100, 20000, null);
            Number("Vehicles", "RocketHealth", "Міцність ракети", 100, 20000, null);
            Number("Vehicles", "ClownCarHealth", "Міцність клоунської машини", 100, 20000, null);
            Check("Test", "VehiclesAtLanding", "Тест: увесь транспорт біля першого, хто приземлиться");
            InFile(first, ModConfigFile.Vehicles, "Налаштування транспорту діють після перезапуску сервера.");

            Heading("Перегони, пробний режим");
            first = _fields.Count;
            Number("Server", "Laps", "Кіл", 1, 9, null);
            Number("Server", "TopSpeed", "Найбільша швидкість, м/с", 12, 45, null);
            Number("Server", "FinishSeconds", "Решта доїжджає після переможця, с", 0, 600, null);
            InFile(first, ModConfigFile.Race, "Налаштування перегонів діють після перезапуску сервера.");

            Heading("Сервер");
            TextField("ServerName", "Назва", "Лише англійські слова зі списку, дозволеного TABG.");
            TextField("ServerDescription", "Опис", "Теж лише дозволені слова. /n: новий рядок.");
            TextField("Password", "Пароль", "Порожньо: без пароля.");
            Number(null, "MaxPlayers", "Найбільше гравців", 1, 253, "На карті Hunger Games місць не більше, ніж п'єдесталів.");
            Pick(null, "TeamMode", "Команди", "Мод розрахований на гру поодинці.", "SOLO", "Кожен за себе", "DUO", "По двоє", "SQUAD", "По четверо");
            Number(null, "PlayersToStart", "Скільки гравців запускає відлік", 1, 253, "Постав кількість друзів, щоб ніхто не спізнився.");
            Number(null, "Countdown", "Відлік перед матчем, с", 1, 3600, null);
            Check(null, "UseTimedForceStart", "Починати, якщо всіх чекаємо надто довго");
            Number(null, "MinPlayersToForceStart", "Для цього треба гравців щонайменше", 1, 253, null);
            Number(null, "ForceStartTime", "І чекати, с", 0, 86400, null);

            // Scrolling the page mustn't change the number or choice under the mouse.
            foreach (Field field in _fields.Where(f => f.Control is NumericUpDown || f.Control is ComboBox))
                field.Control.MouseWheel += (s, e) =>
                {
                    if (e is HandledMouseEventArgs handled)
                        handled.Handled = true;
                };

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 0) };
            top.Controls.AddRange(new Control[] { _state, _start, _stop, _restart });
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
            bottom.Controls.AddRange(new Control[] { _save, _reload, _files, _report, _message });
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8) };
            scroll.Controls.Add(_table);
            Controls.Add(scroll);
            Controls.Add(top);
            Controls.Add(bottom);

            _save.Click += async (s, e) => await Save(true);
            _reload.Click += (s, e) => LoadFiles();
            _files.Click += (s, e) => Process.Start(_folder());
            _report.Click += async (s, e) => await MakeReport();
            _start.Click += async (s, e) => await Server("Запускаю сервер…", false, true);
            _stop.Click += async (s, e) => await Server("Зупиняю сервер…", true, false);
            _restart.Click += async (s, e) => await Server("Перезапускаю сервер…", true, true);
            _timer.Tick += (s, e) =>
            {
                LoadIfChanged();
                ShowState();
            };
            VisibleChanged += (s, e) => _timer.Enabled = Visible;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _tips.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- building the rows

        private void Heading(string text)
        {
            var label = new Label { Text = text, AutoSize = true, Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(3, 12, 3, 4) };
            _table.Controls.Add(label);
            _table.SetColumnSpan(label, 2);
        }

        private void Row(string name, Control control, string tip)
        {
            _table.Controls.Add(new Label { Text = name, AutoSize = true, Margin = new Padding(3, 7, 12, 3) });
            if (tip == null)
            {
                _table.Controls.Add(control);
                return;
            }
            _tips.SetToolTip(control, tip);
            var cell = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            cell.Controls.Add(control);
            cell.Controls.Add(new Label { Text = tip, AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(300, 0), Margin = new Padding(3, 0, 3, 5) });
            _table.Controls.Add(cell);
        }

        /// <summary>Says which file the fields from this one on belong to, and shows a note below them.</summary>
        private void InFile(int first, string file, string text)
        {
            foreach (Field field in _fields.Skip(first))
                field.File = file;
            var note = new Label { Text = text, AutoSize = true, ForeColor = SystemColors.GrayText };
            _table.Controls.Add(note);
            _table.SetColumnSpan(note, 2);
        }

        /// <summary>The mod's files, by name.</summary>
        private static Dictionary<string, ModConfigFile> ModFiles(string folder) =>
            new[] { ModConfigFile.Arena, ModConfigFile.Weapons, ModConfigFile.Tablet, ModConfigFile.Race, ModConfigFile.Vehicles }.ToDictionary(n => n, n => new ModConfigFile(folder, n));

        private void Number(string section, string key, string name, decimal least, decimal most, string tip, int decimals = 0)
        {
            var box = new NumericUpDown { Minimum = least, Maximum = most, DecimalPlaces = decimals, Increment = most == 1 ? 0.1m : 1, Width = 110 };
            Row(name, box, tip);
            _fields.Add(new Field
            {
                Section = section, Key = key, Control = box,
                Read = () => box.Value.ToString("0.###", CultureInfo.InvariantCulture),
                Show = text =>
                {
                    decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value);
                    // Show 7.5 as 7.5 even where whole numbers are usual.
                    box.DecimalPlaces = Math.Max(decimals, value == Math.Truncate(value) ? 0 : 2);
                    box.Value = Math.Max(least, Math.Min(most, value));
                },
            });
        }

        private void Check(string section, string key, string name)
        {
            var box = new CheckBox { Text = name, AutoSize = true };
            _table.Controls.Add(box);
            _table.SetColumnSpan(box, 2);
            _fields.Add(new Field
            {
                Section = section, Key = key, Control = box,
                Read = () => box.Checked ? "true" : "false",
                Show = text => box.Checked = text.Equals("true", StringComparison.OrdinalIgnoreCase),
            });
        }

        private void TextField(string key, string name, string tip)
        {
            var box = new TextBox { Width = 300 };
            Row(name, box, tip);
            _fields.Add(new Field { Key = key, Control = box, Read = () => box.Text.Trim(), Show = text => box.Text = text });
        }

        private void Pick(string section, string key, string name, string tip, params string[] choices)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
            for (int i = 0; i < choices.Length; i += 2)
                box.Items.Add(new Choice { Id = choices[i], Name = choices[i + 1] });
            Row(name, box, tip);
            _fields.Add(new Field
            {
                Section = section, Key = key, Control = box,
                Read = () => ((Choice)box.SelectedItem)?.Id ?? choices[0],
                Show = text => box.SelectedItem = box.Items.Cast<Choice>().FirstOrDefault(c => c.Id.Equals(text, StringComparison.OrdinalIgnoreCase)) ?? box.Items[0],
            });
        }

        private Field Value(string section, string key) => _fields.FirstOrDefault(f => f.Section == section && f.Key == key);

        // ---- maps

        private static string Pretty(string map) =>
            map == ServerMaps.Island ? "Кругла арена" : map == ServerMaps.Original ? "Стандартна карта TABG" : Regex.Replace(map, "(?<=[a-z])(?=[A-Z0-9])", " ");

        // ---- loading and saving

        public void LoadFiles()
        {
            string folder = _folder();
            _message.Text = "";
            _save.Enabled = _reload.Enabled = _files.Enabled = folder != null;
            if (folder == null)
                return;
            try
            {
                _stamp = ServerFiles.Stamp(folder);
                _maps.Fill("Випадкова", ServerMaps.In(folder).Select(m => new Choice { Id = m, Name = Pretty(m) }));
                _modes.Fill("Випадковий", ServerModes.In(folder).Select(m => new Choice { Id = m.Key, Name = m.Value }));
                Dictionary<string, ModConfigFile> mods = ModFiles(folder);
                ModConfigFile mod = mods[ModConfigFile.Arena];
                var game = new GameSettingsFile(folder);
                // Mods before 3.6 don't know this value.
                var weaponChoices = (ComboBox)Value("General", "Weapons").Control;
                Choice classic = weaponChoices.Items.Cast<Choice>().FirstOrDefault(c => c.Id == _classic.Id);
                if (mod.Get("Modes", "Mode") == null && classic != null)
                    weaponChoices.Items.Remove(classic);
                else if (mod.Get("Modes", "Mode") != null && classic == null)
                    weaponChoices.Items.Insert(1, _classic);
                foreach (Field field in _fields)
                {
                    string text = (field.InMod ? (SettingsFile)mods[field.File] : game).Get(field.Section, field.Key);
                    // Without the key the server uses a default that the window doesn't know. Texts are simply empty then.
                    field.Control.Enabled = text != null || (!field.InMod && field.Control is TextBox);
                    field.Show(text ?? "");
                    field.Exists = text != null;
                    field.Shown = field.Read();
                }
                _maps.EnablePool();
                _modes.EnablePool();
                if (!File.Exists(ModConfigFile.PathIn(folder)))
                    _message.Text = "Налаштувань мода ще немає. Запусти сервер один раз, зачекай хвилину, і вони з'являться тут.";
                else if (!Value("Maps", "Map").Exists)
                    _message.Text = "Вибір карт з'явиться з версією мода 3.0 після першого запуску сервера.";
                else if (!Value("Modes", "Mode").Exists)
                    _message.Text = "Вибір режиму та «Без нової зброї» з'являться після першого запуску сервера з версією мода 3.6.";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _message.Text = "Не вдалося прочитати налаштування: " + e.Message;
            }
            ShowState();
        }

        /// <summary>
        /// Reads the files again if the server or somebody changed them since, or if maps were added or removed, unless
        /// that would lose unsaved changes.
        /// </summary>
        public void LoadIfChanged()
        {
            string folder = _folder();
            if (folder != null && Changed.Count == 0 && (!ServerMaps.In(folder).SequenceEqual(_maps.Ids) || ServerFiles.Stamp(folder) != _stamp))
                LoadFiles();
        }

        private List<Field> Changed => _fields.Where(f => f.Control.Enabled && f.Read() != f.Shown).ToList();

        /// <summary>False when the settings couldn't be saved.</summary>
        private async Task<bool> Save(bool askToRestart)
        {
            string folder = _folder();
            if (_maps.NothingTicked || _modes.NothingTicked)
            {
                _message.Text = _maps.NothingTicked ? "Познач хоча б одну карту для випадкового вибору." : "Познач хоча б один режим для випадкового вибору.";
                return false;
            }
            List<Field> changed = Changed;
            List<string> wanted = changed.Select(f => f.Read()).ToList();
            bool restart = false;
            Busy(true);
            try
            {
                string names = string.Join(" ", changed.Where(f => f.Key == "ServerName" || f.Key == "ServerDescription").Select(f => f.Read()));
                List<string> unknown = names.Length == 0 ? new List<string>() : await Task.Run(() => AllowedWords.Unknown(_downloader, names));

                // Read the files again: the server or a person may have changed other lines meanwhile.
                Dictionary<string, ModConfigFile> mods = ModFiles(folder);
                var game = new GameSettingsFile(folder);
                foreach (Field field in changed)
                    (field.InMod ? (SettingsFile)mods[field.File] : game).Set(field.Section, field.Key, field.Read());
                bool cleaned = mods[ModConfigFile.Arena].RemoveLeftovers();
                foreach (KeyValuePair<string, ModConfigFile> file in mods)
                    if ((cleaned && file.Key == ModConfigFile.Arena) || changed.Any(f => f.InMod && f.File == file.Key))
                        file.Value.Save();
                if (changed.Any(f => !f.InMod))
                    game.Save();

                LoadFiles();
                bool running = GameServer.IsRunning(folder);
                restart = running && changed.Count > 0;
                _message.Text = changed.Count == 0 && !cleaned ? "Змін немає."
                    : running ? "Збережено. Подіє після наступного матчу, а зміни нової зброї, «Стандарту+» й перегонів лише після перезапуску сервера."
                    : "Збережено.";
                List<string> lost = changed.Where((f, i) => f.Read() != wanted[i]).Select(f => f.Key).ToList();
                if (lost.Count > 0)
                {
                    _message.Text = "Файл налаштувань не прийняв зміни: " + string.Join(", ", lost) + ". Натисни «Зібрати журнали» і надішли архів.";
                    return false;
                }
                if (unknown.Count > 0)
                    _message.Text += "\nЦих слів немає у списку TABG, тож сервер може не з'явитися в грі: " + string.Join(", ", unknown);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _message.Text = "Не вдалося зберегти: " + e.Message;
                return false;
            }
            finally
            {
                Busy(false);
            }
            if (askToRestart && restart && MessageBox.Show(this, "Карту й правила цього матчу сервер уже підготував, тож зміни подіють лише після нього.\n\n"
                + "Перезапустити сервер зараз, щоб вони подіяли одразу? Усіх гравців буде відключено.", "Збережено", MessageBoxButtons.YesNo) == DialogResult.Yes)
                await Server("Перезапускаю сервер…", true, true, true);
            return true;
        }

        private async Task MakeReport()
        {
            string zip = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "HungerGames-logs.zip");
            string folder = _folder();
            string about = "Program " + typeof(ServerPage).Assembly.GetName().Version + ", " + Environment.OSVersion + ", " + DateTime.Now
                + "\r\nServer folder: " + folder + "\r\nMap in the window: " + _maps.Id + ", mode: " + _modes.Id + ", not saved yet: " + string.Join(", ", Changed.Select(f => f.Key))
                + "\r\nMap that is ready: " + (folder == null ? null : ServerMaps.Ready(folder)) + "\r\nRunning servers:\r\n" + Report.Servers();
            _report.Enabled = false;
            try
            {
                await Task.Run(() => Report.Write(zip, folder, _copyFolder(), about, GameLog.LocalLow));
                _message.Text = "Журнали лежать на робочому столі: HungerGames-logs.zip. Пароль сервера, ключі входу й номери акаунтів прибрано, імена гравців могли лишитися.";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _message.Text = "Не вдалося зібрати журнали: " + e.Message;
            }
            finally
            {
                _report.Enabled = true;
            }
        }

        // ---- the server itself

        private void Busy(bool busy)
        {
            _busy = busy;
            _save.Enabled = _reload.Enabled = !busy;
            ShowState();
        }

        private void ShowState()
        {
            string folder = _folder();
            bool running = folder != null && GameServer.IsRunning(folder);
            string ready = running ? ServerMaps.Ready(folder) : null;
            _state.Text = folder == null ? "Папку сервера не вказано" : running ? "Сервер працює" + (ready == null ? "" : ". Карта: " + Pretty(ready)) : "Сервер зупинено";
            _state.ForeColor = running ? Color.ForestGreen : SystemColors.ControlText;
            _save.Text = !_busy && Changed.Count > 0 ? "● Зберегти зміни" : "Зберегти";
            _start.Enabled = !_busy && folder != null && !running;
            _stop.Enabled = _restart.Enabled = !_busy && running;
        }

        private async Task Server(string text, bool stop, bool start, bool confirmed = false)
        {
            if (stop && !confirmed && MessageBox.Show(this, "Усіх гравців буде відключено. Продовжити?", "Сервер", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            // What the window shows is what the server should start with.
            if (start && Changed.Count > 0 && !await Save(false))
                return;
            string folder = _folder();
            _message.Text = text;
            Busy(true);
            try
            {
                await Task.Run(() =>
                {
                    if (stop)
                        GameServer.Stop(folder);
                    if (start)
                        GameServer.Start(folder);
                });
                _message.Text = start ? "Сервер завантажується, це може тривати близько хвилини." : "Сервер зупинено.";
            }
            catch (Exception e) when (e is UserException || e is System.ComponentModel.Win32Exception)
            {
                _message.Text = e.Message;
            }
            finally
            {
                Busy(false);
            }
        }
    }
}
