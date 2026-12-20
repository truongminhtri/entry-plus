using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using EntryPlus.Core;

namespace EntryPlus.UI
{
    /// <summary>
    /// Window: header, state bar, page list on the left, page in the middle, complete log at the bottom (same layout and
    /// behaviour as the Windows build). Every page: title, description, content, action buttons at the bottom left.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        private const int MaxLogLines = 20000;

        private readonly Settings _settings;
        private EntryUnit? _unit;
        private DiscoveryResult? _disc;
        private string _password = "";
        private bool _sshOpen;
        private List<GhRelease> _releases = new List<GhRelease>();
        private List<GhRelease> _cpReleases = new List<GhRelease>();   // deathwalker80/entry-carplay
        private UnitStatus? _status;
        private bool _busy;

        private readonly List<Button> _actions = new List<Button>();
        private readonly Dictionary<string, Control> _pages = new Dictionary<string, Control>();
        private readonly List<(string key, Button button)> _navButtons = new List<(string, Button)>();
        private string _currentPage = "connect";

        private readonly ObservableCollection<LogLine> _logLines = new ObservableCollection<LogLine>();
        private ContentControl _host = null!;
        private ListBox _log = null!;
        private StatusTile _stNet = null!;
        private StatusTile _stUnit = null!;
        private StatusTile _stSsh = null!;
        private StatusTile _stAa = null!;
        private StatusTile _stCp = null!;
        private StatusTile _stLatest = null!;
        private TextBlock _stBusy = null!;
        private ProgressBar _busyBar = null!;
        private bool _closingDone;

        public MainWindow()
        {
            _settings = Settings.Load();
            L.English = _settings.Language == "en";
            Title = AppInfo.Name + " " + AppInfo.Version + " by DeathWalkeR - " + L.T("versione Mac non ufficiale", "unofficial Mac port");
            Background = Skin.B(Skin.Back);
            Foreground = Skin.B(Skin.Text);
            FontSize = Skin.Body;
            Width = 1340;
            Height = 900;
            MinWidth = 1060;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            try
            {
                using System.IO.Stream? s = typeof(MainWindow).Assembly.GetManifestResourceStream("EntryPlus.png");
                if (s != null)
                {
                    Icon = new WindowIcon(s);
                }
            }
            catch (Exception)
            {
                // default icon
            }
            Log.Line += OnLogLine;
            BuildUi();
            Log.Write(AppInfo.Name + " " + AppInfo.Version + " (macOS) avviato. Log completo: " + Log.FilePath);
            StartAutoConnect();
            Opened += (s, e) => RunTask(L.T("Controllo online di Android Auto e di Entry Plus", "Online check of Android Auto and Entry Plus"), () =>
            {
                try
                {
                    LoadReleases();
                }
                catch (StepException ex)
                {
                    Log.Write("Elenco di EntryNav2 Android Auto non disponibile: " + ex.Message.Split('\n')[0]);
                }
                CheckSelfUpdate(false);
            }, false, false);
            Closing += OnClosing;
        }

        private void OnClosing(object? sender, WindowClosingEventArgs e)
        {
            if (_closingDone)
            {
                return;
            }
            _closingDone = true;
            _autoTimer?.Stop();
            Log.Line -= OnLogLine;
            try
            {
                _settings.Save();
            }
            catch (Exception)
            {
                // settings folder not writable
            }
            if (_unit != null)
            {
                try
                {
                    _unit.CleanStage();
                }
                catch (Exception)
                {
                    // unit gone
                }
                _unit.Dispose();
            }
            Log.ClearSecrets();
        }

        // ------------------------------------------------------------------ layout

