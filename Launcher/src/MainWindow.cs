using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;
using PatchConfig = Lord2Patch.PatchConfig;

namespace Lord2Dist
{
    internal sealed class MainWindow : Window
    {
        private static readonly Brush AccentBrush = Hex("#0067C0");
        private static readonly Brush SuccessBrush = Hex("#107C10");
        private static readonly Brush ErrorBrush = Hex("#C42B1C");
        private static readonly Brush PartialBrush = Hex("#D97706");
        private static readonly string[] SpeedValues = new[] { "0.5", "0.75", "1.0", "1.25", "1.5", "2.0" };
        private static readonly string[] ResolutionValues = new[]
        {
            "auto", "0", "800x600", "1024x768", "1280x720", "1280x800",
            "1280x960", "1440x900", "1440x1080", "1600x900", "1600x1200",
            "1920x1080", "2560x1440"
        };
        private static readonly string[] HotkeyOptions = new[] { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "none" };
        private static readonly int[] MissionMapSizes =
        {
            4800, 6000, 8000, 8000, 8000, 9600, 11200, 11200, 12000,
            12000, 14400, 16000, 16000, 16000, 12800, 16000, 16800, 20000
        };

        private readonly TextBox DiscBox, TargetBox, LogBox, RunLogBox;
        private readonly Button PickIsoBtn, PickTargetBtn, InstallGameBtn;
        private readonly Button RestoreBtn, RemovePatchBtn, OpenDirBtn, LaunchBtn;
        private readonly Button LaunchMissionBtn, RefreshSavesBtn, BrowseSaveBtn, LaunchSaveBtn, OpenSaveDirBtn;
        private readonly CheckBox ChkShortcuts, ChkInstallPatch;
        private readonly CheckBox ChkWindowed, ChkSmooth, ChkArrow, ChkEdgeScroll, ChkSkipAvi;
        private readonly CheckBox ChkUnfocusPause, ChkBugfixes, ChkAutoBackup, ChkTranscodeAvi, ChkQuickSave, ChkMissionBriefing, ChkHelpNewFirst, ChkKeyboardSkipOnly;
        private readonly RadioButton ScaleAuto, Scale1, Scale2, Scale3;
        private readonly TextBlock ProgressDetail, ProgressPct;
        private readonly TextBlock SaveVaultHint, FooterInfo, InstallLabel, InstallIcon;
        private readonly TextBlock ChkBugfixesLabel, OptionsHint;
        private readonly ComboBox SpeedCombo, ResolutionCombo, BackupCombo, MissionCombo, SaveCombo, QuickSaveKeyCombo, QuickLoadKeyCombo;
        private string _customResolutionValue;
        private string _customSpeedValue;
        private string _saveVaultSummary;
        private bool _discReady;
        private bool _isoChosen;
        private bool _installFromIso;
        private bool _backupSuppressed;
        private bool _backupBeforeSkip;
        private readonly List<SaveFileEntry> _saveEntries = new List<SaveFileEntry>();
        private readonly ProgressBar Bar;
        private readonly Expander InstallSection, LogExpander, RunLogExpander;
        private LauncherLogs _installLog;
        private bool _unsavedInstallLog;
        private readonly System.Windows.Threading.DispatcherTimer _runLogTimer =
            new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly Image AppIcon;
        private readonly Grid DropOverlay;

        private readonly List<BackupSnapshot> _snapshots = new List<BackupSnapshot>();
        private InstallState _state;
        private bool _busy;
        private bool _refreshing;
        private bool _configUnavailable;
        private bool _dirtyBugfixes;
        private bool _dirtySmooth;
        private bool _reopening;

