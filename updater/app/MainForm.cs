using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HungerGames.Updater
{
    internal sealed class MainForm : Form
    {
        private readonly Settings _settings = Settings.Load(Settings.DefaultFolder);
        private readonly Steam _steam = Steam.Installed();
        private readonly Downloader _downloader = new Downloader();
        private readonly ModdedCopy _copy;
        private readonly Installer _installer;
        private Status _status;
        private bool _updaterFailed;
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly TabPage _serverTab = new TabPage("Сервер") { UseVisualStyleBackColor = true };
        private readonly ServerPage _server;

        private readonly Label _state = new Label { AutoSize = false, Font = new Font("Segoe UI Semibold", 13f), TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
        private readonly Label _notes = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 8) };
        private readonly Button _update = new Button { Text = "Оновити", Dock = DockStyle.Fill, Height = 44 };
        private readonly Button _play = new Button { Text = "Грати", Dock = DockStyle.Fill, Height = 44 };
        private readonly Button _check = new Button { Text = "Перевірити оновлення", Dock = DockStyle.Fill, Height = 44 };
        private readonly Button _minecraft = new Button { Text = "Додати карту з Minecraft", Dock = DockStyle.Fill, Height = 34 };
        private readonly Button _cs2 = new Button { Text = "Додати карту з CS2", Dock = DockStyle.Fill, Height = 34 };
        private readonly CheckBox _host = new CheckBox { Text = "На цьому комп'ютері стоїть сервер, оновлювати і його", AutoSize = true };
        private readonly TextBox _serverFolder = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
        private readonly Button _browse = new Button { Text = "Обрати папку…", AutoSize = true };
        private readonly TextBox _copyFolder = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
        private readonly Button _moveCopy = new Button { Text = "Змінити…", AutoSize = true };
        private readonly ProgressBar _progress = new ProgressBar { Dock = DockStyle.Fill, Height = 14 };
        private readonly TextBox _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White };

        public MainForm()
        {
            _copy = new ModdedCopy(_downloader, _settings.Folder, _settings.ModdedCopyFolder);
            _installer = new Installer(_settings, _steam, _downloader, _copy, Assembly.GetExecutingAssembly().GetName().Version)
            {
                Log = Log,
                Progress = (done, total) => Ui(() => _progress.Value = total > 0 ? (int)Math.Max(0, Math.Min(100, done * 100 / total)) : 0),
            };
            if (_settings.ServerFolder == null || !Steam.IsServer(_settings.ServerFolder))
                _settings.ServerFolder = _steam.Server;
            if (_settings.Host == null)
                _settings.Host = _settings.ServerFolder != null
                    && File.Exists(Path.Combine(_settings.ServerFolder, "BepInEx", "plugins", "HungerGames.Server.dll"));

            Text = "Hunger Games для TABG";
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(660, 600);
            MinimumSize = new Size(560, 420);
            StartPosition = FormStartPosition.CenterScreen;

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = new Padding(0) };
            for (int i = 0; i < 3; i++)
                buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            buttons.Controls.Add(_update, 0, 0);
            buttons.Controls.Add(_play, 1, 0);
            buttons.Controls.Add(_check, 2, 0);

            var maps = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 6) };
            for (int i = 0; i < 2; i++)
                maps.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            maps.Controls.Add(_minecraft, 0, 0);
            maps.Controls.Add(_cs2, 1, 0);

            var server = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0) };
            server.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            server.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            server.Controls.Add(_serverFolder, 0, 0);
            server.Controls.Add(_browse, 1, 0);

            var copy = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = new Padding(0) };
            copy.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            copy.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            copy.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            copy.Controls.Add(new Label { Text = "Копія гри з модом:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            copy.Controls.Add(_copyFolder, 1, 0);
            copy.Controls.Add(_moveCopy, 2, 0);

            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            // Long notes wrap instead of making the page wider than the window.
            page.SizeChanged += (s, e) => _notes.MaximumSize = new Size(Math.Max(100, page.ClientSize.Width - page.Padding.Horizontal - _notes.Margin.Horizontal), 0);
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            for (int i = 0; i < 7; i++)
                page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(_state);
            page.Controls.Add(_notes);
            page.Controls.Add(buttons);
            page.Controls.Add(maps);
            page.Controls.Add(copy);
            page.Controls.Add(_host);
            page.Controls.Add(server);
            page.Controls.Add(_progress);
            page.Controls.Add(_log);
            var game = new TabPage("Гра") { UseVisualStyleBackColor = true };
            game.Controls.Add(page);
            _tabs.TabPages.Add(game);
            _server = new ServerPage(() => _settings.ServerFolder, () => _copy.Folder, _downloader);
            _serverTab.Controls.Add(_server);
            Controls.Add(_tabs);

            _host.Checked = _settings.Host == true;
            _serverFolder.Text = _settings.ServerFolder ?? "";
            _copyFolder.Text = _copy.Folder;
            ShowServerRow();
            _host.CheckedChanged += async (s, e) =>
            {
                _settings.Host = _host.Checked;
                _settings.Save();
                ShowServerRow();
                if (!_host.Checked || _settings.ServerFolder != null)
                    await Check();
            };
            _browse.Click += async (s, e) => await Browse();
            _moveCopy.Click += async (s, e) => await BrowseCopy();
            _update.Click += async (s, e) => await Install();
            _play.Click += async (s, e) => await Play();
            _check.Click += async (s, e) => await Check();
            _minecraft.Click += async (s, e) => await OpenTool("TABG-MinecraftMaps.exe");
            _cs2.Click += async (s, e) => await OpenTool("TABG-MapImport.exe");
            // A map may have been added meanwhile, or the server has written its settings.
            Activated += (s, e) =>
            {
                if (_host.Checked)
                    _server.LoadIfChanged();
            };
            Shown += async (s, e) => await Check();
        }

        private void ShowServerRow()
        {
            _serverFolder.Visible = _browse.Visible = _host.Checked;
            if (_host.Checked && !_tabs.TabPages.Contains(_serverTab))
                _tabs.TabPages.Add(_serverTab);
            else if (!_host.Checked)
                _tabs.TabPages.Remove(_serverTab);
            if (_host.Checked)
                _server.LoadFiles();
        }

        private void Ui(Action action)
        {
            if (!IsHandleCreated || IsDisposed)
                return;
            if (InvokeRequired)
                BeginInvoke(action);
            else
                action();
        }

        private void Log(string text) => Ui(() => _log.AppendText(text + Environment.NewLine));

        private void Busy(bool busy)
        {
            _update.Enabled = !busy && _status != null && !_status.UpToDate;
            _play.Enabled = !busy && _installer.CanPlay;
            _minecraft.Enabled = _cs2.Enabled = _check.Enabled = _host.Enabled = _browse.Enabled = _moveCopy.Enabled = !busy;
            UseWaitCursor = busy;
        }

        /// <summary>Run work off the window's thread; false when it failed and the player was told.</summary>
        private async Task<bool> Work(string title, Action work)
        {
            _state.Text = title;
            Busy(true);
            try
            {
                await Task.Run(work);
                return true;
            }
            catch (Exception e)
            {
                _state.Text = "Не вийшло";
                Log(e is UserException ? e.Message : e.ToString());
                return false;
            }
            finally
            {
                Busy(false);
            }
        }

        private async Task Check()
        {
            _status = null;
            _notes.Text = "";
            if (!await Work("Перевіряю оновлення…", () => _status = _installer.Check()))
                return;
            _settings.Save();
            if (_status.NewUpdater && !_updaterFailed && await UpdateSelf())
                return;
            ShowStatus();
        }

        private void ShowStatus()
        {
            string version = _status.Package.version;
            _state.Text = _status.UpToDate ? "Усе оновлено, версія " + version
                : _status.Installed ? "Є оновлення: " + version : "Мод ще не встановлено";
            _notes.Text = _status.Package.notes ?? "";
            _update.Text = _status.Installed ? "Оновити" : "Встановити";
            if (_status.NewerByHand != null)
            {
                _state.Text = "У тебе новіша, тестова версія " + _status.NewerByHand;
                _notes.Text = "На GitHub зараз " + version + ". Кнопка нижче поверне її замість тестової.";
                _update.Text = "Повернути " + version;
            }
            Busy(false);
            (_status.UpToDate || _status.NewerByHand != null ? _play : _update).Focus();
        }

        private async Task<bool> UpdateSelf()
        {
            Package package = _status.Package;
            bool ok = await Work("Оновлюю саму програму…", () => Program.ReplaceSelf(_installer.NewUpdater(package)));
            if (!ok)
            {
                _updaterFailed = true; // Go on with the old one.
                return false;
            }
            Process.Start(Program.ExePath);
            Close();
            return true;
        }

        private async Task Install()
        {
            Package package = _status.Package;
            _progress.Value = 0;
            if (await Work("Встановлюю версію " + package.version + "…", () => _installer.Update(package)))
            {
                if (_host.Checked)
                    _server.LoadFiles();
                await Check();
            }
        }

        private async Task Play()
        {
            if (Process.GetProcessesByName("steam").Length == 0)
            {
                Process.Start("steam://open/main");
                _state.Text = "Відкриваю Steam. Коли він завантажиться, натисни «Грати» ще раз.";
                return;
            }
            if (await Work("Запускаю гру…", () => _copy.Launch(Log)))
                _state.Text = "Гру запущено";
        }

        private async Task OpenTool(string name)
        {
            string before = _state.Text;
            _progress.Value = 0;
            if (await Work("Відкриваю " + name + "…", () => Process.Start(_installer.Tool(name, _status?.Package))))
                _state.Text = before;
        }

        private async Task BrowseCopy()
        {
            string old = _copy.Folder;
            using (var dialog = new FolderBrowserDialog { Description = "Де тримати копію гри. На диску, де TABG у Steam, вона майже не займає місця.", SelectedPath = Path.GetDirectoryName(old) })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedPath == Path.GetDirectoryName(old))
                    return;
                string root;
                try
                {
                    root = ModdedCopy.RootIn(dialog.SelectedPath, _steam.Game, _settings.ServerFolder);
                }
                catch (UserException e)
                {
                    MessageBox.Show(this, e.Message, Text);
                    return;
                }
                if (Path.Combine(root, "client") == old)
                    return;
                _settings.ModdedCopyRoot = root;
            }
            // Whatever is there may be from another build of the game.
            _settings.GameBuild = null;
            _settings.Save();
            _copyFolder.Text = _copy.Folder = _settings.ModdedCopyFolder;
            if (Directory.Exists(old))
                Log("Стара копія лишилася в " + old + ". Коли нова запрацює, стару можна видалити. Карти, які ти додаєш сам, і набори текстур перенеси з її папки BepInEx\\plugins.");
            await Check();
        }

        private async Task Browse()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Папка сервера TABG, де лежить TABG.exe", SelectedPath = _settings.ServerFolder ?? "" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                if (!Steam.IsServer(dialog.SelectedPath))
                {
                    MessageBox.Show(this, "Це не папка сервера TABG: у ній немає папки TABG_Data.", Text);
                    return;
                }
                _settings.ServerFolder = _serverFolder.Text = dialog.SelectedPath;
                _settings.Save();
            }
            _server.LoadFiles();
            await Check();
        }
    }
}