        private void BuildUi()
        {
            _actions.Clear();
            _pages.Clear();
            _navButtons.Clear();

            var root = new Grid { RowDefinitions = new RowDefinitions("64,3,Auto,*") };

            // header: icon, name, version, author, subtitle and running task, buttons on the right
            var header = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"),
                Background = Skin.B(Skin.Panel),
            };
            var logo = new Image { Source = Skin.Logo(), Width = 42, Height = 42, Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add(logo);
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 36, 0) };
            TextBlock title = Skin.Label(AppInfo.Name, Skin.Heading, null, true);
            title.TextWrapping = TextWrapping.NoWrap;
            names.Children.Add(title);
            names.Children.Add(Skin.Label(AppInfo.Version + "  by DeathWalkeR  ·  " + L.T("versione Mac non ufficiale", "unofficial Mac port"), Skin.Small, Skin.Dim));
            Grid.SetColumn(names, 1);
            header.Children.Add(names);
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
            TextBlock sub = Skin.Label(L.T("BMW / MINI EntryNav2 (Entry Evo) - Android Auto di Jiraiya43 e CarPlay, via cavo ENET",
                "BMW / MINI EntryNav2 (Entry Evo) - Jiraiya43's Android Auto and CarPlay, over the ENET cable"), Skin.Small, Skin.Dim);
            sub.TextWrapping = TextWrapping.NoWrap;
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            mid.Children.Add(sub);
            _stBusy = Skin.Bold("", Skin.Accent);
            _stBusy.TextWrapping = TextWrapping.NoWrap;
            _stBusy.TextTrimming = TextTrimming.CharacterEllipsis;
            _stBusy.IsVisible = false;
            mid.Children.Add(_stBusy);
            Grid.SetColumn(mid, 2);
            header.Children.Add(mid);
            Button upd = Skin.Button(L.T("Aggiornamenti", "Updates"));
            upd.MinWidth = 140;
            upd.VerticalAlignment = VerticalAlignment.Center;
            upd.Margin = new Thickness(20, 0, 10, 0);
            upd.Click += (s, e) =>
            {
                ShowPage("upd");
                RunTask(L.T("Controllo degli aggiornamenti", "Update check"), CheckAllUpdates, false);
            };
            Grid.SetColumn(upd, 3);
            header.Children.Add(upd);
            _actions.Add(upd);
            Button lang = Skin.Button(L.English ? "Italiano" : "English");
            lang.MinWidth = 110;
            lang.VerticalAlignment = VerticalAlignment.Center;
            lang.Margin = new Thickness(0, 0, 18, 0);
            lang.Click += (s, e) =>
            {
                if (_busy)
                {
                    return;
                }
                L.English = !L.English;
                _settings.Language = L.English ? "en" : "it";
                _settings.Save();
                BuildUi();
                RefreshState();
            };
            Grid.SetColumn(lang, 4);
            header.Children.Add(lang);
            root.Children.Add(header);

            _busyBar = new ProgressBar { MinHeight = 3, Height = 3, IsIndeterminate = false, Opacity = 0, Foreground = Skin.B(Skin.Accent), Background = Skin.B(Skin.Back) };
            Grid.SetRow(_busyBar, 1);
            root.Children.Add(_busyBar);

            // state tiles over the whole width
            var state = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("14*,22*,15*,16*,16*,17*"),
                Margin = new Thickness(18, 8, 8, 8),
                Height = 84,
            };
            _stNet = new StatusTile(L.T("Rete", "Network"));
            _stUnit = new StatusTile(L.T("Testata", "Head unit"));
            _stSsh = new StatusTile("SSH");
            _stAa = new StatusTile("Android Auto");
            _stCp = new StatusTile("CarPlay");
            _stLatest = new StatusTile(L.T("Ultime versioni online", "Latest versions online"));
            StatusTile[] tiles = { _stNet, _stUnit, _stSsh, _stAa, _stCp, _stLatest };
            for (int i = 0; i < tiles.Length; i++)
            {
                Grid.SetColumn(tiles[i], i);
                state.Children.Add(tiles[i]);
            }
            Grid.SetRow(state, 2);
            root.Children.Add(state);

            // body: page list and page above, complete log below; the divider can be dragged
            var split = new Grid { RowDefinitions = new RowDefinitions("*,6,230") };
            split.RowDefinitions[0].MinHeight = 380;
            split.RowDefinitions[2].MinHeight = 110;
            var body = new Grid { ColumnDefinitions = new ColumnDefinitions("236,*") };

            var nav = new StackPanel { Spacing = 4, Margin = new Thickness(12, 10, 12, 10) };
            AddNav(nav, "connect", "1", L.T("Collegamento", "Connection"));
            AddNav(nav, "aa", "2", L.T("Installa / aggiorna", "Install / update"));
            AddNav(nav, "prefs", "3", L.T("Preferenze", "Preferences"));
            AddNav(nav, "diag", "4", L.T("Diagnostica", "Diagnostics"));
            AddNav(nav, "maint", "5", L.T("Riavvio e rimozione", "Reboot and removal"));
            AddNav(nav, "upd", "6", L.T("Aggiornamenti", "Updates"));
            AddNav(nav, "bench", "7", L.T("SSH: stato e chiusura", "SSH: state and closing"));
            body.Children.Add(new Border { Background = Skin.B(Skin.Panel), Child = nav });

            _host = new ContentControl { Margin = new Thickness(22, 10, 22, 4) };
            Grid.SetColumn(_host, 1);
            body.Children.Add(_host);
            split.Children.Add(body);

            var splitter = new GridSplitter { Background = Skin.B(Skin.Back), ResizeDirection = GridResizeDirection.Rows };
            Grid.SetRow(splitter, 1);
            split.Children.Add(splitter);

            // log
            _log = new ListBox
            {
                ItemsSource = _logLines,
                Background = Skin.B(Skin.Back),
                FontFamily = Skin.Mono,
                FontSize = 12,
                ItemTemplate = new FuncDataTemplate<LogLine>((line, _) => new SelectableTextBlock
                {
                    Text = line?.Text ?? "",
                    Foreground = Skin.B(line?.Color ?? Skin.Text),
                    FontFamily = Skin.Mono,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                }),
            };
            _log.Styles.Add(new Avalonia.Styling.Style(x => x.OfType<ListBoxItem>())
            {
                Setters =
                {
                    new Avalonia.Styling.Setter(PaddingProperty, new Thickness(8, 1)),
                    new Avalonia.Styling.Setter(MinHeightProperty, 0d),
                },
            });
            var logBar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 0, 0, 8) };
            logBar.Children.Add(Skin.Bold(L.T("Log completo", "Complete log"), Skin.Dim));
            Button openLog = Skin.Button(L.T("Apri cartella dei log", "Open log folder"));
            openLog.Click += (s, e) => OpenFolder(AppPaths.Logs);
            openLog.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(openLog, 1);
            logBar.Children.Add(openLog);
            Button clear = Skin.Button(L.T("Pulisci finestra", "Clear window"));
            clear.Click += (s, e) => _logLines.Clear();
            Grid.SetColumn(clear, 2);
            logBar.Children.Add(clear);
            var logDock = new DockPanel();
            DockPanel.SetDock(logBar, Dock.Top);
            logDock.Children.Add(logBar);
            logDock.Children.Add(new Border { BorderBrush = Skin.B(Skin.Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = _log });
            Border logCard = Skin.Card(logDock, 12);
            logCard.Margin = new Thickness(18, 0, 18, 10);
            Grid.SetRow(logCard, 2);
            split.Children.Add(logCard);
            Grid.SetRow(split, 3);
            root.Children.Add(split);

            Content = root;

            _pages["connect"] = PageConnect();
            _pages["aa"] = PageAa();
            _pages["prefs"] = PagePrefs();
            _pages["diag"] = PageDiag();
            _pages["maint"] = PageMaint();
            _pages["upd"] = PageUpdates();
            _pages["bench"] = PageBench();
            ShowPage(_currentPage);
            RefreshState();
            ScrollLogToEnd();
        }

        private void AddNav(StackPanel nav, string key, string number, string text)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            row.Children.Add(new TextBlock { Text = number, FontWeight = FontWeight.Bold, Foreground = Skin.B(Skin.Accent), Width = 14, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button
            {
                Content = row,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Height = 42,
                Padding = new Thickness(12, 0),
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
            };
            b.Click += (s, e) => ShowPage(key);
            nav.Children.Add(b);
            _navButtons.Add((key, b));
        }

        private void ShowPage(string key)
        {
            _currentPage = key;
            _host.Content = _pages[key];
            foreach ((string k, Button b) in _navButtons)
            {
                bool sel = k == key;
                b.Background = sel ? Skin.B(Skin.Field) : Brushes.Transparent;
                b.FontWeight = sel ? FontWeight.SemiBold : FontWeight.Normal;
            }
        }

        /// <summary>Page frame: title, description, content in a card (fills), action bar.</summary>
        private Control Page(string title, string description, Control content, params Button[] actions)
        {
            return PageWith(title, description, content, actions.Select(a => (a, true)).ToArray());
        }

        private Control PageWith(string title, string description, Control content, (Button button, bool isAction)[] buttons)
        {
            var t = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
            TextBlock head = Skin.Label(title, Skin.Heading, null, true);
            head.Margin = new Thickness(0, 0, 0, 2);
            t.Children.Add(head);
            TextBlock desc = Skin.Label(description, Skin.Body, Skin.Dim);
            desc.Margin = new Thickness(0, 0, 0, 10);
            Grid.SetRow(desc, 1);
            t.Children.Add(desc);
            Border card = Skin.Card(content);
            Grid.SetRow(card, 2);
            t.Children.Add(card);
            var bar = new WrapPanel { Margin = new Thickness(0, 10, 0, 2) };
            foreach ((Button b, bool isAction) in buttons)
            {
                b.Margin = new Thickness(0, 0, 10, 6);
                bar.Children.Add(b);
                if (isAction)
                {
                    _actions.Add(b);
                }
            }
            Grid.SetRow(bar, 3);
            t.Children.Add(bar);
            return t;
        }

        private static StackPanel Row(params Control[] controls)
        {
            var f = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 2, 0, 6) };
            foreach (Control c in controls)
            {
                c.VerticalAlignment = VerticalAlignment.Center;
                if (c is TextBlock tb)
                {
                    tb.TextWrapping = TextWrapping.NoWrap;
                }
                f.Children.Add(c);
            }
            return f;
        }

        // ------------------------------------------------------------------ state and log

        private void OnLogLine(string block)
        {
            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Post(() => OnLogLine(block));
                return;
            }
            bool bad = block.Contains("ERRORE") || block.Contains("ERROR") || block.Contains("FALLIT") || block.Contains("FAILED") || block.Contains("BLOCK ");
            bool good = block.Contains("  OK") || block.Contains(" OK:") || block.Contains(": OK");
            Color color = bad ? Skin.Bad : good ? Skin.Good : block.Contains("ATTENZIONE") || block.Contains(" warn ") ? Skin.Warn : Skin.Text;
            foreach (string line in block.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
            {
                _logLines.Add(new LogLine(line, color));
            }
            while (_logLines.Count > MaxLogLines)
            {
                _logLines.RemoveAt(0);
            }
            ScrollLogToEnd();
        }

        private void ScrollLogToEnd()
        {
            if (_log != null && _logLines.Count > 0)
            {
                Dispatcher.UIThread.Post(() => _log.ScrollIntoView(_logLines.Count - 1), DispatcherPriority.Background);
            }
        }

        private void RefreshState()
        {
            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Post(RefreshState);
                return;
            }
            List<System.Net.IPAddress> ll = DiagNet.LinkLocalAddresses();
            _stNet.Value = ll.Count > 0 ? string.Join(", ", ll) : L.T("nessun 169.254.x.x", "no 169.254.x.x");
            _stNet.Accent = ll.Count > 0 ? Skin.Good : Skin.Warn;
            bool linked = _unit != null && _unit.Connected;
            string unitText = linked && _status != null ? (_status.IsEntryEvo ? "EntryNav2 " + _status.SwVersion : _status.IsQnx ? "QNX (NBT EVO?)" : L.T("non EntryNav2", "not EntryNav2")) : "";
            if (_disc != null && _disc.Vin.Length > 0)
            {
                unitText += (unitText.Length > 0 ? "\n" : "") + L.T("telaio ", "VIN ") + _disc.Vin;
            }
            _stUnit.Value = unitText.Length > 0 ? unitText : L.T("non collegata", "not connected");
            _stUnit.Accent = linked && _status != null && !_status.IsEntryEvo ? Skin.Warn : linked || _disc != null ? Skin.Good : Skin.Dim;
            if (linked)
            {
                _stSsh.Value = L.T("collegato a ", "connected to ") + _unit!.Host;
                _stSsh.Accent = Skin.Good;
            }
            else
            {
                _stSsh.Value = _sshOpen ? L.T("aperto, non collegato", "open, not connected") : L.T("non trovato", "not found");
                _stSsh.Accent = _sshOpen ? Skin.Warn : Skin.Dim;
            }
            _stAa.Value = _status != null ? _status.Summary() : L.T("non letto", "not read");
            _stAa.Accent = _status != null && _status.Installed ? (_status.AaRunning ? Skin.Accent : Skin.Good) : Skin.Dim;
            GhRelease? latest = _releases.FirstOrDefault();
            GhRelease? latestRel = _releases.FirstOrDefault(r => !r.Prerelease);
            GhRelease? cpLatest = _cpReleases.FirstOrDefault();
            _stCp.Value = _cpStatus != null ? _cpStatus.Summary() : L.T("non letto", "not read");
            _stCp.Accent = _cpStatus != null && _cpStatus.Installed ? (_cpStatus.Active ? Skin.Accent : Skin.Good) : Skin.Dim;
            _stLatest.Value = latest == null && cpLatest == null ? L.T("non controllato", "not checked")
                : "Android Auto " + (latest == null ? "-" : AaInstaller.TagVersion(latest.Tag) + (latest.Prerelease ? " (pre)" : ""))
                    + (latestRel != null && latestRel != latest ? ", release " + AaInstaller.TagVersion(latestRel.Tag) : "")
                    + "\nCarPlay " + (cpLatest == null ? "-" : AaInstaller.TagVersion(cpLatest.Tag) + (cpLatest.Prerelease ? " (pre)" : ""));
            _stLatest.Accent = latest == null && cpLatest == null ? Skin.Dim : Skin.Accent;
            UpdatePageState();
        }

        /// <summary>Runs work off the UI thread; buttons are disabled until it ends; errors are written in clear.</summary>
        private void RunTask(string title, Action work, bool needsUnit = true, bool popupOnError = true)
        {
            if (_busy)
            {
                return;
            }
            if (needsUnit && (_unit == null || !_unit.Connected))
            {
                Warn(L.T("Prima collega la testata (pagina 1).", "Connect the head unit first (page 1)."));
                return;
            }
            _busy = true;
            foreach (Button b in _actions)
            {
                b.IsEnabled = false;
            }
            _busyBar.IsIndeterminate = true;
            _busyBar.Opacity = 1;
            _stBusy.Text = L.T("In corso: ", "Running: ") + title;
            _stBusy.IsVisible = true;
            Cursor = new Cursor(StandardCursorType.AppStarting);
            Log.Section(title);
            Task.Run(() =>
            {
                string? error = null;
                try
                {
                    work();
                    Log.Write("ESITO: " + title + " - " + L.T("completato", "done"));
                }
                catch (StepException ex)
                {
                    error = ex.Message;
                    Log.Write("ERRORE: " + ex.Message);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Log.Write("ERRORE imprevisto: " + ex);
                }
                Dispatcher.UIThread.Post(() =>
                {
                    _busy = false;
                    foreach (Button b in _actions)
                    {
                        b.IsEnabled = true;
                    }
                    _busyBar.IsIndeterminate = false;
                    _busyBar.Opacity = 0;
                    _stBusy.IsVisible = false;
                    Cursor = Cursor.Default;
                    RefreshState();
                    if (error != null && popupOnError)
                    {
                        _ = Dialogs.Message(this, title, error, MsgKind.Error);
                    }
                });
            });
        }

        private void Warn(string text)
        {
            _ = Dialogs.Message(this, AppInfo.Name, text, MsgKind.Warning);
        }

        private Task<bool> Confirm(string text)
        {
            return Dialogs.Message(this, AppInfo.Name, text, MsgKind.Question, true, false);
        }

        /// <summary>Confirmation asked from inside a running task (a worker thread): waits for the answer.</summary>
        private bool ConfirmFromTask(string text)
        {
            return OnUi(() => Confirm(text));
        }

        private void InfoFromTask(string text)
        {
            OnUi(() => Dialogs.Message(this, AppInfo.Name, text, MsgKind.Info));
        }

        /// <summary>Runs a dialog on the UI thread and waits for it, from a worker thread.</summary>
        private T OnUi<T>(Func<Task<T>> dialog)
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                throw new InvalidOperationException("OnUi must be called from a worker thread");
            }
            return Dispatcher.UIThread.InvokeAsync(dialog).GetAwaiter().GetResult();
        }

        private T Ui<T>(Func<T> f)
        {
            return Dispatcher.UIThread.CheckAccess() ? f() : Dispatcher.UIThread.Invoke(f);
        }

        private Task<bool> ConfirmWord(string text, string word)
        {
            return Dialogs.ConfirmWord(this, text, word);
        }

        private static void OpenFolder(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo("open", new[] { path }) { UseShellExecute = false });
            }
            catch (Exception ex)
            {
                Log.Write("Cartella non aperta (" + path + "): " + ex.Message);
            }
        }

        /// <summary>
        /// Looks for a newer Entry Plus in the upstream releases. Those carry the Windows exe only, so on macOS this
        /// build tells about it and does not replace itself: pull the fork from upstream and run mac/build-app.sh again.
        /// </summary>
        private void CheckSelfUpdate(bool userAsked)
        {
            SelfUpdate.Available? up;
            try
            {
                up = SelfUpdate.Check();
            }
            catch (StepException ex)
            {
                Log.Write("Controllo aggiornamenti di Entry Plus non riuscito: " + ex.Message.Split('\n')[0]);
                if (userAsked)
                {
                    throw new StepException(L.T("Controllo aggiornamenti non riuscito (repository " + SelfUpdate.Repo + " non raggiungibile o privato).",
                        "Update check failed (repository " + SelfUpdate.Repo + " not reachable or private)."));
                }
                return;
            }
            if (up == null)
            {
                Log.Write("Entry Plus " + AppInfo.Version + ": nessuna versione piu' nuova pubblicata");
                return;
            }
            Log.Write("Entry Plus " + up.Version + " disponibile (" + up.Release.Published.ToString("yyyy-MM-dd") + ")");
            InfoFromTask(L.T("E' disponibile Entry Plus ", "Entry Plus ") + up.Version + L.T(" (in uso: ", " is available (running: ") + AppInfo.Version + ").\n\n"
                + (up.Release.Body.Length > 0 ? up.Release.Body + "\n\n" : "")
                + L.T("Questa versione per macOS non si aggiorna da sola (le release contengono solo l'exe per Windows): aggiorna il fork da upstream e rilancia mac/build-app.sh.",
                    "This macOS build does not update itself (the releases hold only the Windows exe): pull the fork from upstream and run mac/build-app.sh again."));
        }

        private void LoadReleases()
        {
            _releases = GitHub.Releases(AaInstaller.Repo);
            GhRelease? latest = _releases.FirstOrDefault();
            GhRelease? latestRel = _releases.FirstOrDefault(r => !r.Prerelease);
            Log.Write("EntryNav2 Android Auto online (" + AaInstaller.Repo + "): " + _releases.Count + " pubblicazioni. Ultima uscita: "
                + (latest != null ? latest.Tag + (latest.Prerelease ? " (pre-release)" : "") + ", " + latest.Published.ToString("yyyy-MM-dd HH:mm") + " UTC" : "-")
                + (latestRel != null && latestRel != latest ? "; ultima release: " + latestRel.Tag + ", " + latestRel.Published.ToString("yyyy-MM-dd HH:mm") + " UTC" : ""));
            // CarPlay's own list: a failure there does not take Android Auto's list away
            try
            {
                _cpReleases = GitHub.Releases(CpInstaller.Repo);
                GhRelease? cp = _cpReleases.FirstOrDefault();
                Log.Write("CarPlay online (" + CpInstaller.Repo + "): " + _cpReleases.Count + " pubblicazioni. Ultima: "
                    + (cp != null ? cp.Tag + (cp.Prerelease ? " (pre-release)" : "") + ", " + cp.Published.ToString("yyyy-MM-dd HH:mm") + " UTC" : "-"));
            }
            catch (Exception ex)
            {
                Log.Write("CarPlay online (" + CpInstaller.Repo + "): elenco non letto: " + ex.Message);
            }
            Dispatcher.UIThread.Post(FillReleaseList);
        }
    }
}