        public MainWindow(string initialTargetDir)
        {
            Title = "生死之间 II — 末日传说 安装与兼容启动器";
            Rect workArea = SystemParameters.WorkArea;
            Width = Math.Min(900, workArea.Width);
            Height = Math.Min(900, workArea.Height);
            MinWidth = Math.Min(760, Width);
            MinHeight = Math.Min(620, Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
            FontSize = 14;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            AllowDrop = true;
            Background = Hex("#F3F5F9");
            TaskbarItemInfo = new TaskbarItemInfo();

            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                Content = (UIElement)XamlReader.Load(s);

            var root = (FrameworkElement)Content;
            Func<string, object> F = n => root.FindName(n);

            DiscBox = (TextBox)F("DiscBox");
            TargetBox = (TextBox)F("TargetBox");
            LogBox = (TextBox)F("LogBox");
            RunLogBox = (TextBox)F("RunLogBox");
            PickIsoBtn = (Button)F("PickIsoBtn");
            PickTargetBtn = (Button)F("PickTargetBtn");
            InstallGameBtn = (Button)F("InstallGameBtn");
            InstallLabel = (TextBlock)F("InstallLabel");
            InstallIcon = (TextBlock)F("InstallIcon");
            RestoreBtn = (Button)F("RestoreBtn");
            RemovePatchBtn = (Button)F("RemovePatchBtn");
            OpenDirBtn = (Button)F("OpenDirBtn");
            LaunchBtn = (Button)F("LaunchBtn");
            LaunchMissionBtn = (Button)F("LaunchMissionBtn");
            RefreshSavesBtn = (Button)F("RefreshSavesBtn");
            BrowseSaveBtn = (Button)F("BrowseSaveBtn");
            LaunchSaveBtn = (Button)F("LaunchSaveBtn");
            OpenSaveDirBtn = (Button)F("OpenSaveDirBtn");

            ChkShortcuts = (CheckBox)F("ChkShortcuts");
            ChkInstallPatch = (CheckBox)F("ChkInstallPatch");

            ChkWindowed = (CheckBox)F("ChkWindowed");
            ChkSmooth = (CheckBox)F("ChkSmooth");
            ChkArrow = (CheckBox)F("ChkArrow");
            ChkEdgeScroll = (CheckBox)F("ChkEdgeScroll");
            ChkSkipAvi = (CheckBox)F("ChkSkipAvi");
            ChkUnfocusPause = (CheckBox)F("ChkUnfocusPause");
            ChkBugfixes = (CheckBox)F("ChkBugfixes");
            ChkAutoBackup = (CheckBox)F("ChkAutoBackup");
            ChkTranscodeAvi = (CheckBox)F("ChkTranscodeAvi");
            ChkQuickSave = (CheckBox)F("ChkQuickSave");
            ChkMissionBriefing = (CheckBox)F("ChkMissionBriefing");
            ChkHelpNewFirst = (CheckBox)F("ChkHelpNewFirst");
            ChkKeyboardSkipOnly = (CheckBox)F("ChkKeyboardSkipOnly");

            ScaleAuto = (RadioButton)F("ScaleAuto");
            Scale1 = (RadioButton)F("Scale1");
            Scale2 = (RadioButton)F("Scale2");
            Scale3 = (RadioButton)F("Scale3");
            ProgressDetail = (TextBlock)F("ProgressDetail");
            ProgressPct = (TextBlock)F("ProgressPct");
            FooterInfo = (TextBlock)F("FooterInfo");
            SpeedCombo = (ComboBox)F("SpeedCombo");
            ResolutionCombo = (ComboBox)F("ResolutionCombo");
            BackupCombo = (ComboBox)F("BackupCombo");
            MissionCombo = (ComboBox)F("MissionCombo");
            SaveCombo = (ComboBox)F("SaveCombo");
            QuickSaveKeyCombo = (ComboBox)F("QuickSaveKeyCombo");
            QuickLoadKeyCombo = (ComboBox)F("QuickLoadKeyCombo");
            SaveVaultHint = (TextBlock)F("SaveVaultHint");
            Bar = (ProgressBar)F("Bar");
            InstallSection = (Expander)F("InstallSection");
            LogExpander = (Expander)F("LogExpander");
            RunLogExpander = (Expander)F("RunLogExpander");
            AppIcon = (Image)F("AppIcon");
            DropOverlay = (Grid)F("DropOverlay");
            ChkBugfixesLabel = (TextBlock)F("ChkBugfixesLabel");
            OptionsHint = (TextBlock)F("OptionsHint");

            foreach (string sv in SpeedValues) SpeedCombo.Items.Add(sv == "1.0" ? "1.0×  正常速度" : sv + "×");
            foreach (string resolution in ResolutionValues)
                ResolutionCombo.Items.Add(resolution == "auto" ? "自动适配" : resolution == "0" ? "原版设置" : resolution.Replace('x', '×'));
            for (int i = 0; i < MissionMapSizes.Length; i++)
                MissionCombo.Items.Add(string.Format("第 {0} 关  ·  地图 {1}×{1}", i + 1, MissionMapSizes[i]));
            MissionCombo.SelectedIndex = 0;
            foreach (string hk in HotkeyOptions)
            {
                string label = hk == "none" ? "禁用" : hk;
                QuickSaveKeyCombo.Items.Add(label);
                QuickLoadKeyCombo.Items.Add(label);
            }

            LoadIcon();

            // Auto-detect an ISO file
            string autoDisc = DiscSession.AutoDetectDiscSource(PatchOps.LauncherDir);
            if (!string.IsNullOrEmpty(autoDisc)) DiscBox.Text = autoDisc;
            TargetBox.Text = initialTargetDir ?? "";
            RestoreInstallHandoff();

            // Events
            DiscBox.TextChanged += (s, e) => OnIsoChanged();
            TargetBox.TextChanged += (s, e) =>
            {
                _isoChosen = false;
                ProgressPct.Text = "";
                _unsavedInstallLog = false;
                LogBox.Clear();
                RunLogBox.Clear();
                RefreshState();
                RefreshOpenLog();
            };
            LogExpander.Expanded += (s, e) => { RunLogExpander.IsExpanded = false; RefreshOpenLog(); };
            RunLogExpander.Expanded += (s, e) =>
            {
                LogExpander.IsExpanded = false;
                RefreshOpenLog();
                _runLogTimer.Start();
            };
            RunLogExpander.Collapsed += (s, e) => _runLogTimer.Stop();
            _runLogTimer.Tick += (s, e) => { if (IsActive) RefreshOpenLog(); };
            Activated += (s, e) => RefreshOpenLog();
            Closed += (s, e) => _runLogTimer.Stop();
            PickIsoBtn.Click += (s, e) => PickIso();
            PickTargetBtn.Click += (s, e) => PickTargetDir();
            OnToggle(ChkTranscodeAvi, UpdateMediaTip);
            OnToggle(ChkInstallPatch, UpdateInstallOptions);
            InstallGameBtn.Click += async (s, e) => await DoApplyPatch(_installFromIso);
            RestoreBtn.Click += async (s, e) => await RestoreOrRemovePatch(remove: false);
            RemovePatchBtn.Click += async (s, e) => await RestoreOrRemovePatch(remove: true);
            OpenDirBtn.Click += (s, e) => OpenDirectory(false);
            LaunchBtn.Click += async (s, e) => await DoLaunch(0, null, null);
            LaunchMissionBtn.Click += async (s, e) => await DoLaunchMission();
            RefreshSavesBtn.Click += (s, e) =>
            {
                if (_configUnavailable || _state.ResourceError != null) RefreshState();
                else RefreshSaveList();
            };
            BrowseSaveBtn.Click += async (s, e) => await DoBrowseAndStageSave();
            LaunchSaveBtn.Click += async (s, e) => await DoLaunchSelectedSave();
            OpenSaveDirBtn.Click += (s, e) => OpenDirectory(true);
            MissionCombo.SelectionChanged += (s, e) => UpdateLaunchButtons();
            SaveCombo.SelectionChanged += (s, e) => UpdateLaunchButtons();
            QuickSaveKeyCombo.SelectionChanged += (s, e) => UpdateHotkeyControls();
            QuickLoadKeyCombo.SelectionChanged += (s, e) => UpdateHotkeyControls();
            OnToggle(ChkQuickSave, UpdateHotkeyControls);
            OnToggle(ChkSmooth, () =>
            {
                _dirtySmooth = true;
                UpdateButtons();
            });
            OnToggle(ChkBugfixes, () =>
            {
                _dirtyBugfixes = true;
                SetBugfixState(ChkBugfixes.IsChecked == true, false);
                UpdateButtons();
            });
            PreviewDragEnter += OnDragEnterOver;
            PreviewDragOver += OnDragEnterOver;
            PreviewDragLeave += OnDragLeave;
            PreviewDrop += OnDrop;
            Closing += OnClosing;
            SourceInitialized += (s, e) => ApplyTitleBarTheme();
        }

        // Keyboard and accessibility changes can toggle a switch without a Click.
        private void OnToggle(CheckBox box, Action changed)
        {
            RoutedEventHandler handler = (s, e) => { if (!_refreshing) changed(); };
            box.Checked += handler;
            box.Unchecked += handler;
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private void LoadIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (s == null) return;
                    var dec = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    Icon = dec.Frames[0];
                    BitmapFrame best = dec.Frames[0];
                    foreach (BitmapFrame f in dec.Frames)
                        if (f.PixelWidth > best.PixelWidth) best = f;
                    AppIcon.Source = best;
                }
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private void ApplyTitleBarTheme()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int dark = 0, caption = 0x00F9F5F3, text = 0x00202020;
                DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
                DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
                DwmSetWindowAttribute(hwnd, 34, ref caption, 4);
                DwmSetWindowAttribute(hwnd, 36, ref text, 4);
            }
            catch { }
        }

