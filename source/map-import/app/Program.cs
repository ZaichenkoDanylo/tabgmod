using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HungerGames.Updater;

namespace HungerGames.MapImport
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly Settings _settings = Settings.Load(Settings.DefaultFolder);
        private readonly Steam _steam = Steam.Installed();
        private Dictionary<string, string> _maps = new Dictionary<string, string>();

        private readonly CheckedListBox _list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
        private readonly Button _browse = new Button { Text = "Вказати папку CS2…", AutoSize = true };
        private readonly Button _convert = new Button { Text = "Перетворити вибрані", Dock = DockStyle.Fill, Height = 44 };
        private readonly TextBox _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White };

        public MainForm()
        {
            Text = "Карти з моєї CS2 для TABG";
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(640, 560);
            StartPosition = FormStartPosition.CenterScreen;
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0),
                Text = "Програма читає карти з CS2 на цьому комп'ютері й робить із них файли для мода. Файли лишаються в тебе: не викладай їх і не пересилай. Кожен гравець перетворює карти зі своєї CS2.",
            });
            page.Controls.Add(_list);
            page.Controls.Add(_browse);
            page.Controls.Add(_convert);
            page.Controls.Add(_log);
            var about = new LinkLabel { AutoSize = true, Text = "Працює на Source 2 Viewer (ValveResourceFormat), s2v.app" };
            about.LinkClicked += (s, e) => System.Diagnostics.Process.Start("https://s2v.app");
            page.Controls.Add(about);
            Controls.Add(page);
            _browse.Click += (s, e) =>
            {
                using (var dialog = new FolderBrowserDialog { Description = "Папка Counter-Strike Global Offensive" })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        Find(dialog.SelectedPath);
            };
            _convert.Click += async (s, e) => await Convert();
            Shown += (s, e) => Find(_steam.CounterStrike);
        }

        private void Log(string text) => BeginInvoke((Action)(() => _log.AppendText(text + Environment.NewLine)));

        private void Find(string game)
        {
            _maps = game == null ? new Dictionary<string, string>() : Exporter.Maps(game);
            _list.Items.Clear();
            _list.Items.AddRange(_maps.Keys.Cast<object>().ToArray());
            Log(_maps.Count == 0 ? "Не бачу карт CS2. Вкажи папку гри." : "Карт у CS2: " + _maps.Count + ". Познач потрібні.");
        }

        private async Task Convert()
        {
            List<string> chosen = _list.CheckedItems.Cast<string>().ToList();
            List<string> targets = Targets();
            if (chosen.Count == 0 || targets.Count == 0)
            {
                Log(chosen.Count == 0 ? "Познач хоча б одну карту." : "Мод ще не встановлено: не бачу ні копії гри, ні сервера.");
                return;
            }
            _convert.Enabled = _browse.Enabled = _list.Enabled = false;
            UseWaitCursor = true;
            foreach (string id in chosen)
            {
                Log("");
                Log(id);
                try
                {
                    await Task.Run(() => One(id, targets));
                }
                catch (Exception e)
                {
                    Log("Не вийшло: " + (e is UserException ? e.Message : e.ToString()));
                }
            }
            _convert.Enabled = _browse.Enabled = _list.Enabled = true;
            UseWaitCursor = false;
        }

        private void One(string id, List<string> targets)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var exporter = new Exporter(Path.Combine(_settings.Folder, "import"), Log);
            using (var downloader = new Downloader())
                exporter.GetTool(downloader);
            byte[] map = exporter.Convert(_maps[id], id);
            foreach (string folder in targets)
            {
                Files.WriteAtomic(Path.Combine(folder, id + ".hgmap"), map);
                Log("Записано: " + Path.Combine(folder, id + ".hgmap"));
            }
            // Players compare these: the server only takes those whose map is the same.
            Log("Готово за " + watch.Elapsed.TotalSeconds.ToString("0") + " с. Код карти: " + Files.Sha256(map).Substring(0, 8) + " (має збігатися в усіх гравців).");
        }

        /// <summary>The map folders of the modded copy and of the server, whichever this computer has.</summary>
        private List<string> Targets()
        {
            string client = _settings.ModdedCopyFolder;
            string server = _settings.ServerFolder != null && Steam.IsServer(_settings.ServerFolder) ? _settings.ServerFolder : _steam.Server;
            var folders = new List<string>();
            if (File.Exists(Path.Combine(client, "BepInEx", "plugins", "HungerGames.Client.dll")))
                folders.Add(client);
            if (server != null && File.Exists(Path.Combine(server, "BepInEx", "plugins", "HungerGames.Server.dll")))
                folders.Add(server);
            return folders.Select(f => Path.Combine(f, "BepInEx", "plugins", "HungerGames.Maps")).ToList();
        }
    }
}
