using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    internal sealed class MainForm : System.Windows.Forms.Form
    {
        private readonly Library _library = new Library();
        private World _world;
        private Finder _finder;
        private bool _busy, _filling;

        private readonly MapView _view = new MapView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0) };
        private readonly Button _file = Wide("Вибрати архів карти…"), _folder = Wide("Вибрати папку світу…");
        private readonly TextBox _title = new TextBox { Dock = DockStyle.Top }, _author = new TextBox { Dock = DockStyle.Top };
        private readonly RadioButton _hungerGames = new RadioButton { Text = "Hunger Games: п'єдестали, зона, скрині", AutoSize = true };
        private readonly RadioButton _scattered = new RadioButton { Text = "Вільний бій: випадкові старти, без зони", AutoSize = true };
        private readonly Label _found = Caption(""), _radius = Caption("");
        private readonly Button _make = new Button { Text = "Зробити карту", Dock = DockStyle.Top, Height = 46, Enabled = false };
        private readonly Button _friends = Wide("Показати файл для друзів");
        private readonly TextBox _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White };
        private readonly Panel _options = new Panel { Dock = DockStyle.Top, AutoSize = true, Enabled = false };
        private string _shared;

        private static Button Wide(string text) => new Button { Text = text, Dock = DockStyle.Top, Height = 34 };
        private static Label Caption(string text) => new Label { Text = text, AutoSize = true, MaximumSize = new Size(300, 0), Margin = new Padding(0, 8, 0, 2) };

        public MainForm(string open)
        {
            Text = "Карти з Minecraft для TABG";
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(1080, 720);
            MinimumSize = new Size(860, 640);
            StartPosition = FormStartPosition.CenterScreen;
            AllowDrop = true;

            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14) };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(_view, 0, 0);
            var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0) };
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var options = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Margin = new Padding(0) };
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (Control c in new Control[] { Caption("Назва карти"), _title, Caption("Автор карти (щоб згадати його в грі)"), _author, Caption("Режим"), _hungerGames, _scattered, _found, _radius })
                options.Controls.Add(c);
            _options.Controls.Add(options);
            foreach (Control c in new Control[] { _file, _folder, _options, _make, _friends })
            {
                side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                side.Controls.Add(c);
            }
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.Controls.Add(_log);
            page.Controls.Add(side, 1, 0);
            Controls.Add(page);
            _friends.Enabled = false;
            _view.Hint = "Перетягни сюди архів або папку карти Minecraft: Java Edition\n\nабо готову карту .hgmap від друга";

            DragEnter += (s, e) => e.Effect = !_busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += async (s, e) =>
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                    await Open(files);
            };
            _file.Click += async (s, e) =>
            {
                using (var dialog = new OpenFileDialog { Title = "Архів карти Minecraft", Multiselect = true, Filter = "Карти|*.zip;*.rar;*.7z;*.gz;*.tar;*.hgmap;level.dat|Усі файли|*.*" })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        await Open(dialog.FileNames);
            };
            _folder.Click += async (s, e) =>
            {
                using (var dialog = new FolderBrowserDialog { Description = "Папка світу, де лежить level.dat", SelectedPath = Saves() })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        await Open(new[] { dialog.SelectedPath });
            };
            _make.Click += async (s, e) => await Make();
            _friends.Click += (s, e) => Process.Start("explorer.exe", "/select,\"" + _shared + "\"");
            _hungerGames.CheckedChanged += (s, e) =>
            {
                if (_filling || _finder == null)
                    return;
                _finder.Plan.Scattered = !_hungerGames.Checked;
                Describe();
            };
            _view.RadiusChanged += Describe;
            _view.MiddleMoved += () => Try(() =>
            {
                // Pedestals belong to the middle that was found; round another one the program makes its own.
                _finder.Moved();
                Describe();
            });
            FormClosed += (s, e) => _world?.Dispose();
            Shown += async (s, e) =>
            {
                if (_library.Targets().Count == 0)
                    Log("Мода ще немає на цьому комп'ютері. Карту зробити можна, але сама вона нікуди не встановиться. Спершу постав мод через HungerGames-TABG.exe.");
                if (open != null)
                    await Open(new[] { open });
            };
        }

        private static string Saves()
        {
            string saves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "saves");
            return Directory.Exists(saves) ? saves : "";
        }

        private void Log(string text)
        {
            if (InvokeRequired)
                BeginInvoke((Action)(() => Log(text)));
            else
                _log.AppendText(text + Environment.NewLine);
        }

        private void Try(Action action)
        {
            try
            {
                action();
            }
            catch (UserException e)
            {
                Log(e.Message);
            }
        }

        private async Task Work(Action work, Action after)
        {
            _busy = true;
            _file.Enabled = _folder.Enabled = _options.Enabled = _make.Enabled = _view.Enabled = false;
            UseWaitCursor = true;
            try
            {
                await Task.Run(work);
                after();
            }
            catch (Exception e)
            {
                Log("Не вийшло: " + (e is UserException ? e.Message : e is OutOfMemoryException ? "не вистачило пам'яті. Закрий інші програми або зменш радіус." : e.ToString()));
            }
            _busy = UseWaitCursor = false;
            _file.Enabled = _folder.Enabled = true;
            _view.Enabled = _options.Enabled = _make.Enabled = _finder != null;
        }

        private async Task Open(string[] paths)
        {
            if (paths.All(Library.IsMap))
            {
                foreach (string path in paths)
                    await Work(() => Install(path), () => { });
                return;
            }
            _log.Clear();
            World world = null;
            Finder finder = null;
            _world?.Dispose();
            _world = null;
            _finder = null;
            _view.ShowWorld(null);
            await Work(() =>
            {
                FileSet files = FileSet.Of(paths[0], Path.GetTempPath());
                try
                {
                    List<string> roots = World.Find(files);
                    if (roots.Count > 1)
                        Log("Світів тут кілька. Беру найбільший: " + (roots[0].Length == 0 ? "головний" : roots[0].TrimEnd('/')) + ".");
                    world = new World(files, roots[0], paths[0]);
                    finder = new Finder(world, Log);
                }
                catch
                {
                    files.Dispose();
                    throw;
                }
            }, () =>
            {
                _world = world;
                _finder = finder;
                Fill();
            });
        }

        private void Install(string path)
        {
            (string id, string title, byte[] map) = Library.Open(path);
            List<string> places = _library.Install(id, map);
            Log(places.Count == 0 ? "Спершу постав мод через HungerGames-TABG.exe, а тоді додай карту ще раз." : "Карту «" + title + "» встановлено: " + string.Join(", ", places) + ".");
        }

        private void Fill()
        {
            _filling = true;
            _title.Text = _finder.Plan.Title;
            _author.Text = "";
            _hungerGames.Checked = !_finder.Plan.Scattered;
            _scattered.Checked = _finder.Plan.Scattered;
            _filling = false;
            _view.ShowWorld(_finder);
            Describe();
            if (_world.BadChunks > 0)
                Log("Пошкоджених шматків світу, які я пропустив: " + _world.BadChunks + ".");
            if (_finder.Unknown.Count > 0)
                Log("Цих блоків я не знаю, вони будуть сірими кубами: " + string.Join(", ", _finder.Unknown.Take(12)) + ".");
            Log("Перевір коло на карті: жовте коло показує межу гри, червоний хрестик показує центр. Їх можна тягнути мишкою, коліщатко змінює масштаб. Потім натисни «Зробити карту».");
        }

        private void Describe()
        {
            Plan plan = _finder.Plan;
            _found.Text = plan.Scattered ? "Гравці починають у випадкових місцях." : plan.Pedestals.Count > 0 ? "Знайдено п'єдесталів: " + plan.Pedestals.Count + "." : "П'єдесталів біля цього центру немає, тож старти стануть колом навколо нього.";
            _radius.Text = "Радіус карти: " + plan.Radius + " м.";
            _view.Invalidate();
        }

        private async Task Make()
        {
            Plan plan = _finder.Plan;
            plan.Title = _title.Text.Trim().Length > 0 ? _title.Text.Trim() : _world.Name;
            plan.Author = _author.Text.Trim();
            plan.Id = Library.FreeId(Finder.IdOf(plan.Title));
            var watch = Stopwatch.StartNew();
            Log("");
            await Work(() =>
            {
                byte[] map = Converter.Convert(_world, plan, Log, out Converter made);
                _shared = _library.Share(plan.Id, map);
                Spots spots = made.Result;
                Log("Готово за " + watch.Elapsed.TotalSeconds.ToString("0") + " с: «" + plan.Title + "», стартів " + spots.Starts.Count + ", скринь " + spots.Chests.Count + ", місць із лутом " + spots.Loot.Count(l => l.Kind != 0) + ".");
                List<string> places = _library.Install(plan.Id, map);
                if (places.Count > 0)
                    Log("Встановлено: " + string.Join(", ", places) + ". На вкладці «Сервер» карта називається " + plan.Id + ".");
                Log("Друзі з модом 3.7 або новішим отримають карту від сервера (" + (map.Length / 1048576.0).ToString("0.0") + " МБ). Якщо не вийде, надішли їм файл: хай перетягнуть його у вікно цієї програми.");
            }, () => { });
            _friends.Enabled = _shared != null;
            // Reading a big world again is quick, but keeping it takes a lot of memory.
            _world?.Forget();
            GC.Collect();
        }
    }
}