        private static string CleanPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string value = raw.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(new[] { '*', '?' }) >= 0) return null;
            // TextChanged also fires for incomplete paths during editing.
            try { return System.IO.Path.GetFullPath(value); }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
            catch (System.Security.SecurityException) { return null; }
        }

        private void SetBugfixState(bool enabled, bool mixed)
        {
            ChkBugfixes.IsChecked = enabled;
            ChkBugfixes.Background = mixed ? PartialBrush : AccentBrush;
            ChkBugfixesLabel.Text = mixed ? "修复游戏已知问题 · 部分开启" : "修复游戏已知问题";
        }

        private void LoadIniIntoControls(PatchConfig cfg)
        {
            ChkWindowed.IsChecked = (cfg.Windowed != 0);
            ScaleAuto.IsChecked = (cfg.Scale == 0);
            Scale1.IsChecked = (cfg.Scale == 1);
            Scale2.IsChecked = (cfg.Scale == 2);
            Scale3.IsChecked = (cfg.Scale == 3);
            _customResolutionValue = SelectPreset(ResolutionCombo, ResolutionValues, cfg.Resolution, cfg.Resolution.Replace('x', '×'));
            ChkSmooth.IsChecked = cfg.PeekMsgFix && cfg.AsyncPresent && cfg.HighResTimer;
            ChkArrow.IsChecked = cfg.ArrowKeyScroll;
            ChkEdgeScroll.IsChecked = cfg.EdgeScrollFix;
            ChkSkipAvi.IsChecked = cfg.SkipAvi;
            ChkUnfocusPause.IsChecked = cfg.PauseOnUnfocus;

            int enabled = 0;
            foreach (var fix in PatchConfig.Fixes.Values)
                if (fix.Read(cfg)) enabled++;
            SetBugfixState(enabled > 0, enabled > 0 && enabled < PatchConfig.Fixes.Count);

            // Preserve valid manual values such as 0.25 or 3.25 on launch.
            string speed = cfg.GameSpeed.ToString("R", CultureInfo.InvariantCulture);
            if (speed == "1" || speed == "2") speed += ".0";
            _customSpeedValue = SelectPreset(SpeedCombo, SpeedValues, speed, speed + "×");
            ChkQuickSave.IsChecked = cfg.QuickSaveEnable;
            ChkMissionBriefing.IsChecked = cfg.MissionBriefing;
            ChkHelpNewFirst.IsChecked = cfg.HelpNewUnitsFirst;
            ChkKeyboardSkipOnly.IsChecked = cfg.KeyboardSkipOnly;
            QuickSaveKeyCombo.SelectedIndex = Array.IndexOf(HotkeyOptions, cfg.QuickSaveKey);
            QuickLoadKeyCombo.SelectedIndex = Array.IndexOf(HotkeyOptions, cfg.QuickLoadKey);
        }

        private static string SelectedHotkey(ComboBox combo)
        {
            int index = combo.SelectedIndex;
            return index >= 0 && index < HotkeyOptions.Length ? HotkeyOptions[index] : "none";
        }

        private bool PeekMsgFixEnabled
        {
            get { return _state.HasPatchIni && !_dirtySmooth && _state.Config != null ? _state.Config.PeekMsgFix : ChkSmooth.IsChecked == true; }
        }

        private void UpdateHotkeyControls()
        {
            if (_refreshing) return;
            bool en = ChkQuickSave.IsEnabled && (ChkQuickSave.IsChecked == true);
            QuickSaveKeyCombo.IsEnabled = en;
            QuickLoadKeyCombo.IsEnabled = en;
            if (string.IsNullOrEmpty(_saveVaultSummary)) return;
            string sk = SelectedHotkey(QuickSaveKeyCombo);
            string lk = SelectedHotkey(QuickLoadKeyCombo);
            string keyHint;
            if (!PeekMsgFixEnabled)
                keyHint = "进入战役和读取存档需要开启“优化画面流畅度和按键响应”";
            else if (ChkQuickSave.IsChecked != true || (sk == "none" && lk == "none"))
                keyHint = "快存和快读快捷键已禁用";
            else if (sk == "none")
                keyHint = "快存已禁用 · " + lk + " 快读最新存档";
            else
                keyHint = sk + " 快速存档 · " + (sk == lk ? "键位重复，快读已禁用" :
                    (lk == "none" ? "快读已禁用" : lk + " 快读最新存档"));
            SaveVaultHint.Text = _saveVaultSummary + "  ·  " + keyHint;
        }

        private void RefreshSaveList()
        {
            int previous = SaveCombo.SelectedIndex;
            string selected = previous >= 0 && previous < _saveEntries.Count ? _saveEntries[previous].FullPath : null;
            _saveEntries.Clear();
            SaveCombo.Items.Clear();
            _saveVaultSummary = null;
            SaveVaultHint.ToolTip = null;
            _configUnavailable = _state.Config == null;

            if (_state.DirectoryExists && !_configUnavailable)
            {
                try
                {
                    _saveEntries.AddRange(SaveVault.ListSaves(_state.TargetDir, _state.Config));
                    SaveVaultHint.ToolTip = SaveVault.GetIsolatedSaveDir(_state.TargetDir, _state.Config);
                }
                catch (IOException) { _configUnavailable = true; }
                catch (UnauthorizedAccessException) { _configUnavailable = true; }
                catch (ArgumentException) { _configUnavailable = true; }
                catch (NotSupportedException) { _configUnavailable = true; }
            }
            if (_configUnavailable)
                SaveVaultHint.Text = "无法读取配置或存档目录，请检查 lord2patch.ini 后刷新存档列表。";
            else if (!_state.DirectoryExists)
                SaveVaultHint.Text = "快存单独保存在游戏目录下，不占用游戏内的存档槽位。";
            else
            {
                int isolated = 0, selection = 0;
                foreach (var save in _saveEntries)
                {
                    if (save.IsIsolated) isolated++;
                    int index = SaveCombo.Items.Add(save.ToDisplayLabel());
                    if (string.Equals(save.FullPath, selected, StringComparison.OrdinalIgnoreCase)) selection = index;
                }
                if (_saveEntries.Count > 0) SaveCombo.SelectedIndex = selection;
                _saveVaultSummary = string.Format("快存 {0} 份  ·  游戏内存档 {1} 份", isolated, _saveEntries.Count - isolated);
            }
            UpdateButtons();
        }

        private static string SelectPreset(ComboBox combo, string[] presets, string value, string customLabel)
        {
            // Drop the last target's extra item before adding a custom setting.
            if (combo.Items.Count > presets.Length) combo.Items.RemoveAt(presets.Length);
            int index = Array.IndexOf(presets, value);
            combo.SelectedIndex = index >= 0 ? index : combo.Items.Add(customLabel);
            return index < 0 ? value : null;
        }

        private Dictionary<string, string> CollectIniOverrides()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            d["windowed"] = (ChkWindowed.IsChecked == true) ? "1" : "0";
            int ri = ResolutionCombo.SelectedIndex;
            d["resolution"] = ri >= 0 && ri < ResolutionValues.Length ? ResolutionValues[ri] : (_customResolutionValue ?? "auto");
            // Leave a manual scale above the available presets untouched.
            if (ScaleAuto.IsChecked == true) d["scale"] = "0";
            else if (Scale1.IsChecked == true) d["scale"] = "1";
            else if (Scale2.IsChecked == true) d["scale"] = "2";
            else if (Scale3.IsChecked == true) d["scale"] = "3";

            if (_dirtySmooth || !_state.HasPatchIni)
            {
                bool smooth = (ChkSmooth.IsChecked == true);
                d["peek_msg_fix"] = smooth ? "1" : "0";
                d["async_present"] = smooth ? "1" : "0";
                d["high_res_timer"] = smooth ? "1" : "0";
            }

            d["arrow_key_scroll"] = (ChkArrow.IsChecked == true) ? "1" : "0";
            d["edge_scroll_fix"] = (ChkEdgeScroll.IsChecked == true) ? "1" : "0";
            d["skip_avi"] = (ChkSkipAvi.IsChecked == true) ? "1" : "0";

            d["pause_on_unfocus"] = (ChkUnfocusPause.IsChecked == true) ? "1" : "0";
            int si = SpeedCombo.SelectedIndex;
            d["game_speed"] = si >= 0 && si < SpeedValues.Length ? SpeedValues[si] : (_customSpeedValue ?? "1.0");

            // Never flatten a hand-edited INI when saving unrelated launch preferences.
            if (_dirtyBugfixes || !_state.HasPatchIni)
            {
                string value = ChkBugfixes.IsChecked == true ? "1" : "0";
                foreach (string key in PatchConfig.Fixes.Keys) d[key] = value;
            }
            d["quick_save_enable"] = (ChkQuickSave.IsChecked == true) ? "1" : "0";
            d["quick_save_key"] = SelectedHotkey(QuickSaveKeyCombo);
            d["quick_load_key"] = SelectedHotkey(QuickLoadKeyCombo);
            d["mission_briefing"] = (ChkMissionBriefing.IsChecked == true) ? "1" : "0";
            d["help_new_units_first"] = (ChkHelpNewFirst.IsChecked == true) ? "1" : "0";
            d["keyboard_skip_only"] = (ChkKeyboardSkipOnly.IsChecked == true) ? "1" : "0";
            return d;
        }

        private static string BackupTime(string stamp)
        {
            DateTime time;
            if (string.IsNullOrEmpty(stamp) || stamp.Length < 15 ||
                !DateTime.TryParseExact(stamp.Substring(0, 15), "yyyyMMdd_HHmmss",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out time)) return stamp;
            // A second backup within the same second has a numeric suffix.
            return time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                (stamp.Length > 16 && stamp[15] == '_' ? "  #" + stamp.Substring(16) : stamp.Substring(15));
        }

        private void RefreshState(bool reloadSettings = true, string pendingSettings = null)
        {
            InstallState previous = _state;
            _state = DiscInstaller.DetectInstallState(CleanPath(TargetBox.Text));

            // Keep edits while typing a new installation path. Crossing a game
            // boundary must clear the previous game's choices, even without an INI.
            if (reloadSettings && (previous == null || previous.HasPatchIni || previous.HasLord2Exe ||
                _state.HasPatchIni || _state.HasLord2Exe || _state.Config == null))
            {
                _refreshing = true;
                try
                {
                    if (string.IsNullOrEmpty(pendingSettings)) _dirtyBugfixes = _dirtySmooth = false;
                    var cfg = _state.Config ?? new PatchConfig();
                    LoadIniIntoControls(string.IsNullOrEmpty(pendingSettings) ? cfg : PatchConfig.Parse(pendingSettings, cfg));
                }
                finally { _refreshing = false; }
            }

            if (previous == null || !string.Equals(previous.TargetDir, _state.TargetDir, StringComparison.OrdinalIgnoreCase) ||
                previous.IsInstalled != _state.IsInstalled || previous.IsPatched != _state.IsPatched)
                InstallSection.IsExpanded = !(_state.IsInstalled && _state.IsPatched);
            _snapshots.Clear();
            BackupCombo.Items.Clear();
            if (_state.DirectoryExists)
            {
                _snapshots.AddRange(PatchBackup.ListBackups(_state.TargetDir));
                foreach (BackupSnapshot sn in _snapshots)
                    BackupCombo.Items.Add(BackupTime(sn.Timestamp) + "  ·  " + sn.FileCount + " 项");
                if (BackupCombo.Items.Count > 0) BackupCombo.SelectedIndex = 0;
            }

            BackupCombo.Visibility = RestoreBtn.Visibility = _snapshots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            UpdateInstallAction();
            UpdateMediaTip();
            RefreshSaveList();
        }

        private void OnIsoChanged()
        {
            _isoChosen = true;
            ProgressPct.Text = "";
            UpdateInstallAction();
            UpdateButtons();
        }

        private void UpdateInstallAction()
        {
            bool installed = _state.IsInstalled;
            _discReady = DiscSession.IsIsoFile(CleanPath(DiscBox.Text));
            // An auto-detected ISO must never turn a patch update into a reinstall.
            _installFromIso = !installed || (_isoChosen && _discReady);
            ChkInstallPatch.Visibility = _installFromIso ? Visibility.Visible : Visibility.Collapsed;
            RemovePatchBtn.Visibility = !_installFromIso && _state.IsPatched ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumn(ChkAutoBackup, _installFromIso ? 2 : 0);
            InstallLabel.Text = _installFromIso ? (installed ? "重新安装游戏" : "安装游戏")
                                               : (_state.IsPatched ? "更新补丁" : "应用补丁");
            InstallIcon.Text = _installFromIso ? "\uE896" : "\uE90F";
            UpdateInstallOptions();
        }

        private void UpdateMediaTip()
        {
            string info = _state.TargetDir;
            if (_state.HasLord2Exe)
            {
                info += Environment.NewLine + _state.ResourceDir + Environment.NewLine + _state.ResourceAvis.Summary +
                    string.Format("  ·  背景音乐 {0}/2 首", _state.CdDataBgmCount);
                if (_state.OrigAviBackupCount > 0) info += string.Format("  ·  已备份 {0} 段原片", _state.OrigAviBackupCount);
                if (_state.CdDataBgmCount > 0) info += Environment.NewLine + string.Join("、", _state.CdDataBgmNames.ToArray());
            }
            if (!File.Exists(Ffmpeg.Executable) &&
                (_state.CdDataBgmCount < 2 || (ChkTranscodeAvi.IsChecked == true && !_state.ResourceAvis.AllCinepakReady)))
                info += Environment.NewLine + "缺少随包 FFmpeg，请从完整安装包运行";
            FooterInfo.ToolTip = info;
        }

        private void UpdateInstallOptions()
        {
            bool skipPatch = _installFromIso && ChkInstallPatch.IsChecked != true;
            if (skipPatch != _backupSuppressed)
            {
                if (skipPatch) _backupBeforeSkip = ChkAutoBackup.IsChecked == true;
                ChkAutoBackup.IsChecked = !skipPatch && _backupBeforeSkip;
                _backupSuppressed = skipPatch;
            }
            ChkAutoBackup.IsEnabled = !skipPatch;
            if (_installFromIso)
            {
                InstallGameBtn.ToolTip = skipPatch ? "从 ISO 安装游戏和光盘资源，跳过补丁部署"
                    : "从 ISO 安装游戏和光盘资源，自动应用所选兼容补丁";
                FooterInfo.Text = skipPatch ? "本次安装将跳过兼容补丁和补丁备份" : "安装完成后将自动应用所选兼容补丁";
            }
            else
            {
                InstallGameBtn.ToolTip = "部署兼容补丁文件。只修改游戏设置时，直接启动即可。";
                FooterInfo.Text = _state.IsPatched ? "启动时自动保存设置，无需更新补丁" : "首次启动前请先应用兼容补丁";
            }
            if (_state.ResourceError != null) FooterInfo.Text = _state.ResourceError;
        }

        private void UpdateButtons()
        {
            bool canPlay = !_busy && !_configUnavailable && _state.ResourceError == null && _state.IsInstalled;
            InstallGameBtn.IsEnabled = _installFromIso
                ? !_busy && !_configUnavailable && _discReady && !string.IsNullOrEmpty(_state.TargetDir)
                : canPlay;
            ChkShortcuts.IsEnabled = _installFromIso && !_busy;
            RestoreBtn.IsEnabled = !_busy && _snapshots.Count > 0;
            BackupCombo.IsEnabled = !_busy && _snapshots.Count > 0;
            RemovePatchBtn.IsEnabled = !_busy && _state.IsPatched;
            OpenDirBtn.IsEnabled = _state.DirectoryExists;
            LaunchBtn.IsEnabled = canPlay;
            bool input = PeekMsgFixEnabled;
            bool clock = _state.HasPatchIni && !_dirtyBugfixes && _state.Config != null ? _state.Config.VirtualClock : ChkBugfixes.IsChecked == true;
            // Disable dependent controls without clearing the user's selections.
            SpeedCombo.IsEnabled = clock;
            ChkUnfocusPause.IsEnabled = clock;
            ChkArrow.IsEnabled = input;
            string hint = "";
            if (!clock) hint = "调节游戏速度和切出时自动暂停需要启用“修复游戏已知问题”中的计时修复。";
            if (!input) hint += (clock ? "" : Environment.NewLine) +
                "开启“优化画面流畅度和按键响应”后，可使用方向键、键盘跳过、战役直达和快捷存读档。";
            OptionsHint.Text = hint;
            OptionsHint.Visibility = hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            bool canJump = canPlay && input;
            MissionCombo.IsEnabled = canJump;
            ChkMissionBriefing.IsEnabled = canJump;
            SaveCombo.IsEnabled = canJump && _saveEntries.Count > 0;
            RefreshSavesBtn.IsEnabled = !_busy && _state.DirectoryExists;
            BrowseSaveBtn.IsEnabled = canJump;
            OpenSaveDirBtn.IsEnabled = !_busy && !_configUnavailable && _state.DirectoryExists;
            UpdateLaunchButtons();
            ChkQuickSave.IsEnabled = !_busy && input;
            ChkHelpNewFirst.IsEnabled = !_busy;
            ChkKeyboardSkipOnly.IsEnabled = !_busy && input;
            ChkBugfixes.IsEnabled = !_busy;
            UpdateHotkeyControls();
        }

        private void UpdateLaunchButtons()
        {
            LaunchMissionBtn.IsEnabled = MissionCombo.IsEnabled && MissionCombo.SelectedIndex >= 0;
            int index = SaveCombo.SelectedIndex;
            LaunchSaveBtn.IsEnabled = SaveCombo.IsEnabled && index >= 0 && index < _saveEntries.Count && _saveEntries[index].IsValid;
        }

        private void BeginOperation()
        {
            _installLog = new LauncherLogs(_state.TargetDir);
            if (!_unsavedInstallLog) LogBox.Text = LauncherLogs.Read(_state.TargetDir, false);
            _busy = true;
            InstallSection.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.AppStarting;
            UpdateButtons();
        }

        private void EndOperation(bool reloadSettings)
        {
            string warning = _installLog.Save();
            _installLog = null;
            if (warning != null)
            {
                _unsavedInstallLog = true;
                LogBox.AppendText(warning + Environment.NewLine);
            }
            _busy = false;
            InstallSection.IsEnabled = true;
            Mouse.OverrideCursor = null;
            RefreshState(reloadSettings);
        }

        private void SetProgress(string msg, double pct, bool error, bool logMessage = false)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => SetProgress(msg, pct, error, logMessage)));
                return;
            }
            // Copy progress can report the same file hundreds of times.
            if (ProgressDetail.Text != msg)
            {
                ProgressDetail.Text = msg ?? "";
                if (logMessage) Log(msg);
            }
            pct = Math.Max(0, Math.Min(100, pct));
            Bar.Foreground = error ? ErrorBrush : (pct >= 100 ? SuccessBrush : AccentBrush);
            Bar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(pct, TimeSpan.FromMilliseconds(160))
                { EasingFunction = new QuadraticEase() });
            ProgressPct.Text = string.Format("{0:0}%", pct);
            TaskbarItemInfo.ProgressState = error ? TaskbarItemProgressState.Error
                : (pct > 0 && pct < 100 ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.None);
            TaskbarItemInfo.ProgressValue = pct / 100.0;
        }

        private void RefreshOpenLog()
        {
            bool runtime = RunLogExpander.IsExpanded;
            if (!runtime && (!LogExpander.IsExpanded || _installLog != null || _unsavedInstallLog)) return;
            TextBox box = runtime ? RunLogBox : LogBox;
            string text = LauncherLogs.Read(_state.TargetDir, runtime);
            if (text.Length == 0) text = runtime ? "暂无运行日志。" : "暂无安装日志。";
            if (box.Text == text) return;
            box.Text = text;
            box.ScrollToEnd();
        }

        private void Log(string line)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<string>(Log), line);
                return;
            }
            if (_installLog == null) return;
            LogBox.AppendText(_installLog.Record(line));
            LogBox.ScrollToEnd();
        }

        private void PickIso()
        {
            var dlg = new OpenFileDialog
            {
                Title = "选择生死之间 II 游戏 ISO",
                Filter = "ISO 镜像 (*.iso)|*.iso",
                DefaultExt = ".iso",
                CheckFileExists = true
            };
            if (dlg.ShowDialog(this) == true && DiscSession.IsIsoFile(dlg.FileName))
                SelectIso(dlg.FileName);
        }

        private void SelectIso(string path)
        {
            InstallSection.IsExpanded = true;
            if (DiscBox.Text != path) DiscBox.Text = path;
            else OnIsoChanged();
        }

        private void PickTargetDir()
        {
            string init = _state.TargetDir;
            if (init == null || !Directory.Exists(init)) init = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string picked = FolderPicker.Pick(new WindowInteropHelper(this).Handle, "选择游戏安装目标目录", init);
            if (picked != null) TargetBox.Text = picked;
        }

        // Only the freshly installed UI inherits these values. Consume them before
        // it can start the game, FFmpeg or another launcher.
        private const string HandoffPrefix = "LORD2_SETUP_HANDOFF_";

        private static string TakeHandoffValue(string name)
        {
            string value = Environment.GetEnvironmentVariable(HandoffPrefix + name);
            if (value != null) Environment.SetEnvironmentVariable(HandoffPrefix + name, null);
            return value;
        }

        private void RestoreInstallHandoff()
        {
            Guid id;
            if (!Guid.TryParseExact(TakeHandoffValue("READY"), "N", out id))
            {
                RefreshState();
                return;
            }

            ChkTranscodeAvi.IsChecked = TakeHandoffValue("TRANSCODE") != "0";
            ChkShortcuts.IsChecked = TakeHandoffValue("SHORTCUTS") != "0";
            ChkAutoBackup.IsChecked = TakeHandoffValue("BACKUP") != "0";
            _dirtyBugfixes = TakeHandoffValue("FIXES_CHANGED") == "1";
            _dirtySmooth = TakeHandoffValue("SMOOTH_CHANGED") == "1";
            RefreshState(pendingSettings: TakeHandoffValue("SETTINGS"));

            EventHandler rendered = null;
            rendered = (s, e) =>
            {
                ContentRendered -= rendered;
                try
                {
                    using (var ready = EventWaitHandle.OpenExisting(HandoffPrefix + id.ToString("N")))
                        ready.Set();
                }
                catch (WaitHandleCannotBeOpenedException) { } // The installer may have timed out.
                catch (UnauthorizedAccessException) { }
            };
            ContentRendered += rendered;
        }

        private async Task ReopenInstalledLauncher(InstallRequest req)
        {
            string target = req.TargetDir;
            string launcher = System.IO.Path.Combine(target, DiscConstants.LauncherExeName);
            _reopening = true;
            IsEnabled = false;
            try
            {
                var start = new ProcessStartInfo(launcher) { WorkingDirectory = target, UseShellExecute = false };
                string id = Guid.NewGuid().ToString("N");
                start.EnvironmentVariables[HandoffPrefix + "READY"] = id;
                start.EnvironmentVariables[HandoffPrefix + "TRANSCODE"] = ChkTranscodeAvi.IsChecked == true ? "1" : "0";
                start.EnvironmentVariables[HandoffPrefix + "SHORTCUTS"] = ChkShortcuts.IsChecked == true ? "1" : "0";
                start.EnvironmentVariables[HandoffPrefix + "BACKUP"] = req.AutoBackup ? "1" : "0";
                // Without a patch, keep the user's choices in the next window
                // without creating the game's active lord2patch.ini.
                if (!req.InstallPatch)
                {
                    start.EnvironmentVariables[HandoffPrefix + "FIXES_CHANGED"] = _dirtyBugfixes ? "1" : "0";
                    start.EnvironmentVariables[HandoffPrefix + "SMOOTH_CHANGED"] = _dirtySmooth ? "1" : "0";
                    start.EnvironmentVariables[HandoffPrefix + "SETTINGS"] =
                        Lord2Shared.PatchIni.Update("", req.Settings);
                }

                using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, HandoffPrefix + id))
                using (var child = Process.Start(start))
                {
                    if (child == null) throw new InvalidOperationException("未能创建启动器进程。");
                    await Task.Run(() =>
                    {
                        var timer = Stopwatch.StartNew();
                        while (!ready.WaitOne(100))
                        {
                            if (child.HasExited) throw new InvalidOperationException("新启动器已提前退出。");
                            if (timer.ElapsedMilliseconds >= 15000) throw new TimeoutException("等待新窗口就绪超时。");
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                string notice = "游戏已安装，但未能确认游戏目录中的启动器已就绪。" + Environment.NewLine + ex.Message;
                var log = new LauncherLogs(target);
                LogBox.AppendText(log.Record(notice));
                if (log.Save() != null) _unsavedInstallLog = true;
                LogExpander.IsExpanded = true;
                MessageBox.Show(this, notice + "\n\n仍可在本窗口继续操作。", "启动器未切换", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            finally
            {
                _reopening = false;
                IsEnabled = true;
            }
            Close();
        }

        private async Task<bool> DoApplyPatch(bool installFromIso = false)
        {
            string target = _state.TargetDir;
            string discSource = _discReady ? CleanPath(DiscBox.Text) : null;
            if (string.IsNullOrEmpty(target) || (installFromIso && discSource == null)) return false;

            // Capture all choices before the worker starts.
            bool installPatch = !installFromIso || ChkInstallPatch.IsChecked == true;
            var req = new InstallRequest
            {
                TargetDir = target,
                DiscSource = discSource,
                Settings = CollectIniOverrides(),
                AutoBackup = installPatch && ChkAutoBackup.IsChecked == true,
                TranscodeCinepak = ChkTranscodeAvi.IsChecked == true,
                InstallPatch = installPatch,
                CreateShortcuts = ChkShortcuts.IsChecked == true
            };

            bool patched = false;
            BeginOperation();
            SetProgress(installFromIso ? "正在打开 ISO 镜像…" : "正在应用兼容补丁…", 1, false);
            try
            {
                Action<string, double> progress = (msg, pct) => SetProgress(msg, pct, false, installFromIso);
                PatchApplyResult pr = await Task.Run(() => installFromIso
                    ? PatchOps.InstallGame(req, progress, Log)
                    : PatchOps.ApplyPatch(req, progress, Log));

                string message = "游戏安装完成，已跳过补丁";
                if (pr != null)
                {
                    message = installFromIso ? "安装和补丁应用完成" : "补丁已应用";
                    if (pr.BackupDir != null) message += " · 已备份原文件";
                    if (pr.AviAfter.AllCinepakReady) message += " · 过场动画已转码";
                    else if (pr.EffectiveSkipAvi) message += " · 已设置跳过过场动画";
                    if (pr.BgmResult != null) message += string.Format(" · 背景音乐 {0}/2 首", pr.BgmResult.ReadyCount);
                    patched = true;
                    InstallSection.IsExpanded = false;
                }
                SetProgress(message, 100, false);
                Log(message + "。");
            }
            catch (Exception ex)
            {
                string title = installFromIso ? "安装未完成" : "应用补丁失败";
                Log(title + "：" + ex.Message);
                SetProgress(title + "：" + ex.Message, 0, true);
                LogExpander.IsExpanded = true;
                MessageBox.Show(this, ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            finally
            {
                _isoChosen = false;
                EndOperation(patched);
            }

            if (installFromIso) await ReopenInstalledLauncher(req);
            return true;
        }

        private async Task RestoreOrRemovePatch(bool remove)
        {
            string target = _state.TargetDir;
            if (string.IsNullOrEmpty(target)) return;
            BackupSnapshot snapshot = null;
            string prompt;
            if (remove)
            {
                prompt = "将移除 ddraw.dll、DdrawProxyImpl.dll 和 lord2patch.ini。若有原版动画备份将自动还原。启动器、原版 Lord2.exe 和存档将保留。\n\n确定继续吗？";
            }
            else
            {
                int idx = BackupCombo.SelectedIndex;
                if (idx < 0 || idx >= _snapshots.Count) return;
                snapshot = _snapshots[idx];
                prompt = "确定要还原这份备份吗？\n\n备份时间：" + BackupTime(snapshot.Timestamp) + "\n游戏目录：" + target +
                    "\n\n若有原版动画备份，将一并恢复。存档和 MYGAME.INI 将保留。";
            }
            if (MessageBox.Show(this, prompt, remove ? "确认移除补丁" : "确认还原备份",
                MessageBoxButton.YesNo, remove ? MessageBoxImage.Warning : MessageBoxImage.Question,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;

            bool completed = false;
            BeginOperation();
            SetProgress(remove ? "正在移除补丁文件…" : "正在从备份快照还原…", 50, false);
            try
            {
                RestoreResult result = await Task.Run(() => remove
                    ? PatchBackup.RemovePatchOnly(target)
                    : PatchBackup.RestoreBackup(target, snapshot.Path));
                completed = true;
                Log(remove
                    ? string.Format("移除补丁完成：已删除 {0} 个补丁文件，恢复原版 AVI {1} 个。", result.DeletedFiles, result.RestoredAvis)
                    : string.Format("还原完成：恢复 {0} 个文件，删除 {1} 个新增补丁文件，恢复原版 AVI {2} 个。",
                        result.RestoredFiles, result.DeletedFiles, result.RestoredAvis));
                SetProgress(remove ? "已移除补丁文件。" : "已还原 " + BackupTime(snapshot.Timestamp) + " 的备份。", 100, false);
            }
            catch (Exception ex)
            {
                string error = (remove ? "移除补丁失败：" : "还原失败：") + ex.Message;
                Log(error);
                SetProgress(error, 0, true);
                LogExpander.IsExpanded = true;
            }
            finally
            {
                EndOperation(completed);
            }
        }

        private void OpenDirectory(bool isolatedSaves)
        {
            if (!_state.DirectoryExists) return;
            try
            {
                string path = isolatedSaves ? SaveVault.EnsureIsolatedSaveDir(_state.TargetDir, _state.Config) : _state.TargetDir;
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, (isolatedSaves ? "打开快存目录失败：" : "打开游戏目录失败：") + ex.Message,
                    "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async Task DoLaunchMission()
        {
            int idx = MissionCombo.SelectedIndex;
            if (idx < 0 || idx >= MissionMapSizes.Length) return;
            bool briefing = ChkMissionBriefing.IsChecked == true;
            await DoLaunch(idx + 1, briefing, null);
        }

        private async Task DoLaunchSelectedSave()
        {
            int idx = SaveCombo.SelectedIndex;
            if (idx < 0 || idx >= _saveEntries.Count) return;
            SaveFileEntry e = _saveEntries[idx];
            if (!e.IsValid)
            {
                MessageBox.Show(this, "所选存档格式无效或已损坏：\n" + e.FullPath, "无法载入", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            await DoLaunch(0, null, e.FullPath);
        }

        private async Task DoBrowseAndStageSave()
        {
            string target = _state.TargetDir;
            if (string.IsNullOrEmpty(target)) return;
            var dlg = new OpenFileDialog
            {
                Title = "选择个人存档或关卡文件 (*.SAV / *.MSN)",
                Filter = "生死之间 II 存档/关卡 (*.sav;*.msn)|*.sav;*.msn|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(target) ? target : PatchOps.LauncherDir
            };
            if (dlg.ShowDialog(this) != true) return;
            SaveFileEntry meta = SaveVault.Inspect(dlg.FileName, true);
            if (!meta.IsValid)
            {
                MessageBox.Show(this, "所选文件不是有效的《生死之间 II》v1.0 存档或关卡：\n" + dlg.FileName, "格式无效", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            await DoLaunch(0, null, dlg.FileName);
        }

        private async Task DoLaunch(int bootMission1Based, bool? bootMissionBriefing, string bootSavePath)
        {
            string target = _state.TargetDir;
            if (string.IsNullOrEmpty(target)) return;

            if (!_state.IsPatched)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "目标目录尚未部署兼容补丁。\n\n是否先应用补丁再启动游戏？",
                    "尚未应用补丁", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);
                if (r != MessageBoxResult.Yes) return;
                if (!await DoApplyPatch()) return;
            }
            else
            {
                // Save the visible preferences before launching.
                try
                {
                    PatchOps.SaveLaunchSettings(target, CollectIniOverrides());
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "未启动游戏。请检查设置文件是否被占用，刷新后重试。\n" + ex.Message,
                        "设置未保存", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }

            int rc;
            try
            {
                rc = Lord2Shared.GameLaunch.Run(target, bootMission1Based, bootMissionBriefing, bootSavePath);
            }
            catch (Exception ex)
            {
                RunLogExpander.IsExpanded = true;
                RefreshOpenLog();
                MessageBox.Show(this, "启动失败：\n" + ex.Message, "启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (RunLogExpander.IsExpanded) RefreshOpenLog();
            if (rc == 0) return;
            if (rc == 3)
            {
                MessageBox.Show(this, "游戏已在运行中（单实例互斥）。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                RunLogExpander.IsExpanded = true;
                MessageBox.Show(this, "启动失败，退出码=" + rc + "。请查看最新一次运行日志。", "启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (_reopening) { e.Cancel = true; return; }
            if (_busy)
            {
                e.Cancel = true;
                MessageBox.Show(this, "正在执行安装或备份操作，请等待完成后再关闭窗口。", "请稍候", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private string DroppedPath(DragEventArgs e)
        {
            if (_busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length != 1) return null;
            string path = paths[0];
            if (DiscSession.IsIsoFile(path)) return path;
            if (Directory.Exists(path)) return DiscInstaller.IsValidDiscRoot(path) ? null : path;
            return File.Exists(path) && string.Equals(System.IO.Path.GetFileName(path), "Lord2.exe",
                StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetDirectoryName(path) : null;
        }

        private void OnDragEnterOver(object sender, DragEventArgs e)
        {
            bool ok = DroppedPath(e) != null;
            e.Effects = ok ? DragDropEffects.Link : DragDropEffects.None;
            if (ok && DropOverlay.Visibility != Visibility.Visible)
            {
                DropOverlay.Visibility = Visibility.Visible;
                DropOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
            }
            e.Handled = true;
        }

        private void OnDragLeave(object sender, DragEventArgs e)
        {
            Point p = e.GetPosition(this);
            if (p.X <= 0 || p.Y <= 0 || p.X >= ActualWidth || p.Y >= ActualHeight)
                DropOverlay.Visibility = Visibility.Collapsed;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            string p = DroppedPath(e);
            if (p == null) return;
            if (Directory.Exists(p)) TargetBox.Text = p;
            else SelectIso(p);
            Activate();
        }
    }

    // Modern Explorer folder picker (IFileOpenDialog)
    internal static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogRCW { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItem ppv);

        private const uint FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_PATHMUSTEXIST = 0x800, FOS_NOCHANGEDIR = 0x8;
        private const uint SIGDN_FILESYSPATH = 0x80058000;

        public static string Pick(IntPtr owner, string title, string initialDir)
        {
            IFileDialog dlg = null;
            try
            {
                dlg = (IFileDialog)new FileOpenDialogRCW();
                uint opts;
                dlg.GetOptions(out opts);
                dlg.SetOptions(opts | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST | FOS_NOCHANGEDIR);
                dlg.SetTitle(title);
                dlg.SetOkButtonLabel("选择此文件夹");
                if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir))
                {
                    try
                    {
                        Guid iid = typeof(IShellItem).GUID;
                        IShellItem folder;
                        SHCreateItemFromParsingName(initialDir, IntPtr.Zero, ref iid, out folder);
                        dlg.SetFolder(folder);
                    }
                    catch { }
                }
                if (dlg.Show(owner) != 0) return null;
                IShellItem result;
                dlg.GetResult(out result);
                string path;
                result.GetDisplayName(SIGDN_FILESYSPATH, out path);
                return path;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (dlg != null) Marshal.ReleaseComObject(dlg);
            }
        }
    }
}
