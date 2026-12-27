using System;
using System.Drawing;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Brushes = System.Windows.Media.Brushes;
using Brush = System.Windows.Media.Brush;
using FontFamily = System.Windows.Media.FontFamily;
using Forms = System.Windows.Forms;

namespace ListCleaner
{
    public class MainWindow : Window
    {
        private const int HOTKEY_ID = 9001;

        private readonly AppConfig _config;
        private readonly MonitoringEngine _engine;
        private readonly bool _startMinimizedArg;
        private bool _isClosingForReal;
        private bool _shownHiddenTip;
        private bool _capturingHotkey;
        private bool _suppressUiEvents;
        private bool _taskSchedulerEnabled;
        private bool _dirtyConfig;

        private System.Drawing.Icon _trayIconResource;
        private System.Windows.Media.Imaging.BitmapSource _cachedLogoSource;
        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayOpenItem;
        private Forms.ToolStripMenuItem _trayToggleItem;
        private Forms.ToolStripMenuItem _trayPurgeItem;
        private Forms.ToolStripMenuItem _trayExitItem;
        private HwndSource _hwndSource;
        private System.Windows.Threading.DispatcherTimer _idleRefreshTimer;
        private System.Windows.Threading.DispatcherTimer _saveDebounceTimer;
        private MemorySnapshot _lastSnapshot;

        // UI Elements
        private Grid _rootGrid;
        private Border _statusPill;
        private TextBlock _statusPillText;
        private Button _langBtn;
        private Button _themeBtn;
        private Button _pinBtn;

        private TextBlock _totalMemVal;
        private TextBlock _availMemVal;
        private Border _availBarTrack;
        private Border _availBarFill;
        private TextBlock _availPctText;
        private TextBlock _standbyVal;
        private Border _standbyBarTrack;
        private Border _standbyBarFill;
        private TextBlock _standbyThreshText;
        private TextBlock _freeMemVal;
        private TextBlock _freeThreshText;

        private TextBlock _statsPurgedText;
        private TextBlock _statsFreedText;
        private TextBlock _statsLastText;
        private TextBlock _statsPageFileText;
        private TextBlock _statsTimerTypeText;

        private TextBox _standbyInput;
        private TextBox _freeInput;
        private TextBox _pollingInput;
        private Button _exclusionBtn;

        private CheckBox _customTimerCheck;
        private TextBox _wantedResInput;
        private TextBlock _curResText;
        private TextBlock _minResText;
        private TextBlock _maxResText;
        private CheckBox _startMinimizedCheck;
        private CheckBox _taskSchedulerCheck;
        private CheckBox _hotkeyCheck;
        private TextBox _hotkeyBox;

        private Button _startBtn;
        private Button _stopBtn;
        private Button _purgeBtn;
        private TextBlock _footerNote;

        public MainWindow(AppConfig config, MonitoringEngine engine, bool startMinimizedArg)
        {
            _config = config;
            _engine = engine;
            _startMinimizedArg = startMinimizedArg;

            Title = "List Cleaner";
            Width = 760;
            Height = 620;
            MinWidth = 700;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanMinimize;
            FontFamily = new FontFamily("Segoe UI");
            Topmost = _config.AlwaysOnTop;

            _taskSchedulerEnabled = TaskSchedulerHelper.IsEnabled();
            LoadCachedIcons();

            BuildUi();
            SetupTrayIcon();
            if (_cachedLogoSource != null)
                this.Icon = _cachedLogoSource;

            _engine.SnapshotUpdated += OnSnapshotUpdated;
            _engine.ActiveStateChanged += OnActiveStateChanged;
            _engine.PurgeCompleted += OnPurgeCompleted;

            SourceInitialized += OnWindowSourceInitialized;
            Closing += OnWindowClosing;
            StateChanged += OnWindowStateChanged;
            SizeChanged += delegate { if (_lastSnapshot != null) UpdateUiFromSnapshot(_lastSnapshot); };

            _saveDebounceTimer = new System.Windows.Threading.DispatcherTimer();
            _saveDebounceTimer.Interval = TimeSpan.FromMilliseconds(350);
            _saveDebounceTimer.Tick += delegate
            {
                _saveDebounceTimer.Stop();
                if (_dirtyConfig)
                {
                    _dirtyConfig = false;
                    ConfigManager.Save(_config);
                }
            };

            _idleRefreshTimer = new System.Windows.Threading.DispatcherTimer();
            _idleRefreshTimer.Interval = TimeSpan.FromMilliseconds(1500);
            _idleRefreshTimer.Tick += delegate
            {
                if (!_engine.IsActive)
                {
                    MemorySnapshot snap = _engine.TakeSnapshot();
                    UpdateUiFromSnapshot(snap);
                }
            };
            _idleRefreshTimer.Start();

            // Initial snapshot
            UpdateUiFromSnapshot(_engine.TakeSnapshot());
            UpdateActiveButtons(_engine.IsActive);

            Loaded += delegate
            {
                if (_lastSnapshot != null)
                    UpdateUiFromSnapshot(_lastSnapshot);

                if (_config.StartMinimized || _startMinimizedArg)
                {
                    HideToTray(false);
                    if (!_engine.IsActive)
                        _engine.Start();
                }
            };
        }

        private Brush B(string hex)
        {
            return (Brush)new BrushConverter().ConvertFromString(hex);
        }

        private void OnWindowSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
                _hwndSource.AddHook(WndProc);

            NativeMethods.SetWindowDarkTitleBar(hwnd, _config.DarkMode);
            ApplyHotkeyRegistration(false);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                _engine.PurgeNow();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void ApplyHotkeyRegistration(bool warnOnFailure)
        {
            if (_hwndSource == null) return;
            IntPtr hwnd = _hwndSource.Handle;
            NativeMethods.UnregisterHotKey(hwnd, HOTKEY_ID);

            if (_config.HotkeyEnabled && _config.HotkeyVKey > 0)
            {
                uint mods = (uint)(_config.HotkeyModifiers | NativeMethods.MOD_NOREPEAT);
                bool ok = NativeMethods.RegisterHotKey(hwnd, HOTKEY_ID, mods, (uint)_config.HotkeyVKey);
                if (!ok && warnOnFailure)
                {
                    MessageBox.Show(Loc.T("hotkey_err_msg"), Loc.T("hotkey_err_title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void BuildUi()
        {
            bool dark = _config.DarkMode;

            Brush bg = dark ? B("#0B1120") : B("#F1F5F9");
            Brush cardBg = dark ? B("#131C2E") : B("#FFFFFF");
            Brush stripBg = dark ? B("#0F172A") : B("#E2E8F0");
            Brush border = dark ? B("#243044") : B("#CBD5E1");
            Brush textPrimary = dark ? B("#F1F5F9") : B("#0F172A");
            Brush textMuted = dark ? B("#94A3B8") : B("#64748B");
            Brush inputBg = dark ? B("#0B1120") : B("#F8FAFC");

            Background = bg;

            _rootGrid = new Grid();
            _rootGrid.Margin = new Thickness(20, 18, 20, 16);
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // KPI row
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Stats strip
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Controls
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Actions
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // 1. HEADER
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border logoBadge = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 12, 0)
            };
            if (_cachedLogoSource != null)
            {
                logoBadge.Child = new System.Windows.Controls.Image
                {
                    Source = _cachedLogoSource,
                    Width = 42,
                    Height = 42,
                    Stretch = Stretch.UniformToFill
                };
            }
            Grid.SetColumn(logoBadge, 0);
            header.Children.Add(logoBadge);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = "List Cleaner",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = textPrimary
            });
            _statusPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 2, 9, 2),
                Margin = new Thickness(10, 2, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = B("#334155")
            };
            _statusPillText = new TextBlock
            {
                Text = Loc.T("status_idle"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            _statusPill.Child = _statusPillText;
            titleRow.Children.Add(_statusPill);
            titleStack.Children.Add(titleRow);

            titleStack.Children.Add(new TextBlock
            {
                Text = Loc.T("subtitle"),
                FontSize = 11.5,
                Foreground = textMuted,
                Margin = new Thickness(0, 1, 0, 0)
            });
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            StackPanel headerActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _langBtn = MakePillButton(Loc.T("lang_btn"), dark ? "#1E293B" : "#E2E8F0", textPrimary, 46, 30);
            _langBtn.Margin = new Thickness(0, 0, 8, 0);
            _langBtn.Click += OnLangToggle;
            headerActions.Children.Add(_langBtn);

            _pinBtn = MakePillButton(_config.AlwaysOnTop ? Loc.T("pinned") : Loc.T("pin"), _config.AlwaysOnTop ? "#0EA5E9" : (dark ? "#1E293B" : "#E2E8F0"), _config.AlwaysOnTop ? Brushes.White : textPrimary, 72, 30);
            _pinBtn.Margin = new Thickness(0, 0, 8, 0);
            _pinBtn.Click += OnPinToggle;
            headerActions.Children.Add(_pinBtn);

            _themeBtn = MakePillButton(dark ? Loc.T("theme_light") : Loc.T("theme_dark"), dark ? "#1E293B" : "#E2E8F0", textPrimary, 66, 30);
            _themeBtn.Click += OnThemeToggle;
            headerActions.Children.Add(_themeBtn);

            Grid.SetColumn(headerActions, 2);
            header.Children.Add(headerActions);

            Grid.SetRow(header, 0);
            _rootGrid.Children.Add(header);

            // 2. KPI TELEMETRY CARDS
            Grid kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            for (int i = 0; i < 4; i++)
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border dummyBar1, dummyBar2, dummyTrack1, dummyTrack2;
            TextBlock dummySub1;
            kpiGrid.Children.Add(MakeKpiCard(0, Loc.T("kpi_total"), "#6366F1", cardBg, border, textPrimary, textMuted, out _totalMemVal, out dummyTrack1, out dummyBar1, out dummySub1, Loc.T("kpi_phys_ram")));
            kpiGrid.Children.Add(MakeKpiCard(1, Loc.T("kpi_avail"), "#10B981", cardBg, border, textPrimary, textMuted, out _availMemVal, out _availBarTrack, out _availBarFill, out _availPctText, null));
            kpiGrid.Children.Add(MakeKpiCard(2, Loc.T("kpi_standby"), "#06B6D4", cardBg, border, textPrimary, textMuted, out _standbyVal, out _standbyBarTrack, out _standbyBarFill, out _standbyThreshText, null));
            kpiGrid.Children.Add(MakeKpiCard(3, Loc.T("kpi_free"), "#F59E0B", cardBg, border, textPrimary, textMuted, out _freeMemVal, out dummyTrack2, out dummyBar2, out _freeThreshText, null));

            Grid.SetRow(kpiGrid, 1);
            _rootGrid.Children.Add(kpiGrid);

            // 3. STATS STRIP
            Border statsStrip = new Border
            {
                Background = stripBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 0, 14)
            };
            Grid stripGrid = new Grid();
            for (int i = 0; i < 5; i++)
                stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            stripGrid.Children.Add(MakeStatCell(0, Loc.T("stat_purged"), "0", textPrimary, textMuted, out _statsPurgedText));
            stripGrid.Children.Add(MakeStatCell(1, Loc.T("stat_freed"), "0 MB", textPrimary, textMuted, out _statsFreedText));
            stripGrid.Children.Add(MakeStatCell(2, Loc.T("stat_last"), Loc.T("stat_never"), textPrimary, textMuted, out _statsLastText));
            stripGrid.Children.Add(MakeStatCell(3, Loc.T("stat_pagefile"), "--", textPrimary, textMuted, out _statsPageFileText));
            stripGrid.Children.Add(MakeStatCell(4, Loc.T("stat_timer_type"), _engine.PerformanceTimerType, textPrimary, textMuted, out _statsTimerTypeText));

            statsStrip.Child = stripGrid;
            Grid.SetRow(statsStrip, 2);
            _rootGrid.Children.Add(statsStrip);

            // 4. TWO-COLUMN CONTROLS
            Grid controlsGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            controlsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            controlsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            controlsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Card: Auto-Purge Rules
            Border rulesCard = new Border
            {
                Background = cardBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 14, 16, 14)
            };
            StackPanel rulesStack = new StackPanel();
            rulesStack.Children.Add(new TextBlock
            {
                Text = Loc.T("sec_rules"),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = B("#06B6D4"),
                Margin = new Thickness(0, 0, 0, 10)
            });

            _standbyInput = AddLabeledInput(rulesStack, Loc.T("lbl_list_size"), _config.StandbyListValue, inputBg, border, textPrimary, textMuted);
            _standbyInput.TextChanged += OnRuleChanged;

            _freeInput = AddLabeledInput(rulesStack, Loc.T("lbl_free_mem"), _config.FreeMemoryValue, inputBg, border, textPrimary, textMuted);
            _freeInput.TextChanged += OnRuleChanged;

            _pollingInput = AddLabeledInput(rulesStack, Loc.T("lbl_polling"), _config.PollingRateSTR, inputBg, border, textPrimary, textMuted);
            _pollingInput.TextChanged += OnRuleChanged;

            int exclCount = _config.ExclusionList != null ? _config.ExclusionList.Count : 0;
            _exclusionBtn = MakePillButton(Loc.F("btn_exclusion", exclCount), dark ? "#1E293B" : "#E2E8F0", textPrimary, double.NaN, 34);
            _exclusionBtn.Margin = new Thickness(0, 8, 0, 0);
            _exclusionBtn.Click += OnExclusionClick;
            rulesStack.Children.Add(_exclusionBtn);

            rulesCard.Child = rulesStack;
            Grid.SetColumn(rulesCard, 0);
            controlsGrid.Children.Add(rulesCard);

            // Right Card: Timer & System
            Border timerCard = new Border
            {
                Background = cardBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 14, 16, 14)
            };
            StackPanel timerStack = new StackPanel();
            timerStack.Children.Add(new TextBlock
            {
                Text = Loc.T("sec_timer"),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = B("#10B981"),
                Margin = new Thickness(0, 0, 0, 10)
            });

            _customTimerCheck = new CheckBox
            {
                Content = Loc.T("chk_custom_timer"),
                IsChecked = _config.CustomTimer,
                Foreground = textPrimary,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _customTimerCheck.Checked += OnOptionChanged;
            _customTimerCheck.Unchecked += OnOptionChanged;
            timerStack.Children.Add(_customTimerCheck);

            Grid resInputRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            resInputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            resInputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
            resInputRow.Children.Add(new TextBlock
            {
                Text = Loc.T("lbl_wanted_res"),
                Foreground = textMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            _wantedResInput = new TextBox
            {
                Text = _config.WantedResolution.ToString("0.0##", CultureInfo.InvariantCulture),
                Height = 28,
                FontSize = 12.5,
                Padding = new Thickness(8, 3, 8, 3),
                Background = inputBg,
                Foreground = textPrimary,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CaretBrush = textPrimary,
                HorizontalContentAlignment = HorizontalAlignment.Right
            };
            _wantedResInput.TextChanged += OnRuleChanged;
            Grid.SetColumn(_wantedResInput, 1);
            resInputRow.Children.Add(_wantedResInput);
            timerStack.Children.Add(resInputRow);

            // Resolution chips
            Grid resChips = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 3; i++)
                resChips.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            resChips.Children.Add(MakeResChip(0, Loc.T("chip_cur"), stripBg, textPrimary, textMuted, out _curResText));
            resChips.Children.Add(MakeResChip(1, Loc.T("chip_min"), stripBg, textPrimary, textMuted, out _minResText));
            resChips.Children.Add(MakeResChip(2, Loc.T("chip_max"), stripBg, textPrimary, textMuted, out _maxResText));
            timerStack.Children.Add(resChips);

            _startMinimizedCheck = new CheckBox
            {
                Content = Loc.T("chk_start_min"),
                IsChecked = _config.StartMinimized,
                Foreground = textPrimary,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 5)
            };
            _startMinimizedCheck.Checked += OnOptionChanged;
            _startMinimizedCheck.Unchecked += OnOptionChanged;
            timerStack.Children.Add(_startMinimizedCheck);

            _taskSchedulerCheck = new CheckBox
            {
                Content = Loc.T("chk_task_sched"),
                IsChecked = _taskSchedulerEnabled,
                Foreground = textPrimary,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _taskSchedulerCheck.Checked += OnTaskSchedulerChanged;
            _taskSchedulerCheck.Unchecked += OnTaskSchedulerChanged;
            timerStack.Children.Add(_taskSchedulerCheck);

            Grid hkRow = new Grid();
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _hotkeyCheck = new CheckBox
            {
                Content = Loc.T("chk_hotkey"),
                IsChecked = _config.HotkeyEnabled,
                Foreground = textPrimary,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _hotkeyCheck.Checked += OnHotkeyCheckChanged;
            _hotkeyCheck.Unchecked += OnHotkeyCheckChanged;
            hkRow.Children.Add(_hotkeyCheck);

            _hotkeyBox = new TextBox
            {
                Text = FormatHotkey(_config.HotkeyModifiers, _config.HotkeyVKey),
                Height = 26,
                IsReadOnly = true,
                FontSize = 11.5,
                Background = inputBg,
                Foreground = textPrimary,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            _hotkeyBox.GotFocus += delegate
            {
                _capturingHotkey = true;
                _hotkeyBox.Text = Loc.T("hotkey_press");
            };
            _hotkeyBox.LostFocus += delegate
            {
                _capturingHotkey = false;
                _hotkeyBox.Text = FormatHotkey(_config.HotkeyModifiers, _config.HotkeyVKey);
            };
            _hotkeyBox.PreviewKeyDown += OnHotkeyPreviewKeyDown;
            Grid.SetColumn(_hotkeyBox, 1);
            hkRow.Children.Add(_hotkeyBox);
            timerStack.Children.Add(hkRow);

            timerCard.Child = timerStack;
            Grid.SetColumn(timerCard, 2);
            controlsGrid.Children.Add(timerCard);

            Grid.SetRow(controlsGrid, 3);
            _rootGrid.Children.Add(controlsGrid);

            // 5. ACTION BAR
            Grid actionBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            actionBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });

            _startBtn = MakePillButton(Loc.T("btn_start"), "#10B981", Brushes.White, double.NaN, 40);
            _startBtn.FontSize = 12.5;
            _startBtn.Click += delegate { _engine.Start(); };
            Grid.SetColumn(_startBtn, 0);
            actionBar.Children.Add(_startBtn);

            _stopBtn = MakePillButton(Loc.T("btn_stop"), "#475569", Brushes.White, double.NaN, 40);
            _stopBtn.FontSize = 12.5;
            _stopBtn.Click += delegate { _engine.Stop(); };
            Grid.SetColumn(_stopBtn, 2);
            actionBar.Children.Add(_stopBtn);

            _purgeBtn = MakePillButton(Loc.T("btn_purge"), "#F43F5E", Brushes.White, double.NaN, 40);
            _purgeBtn.FontSize = 12.5;
            _purgeBtn.Click += delegate { _engine.PurgeNow(); };
            Grid.SetColumn(_purgeBtn, 4);
            actionBar.Children.Add(_purgeBtn);

            Grid.SetRow(actionBar, 4);
            _rootGrid.Children.Add(actionBar);

            // 6. FOOTER
            _footerNote = new TextBlock
            {
                Text = Loc.T("footer"),
                FontSize = 11,
                Foreground = textMuted,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(_footerNote, 5);
            _rootGrid.Children.Add(_footerNote);

            Content = _rootGrid;
        }

        private Border MakeKpiCard(int col, string title, string accentHex, Brush cardBg, Brush border, Brush textPrimary, Brush textMuted,
            out TextBlock valueText, out Border barTrack, out Border barFill, out TextBlock subText, string initialSub)
        {
            Border card = new Border
            {
                Background = cardBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(13, 11, 13, 11),
                Margin = new Thickness(col == 0 ? 0 : 5, 0, col == 3 ? 0 : 5, 0)
            };

            StackPanel stack = new StackPanel();

            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            titleRow.Children.Add(new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = B(accentHex),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            titleRow.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = textMuted
            });
            stack.Children.Add(titleRow);

            valueText = new TextBlock
            {
                Text = "-- MB",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = textPrimary
            };
            stack.Children.Add(valueText);

            barTrack = null;
            barFill = null;
            if (col == 1 || col == 2)
            {
                barTrack = new Border
                {
                    Height = 4,
                    CornerRadius = new CornerRadius(2),
                    Background = _config.DarkMode ? B("#1E293B") : B("#E2E8F0"),
                    Margin = new Thickness(0, 7, 0, 4),
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                barFill = new Border
                {
                    Height = 4,
                    CornerRadius = new CornerRadius(2),
                    Background = B(accentHex),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = 0
                };
                barTrack.Child = barFill;
                stack.Children.Add(barTrack);
            }

            subText = new TextBlock
            {
                Text = initialSub ?? "",
                FontSize = 10.5,
                Foreground = textMuted,
                Margin = new Thickness(0, (col == 1 || col == 2) ? 0 : 8, 0, 0)
            };
            stack.Children.Add(subText);

            card.Child = stack;
            Grid.SetColumn(card, col);
            return card;
        }

        private StackPanel MakeStatCell(int col, string label, string val, Brush textPrimary, Brush textMuted, out TextBlock valBlock)
        {
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = textMuted,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            valBlock = new TextBlock
            {
                Text = val,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sp.Children.Add(valBlock);
            Grid.SetColumn(sp, col);
            return sp;
        }

        private Border MakeResChip(int col, string label, Brush bg, Brush textPrimary, Brush textMuted, out TextBlock valBlock)
        {
            Border chip = new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(col == 0 ? 0 : 3, 0, col == 2 ? 0 : 3, 0)
            };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = textMuted,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            valBlock = new TextBlock
            {
                Text = "-- ms",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            sp.Children.Add(valBlock);
            chip.Child = sp;
            Grid.SetColumn(chip, col);
            return chip;
        }

        private TextBox AddLabeledInput(StackPanel parent, string label, string value, Brush inputBg, Brush border, Brush textPrimary, Brush textMuted)
        {
            Grid row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

            row.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = textMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });

            TextBox box = new TextBox
            {
                Text = value,
                Height = 28,
                FontSize = 12.5,
                Padding = new Thickness(8, 3, 8, 3),
                Background = inputBg,
                Foreground = textPrimary,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CaretBrush = textPrimary,
                HorizontalContentAlignment = HorizontalAlignment.Right
            };
            Grid.SetColumn(box, 1);
            row.Children.Add(box);
            parent.Children.Add(row);
            return box;
        }

        private Button MakePillButton(string text, string bgHex, Brush fg, double width, double height)
        {
            Button btn = new Button
            {
                Content = text,
                Height = height,
                Background = B(bgHex),
                Foreground = fg,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            if (!double.IsNaN(width))
                btn.Width = width;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            tpl.VisualTree = border;
            btn.Template = tpl;
            return btn;
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Text = "List Cleaner";
            if (_trayIconResource != null)
                _trayIcon.Icon = _trayIconResource;
            _trayIcon.Visible = true;

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            _trayOpenItem = new Forms.ToolStripMenuItem(Loc.T("tray_open"), null, delegate { RestoreFromTray(); });
            menu.Items.Add(_trayOpenItem);
            _trayToggleItem = new Forms.ToolStripMenuItem(Loc.T("tray_start"), null, delegate
            {
                if (_engine.IsActive) _engine.Stop();
                else _engine.Start();
            });
            menu.Items.Add(_trayToggleItem);
            _trayPurgeItem = new Forms.ToolStripMenuItem(Loc.T("tray_purge"), null, delegate { _engine.PurgeNow(); });
            menu.Items.Add(_trayPurgeItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            _trayExitItem = new Forms.ToolStripMenuItem(Loc.T("tray_exit"), null, delegate
            {
                _isClosingForReal = true;
                Close();
            });
            menu.Items.Add(_trayExitItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void LoadCachedIcons()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                _trayIconResource = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (_trayIconResource != null)
                {
                    _cachedLogoSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                        _trayIconResource.Handle,
                        System.Windows.Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    _cachedLogoSource.Freeze();
                }
            }
            catch { }
        }

        private void HideToTray(bool showBalloon)
        {
            WindowState = WindowState.Minimized;
            ShowInTaskbar = false;
            Hide();
            if (showBalloon && !_shownHiddenTip && _trayIcon != null)
            {
                _shownHiddenTip = true;
                _trayIcon.ShowBalloonTip(2500, "List Cleaner", Loc.T("tray_hidden_msg"), Forms.ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized)
                HideToTray(false);
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosingForReal)
            {
                e.Cancel = true;
                HideToTray(true);
                return;
            }

            if (_idleRefreshTimer != null) _idleRefreshTimer.Stop();
            if (_saveDebounceTimer != null) _saveDebounceTimer.Stop();
            if (_dirtyConfig)
            {
                _dirtyConfig = false;
                ConfigManager.Save(_config);
            }
            if (_hwndSource != null)
            {
                NativeMethods.UnregisterHotKey(_hwndSource.Handle, HOTKEY_ID);
                _hwndSource.RemoveHook(WndProc);
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_trayIconResource != null)
            {
                _trayIconResource.Dispose();
                _trayIconResource = null;
            }
            _engine.Dispose();
        }

        private void OnSnapshotUpdated(MemorySnapshot snap)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                UpdateUiFromSnapshot(snap);
            }));
        }

        private void OnActiveStateChanged(bool active)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                UpdateActiveButtons(active);
            }));
        }

        private void OnPurgeCompleted(int count, ulong totalFreedMB, DateTime when)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _statsPurgedText.Text = count.ToString();
                _statsFreedText.Text = string.Format("{0:N0} MB", totalFreedMB);
                _statsLastText.Text = when.ToString("HH:mm:ss");
            }));
        }

        private void UpdateActiveButtons(bool active)
        {
            _startBtn.IsEnabled = !active;
            _startBtn.Background = active ? B("#064E3B") : B("#10B981");
            _stopBtn.IsEnabled = active;
            _stopBtn.Background = active ? B("#F59E0B") : B("#475569");

            if (_trayToggleItem != null)
                _trayToggleItem.Text = active ? Loc.T("tray_stop") : Loc.T("tray_start");

            if (!active)
            {
                _statusPill.Background = B("#334155");
                _statusPillText.Text = Loc.T("status_idle");
            }
            else if (!string.IsNullOrEmpty(_engine.ActiveExcludedApp))
            {
                _statusPill.Background = B("#D97706");
                _statusPillText.Text = Loc.F("status_paused", _engine.ActiveExcludedApp);
            }
            else
            {
                _statusPill.Background = B("#059669");
                _statusPillText.Text = Loc.T("status_active");
            }
        }

        private void UpdateUiFromSnapshot(MemorySnapshot snap)
        {
            if (snap == null) return;
            _lastSnapshot = snap;

            _totalMemVal.Text = string.Format("{0:N0} MB", snap.TotalMemoryMB);
            _availMemVal.Text = string.Format("{0:N0} MB", snap.AvailableMemoryMB);
            _standbyVal.Text = string.Format("{0:N0} MB", snap.StandbyListMB);
            _freeMemVal.Text = string.Format("{0:N0} MB", snap.FreeMemoryMB);

            double availTrackWidth = (_availBarTrack != null && _availBarTrack.ActualWidth > 0) ? _availBarTrack.ActualWidth : 130.0;
            double availRatio = snap.TotalMemoryMB > 0 ? (double)snap.AvailableMemoryMB / snap.TotalMemoryMB : 0;
            if (availRatio > 1) availRatio = 1;
            _availBarFill.Width = Math.Max(0, availTrackWidth * availRatio);
            _availPctText.Text = Loc.F("kpi_free_pct", availRatio * 100.0);

            ulong listThresh = 1024;
            ulong.TryParse(_config.StandbyListValue, out listThresh);
            if (listThresh < 1) listThresh = 1;
            double standbyTrackWidth = (_standbyBarTrack != null && _standbyBarTrack.ActualWidth > 0) ? _standbyBarTrack.ActualWidth : 130.0;
            double standbyRatio = (double)snap.StandbyListMB / listThresh;
            if (standbyRatio > 1) standbyRatio = 1;
            _standbyBarFill.Width = Math.Max(0, standbyTrackWidth * standbyRatio);
            _standbyThreshText.Text = Loc.F("kpi_trig_gte", listThresh);

            ulong freeThresh = 8192;
            ulong.TryParse(_config.FreeMemoryValue, out freeThresh);
            _freeThreshText.Text = Loc.F("kpi_trig_lte", freeThresh);

            _curResText.Text = string.Format("{0:0.000} ms", snap.CurrentTimerMs);
            _minResText.Text = string.Format("{0:0.000} ms", snap.MinTimerMs);
            _maxResText.Text = string.Format("{0:0.000} ms", snap.MaxTimerMs);

            _statsPageFileText.Text = string.Format("{0:N0} / {1:N0} MB", snap.UsedPageFileMB, snap.TotalPageFileMB);

            if (_engine.IsActive)
            {
                if (!string.IsNullOrEmpty(snap.ExcludedAppRunning))
                {
                    _statusPill.Background = B("#D97706");
                    _statusPillText.Text = Loc.F("status_paused", snap.ExcludedAppRunning);
                }
                else
                {
                    _statusPill.Background = B("#059669");
                    _statusPillText.Text = Loc.T("status_active");
                }
            }
        }

        private void ScheduleConfigSave()
        {
            _dirtyConfig = true;
            if (_saveDebounceTimer != null)
            {
                _saveDebounceTimer.Stop();
                _saveDebounceTimer.Start();
            }
        }

        private void OnRuleChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressUiEvents) return;

            bool changed = false;
            ulong parsedVal;

            string sbText = (_standbyInput.Text ?? "").Trim();
            if (ulong.TryParse(sbText, out parsedVal) && parsedVal >= 1)
            {
                _config.StandbyListValue = sbText;
                changed = true;
            }

            string fmText = (_freeInput.Text ?? "").Trim();
            if (ulong.TryParse(fmText, out parsedVal))
            {
                _config.FreeMemoryValue = fmText;
                changed = true;
            }

            int pollVal;
            string prText = (_pollingInput.Text ?? "").Trim();
            if (int.TryParse(prText, out pollVal) && pollVal >= 100 && pollVal <= 60000)
            {
                _config.PollingRateSTR = prText;
                changed = true;
            }

            string wrText = (_wantedResInput.Text ?? "").Trim().Replace(',', '.');
            float wanted;
            if (float.TryParse(wrText, NumberStyles.Float, CultureInfo.InvariantCulture, out wanted))
            {
                if (wanted >= 0.1f && wanted <= 15.625f)
                {
                    _config.WantedResolution = wanted;
                    changed = true;
                }
            }

            if (changed)
            {
                ScheduleConfigSave();
                _engine.UpdateConfig(_config);
            }
        }

        private void OnOptionChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressUiEvents) return;
            _config.CustomTimer = _customTimerCheck.IsChecked == true;
            _config.StartMinimized = _startMinimizedCheck.IsChecked == true;
            ConfigManager.Save(_config);
            _engine.UpdateConfig(_config);
        }

        private void OnTaskSchedulerChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressUiEvents) return;
            bool enable = _taskSchedulerCheck.IsChecked == true;
            string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            bool ok = TaskSchedulerHelper.SetEnabled(enable, exePath);
            if (ok)
            {
                _taskSchedulerEnabled = enable;
            }
            else
            {
                _suppressUiEvents = true;
                _taskSchedulerCheck.IsChecked = !enable;
                _suppressUiEvents = false;
                MessageBox.Show(Loc.T("task_err_msg"), Loc.T("task_err_title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnHotkeyCheckChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressUiEvents) return;
            _config.HotkeyEnabled = _hotkeyCheck.IsChecked == true;
            ConfigManager.Save(_config);
            ApplyHotkeyRegistration(true);
        }

        private void OnHotkeyPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_capturingHotkey) return;
            e.Handled = true;

            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;
            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
                return;

            int mods = 0;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;
            if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) mods |= NativeMethods.MOD_WIN;

            bool isFunctionKey = (key >= Key.F1 && key <= Key.F24);
            if (mods == 0 && !isFunctionKey)
            {
                _hotkeyBox.Text = Loc.T("hotkey_mod_req");
                return;
            }

            _config.HotkeyModifiers = mods;
            _config.HotkeyVKey = KeyInterop.VirtualKeyFromKey(key);
            _hotkeyBox.Text = FormatHotkey(mods, _config.HotkeyVKey);
            _capturingHotkey = false;
            ConfigManager.Save(_config);
            ApplyHotkeyRegistration(true);
            Keyboard.ClearFocus();
        }

        private string FormatHotkey(int mods, int vkey)
        {
            string s = "";
            if ((mods & NativeMethods.MOD_CONTROL) != 0) s += "Ctrl + ";
            if ((mods & NativeMethods.MOD_ALT) != 0) s += "Alt + ";
            if ((mods & NativeMethods.MOD_SHIFT) != 0) s += "Shift + ";
            if ((mods & NativeMethods.MOD_WIN) != 0) s += "Win + ";
            Key k = KeyInterop.KeyFromVirtualKey(vkey);
            s += k.ToString();
            return s;
        }

        private void OnExclusionClick(object sender, RoutedEventArgs e)
        {
            ExclusionWindow win = new ExclusionWindow(_engine, _config.DarkMode);
            win.Owner = this;
            win.ShowDialog();
            int exclCount = _engine.GetExclusionsSnapshot().Count;
            _exclusionBtn.Content = Loc.F("btn_exclusion", exclCount);
        }

        private void OnLangToggle(object sender, RoutedEventArgs e)
        {
            string next = (Loc.Current == "tr") ? "en" : "tr";
            Loc.Current = next;
            _config.Language = next;
            ConfigManager.Save(_config);

            RefreshUiAfterRebuild();
        }

        private void OnPinToggle(object sender, RoutedEventArgs e)
        {
            _config.AlwaysOnTop = !_config.AlwaysOnTop;
            Topmost = _config.AlwaysOnTop;
            ConfigManager.Save(_config);
            _pinBtn.Content = _config.AlwaysOnTop ? Loc.T("pinned") : Loc.T("pin");
            _pinBtn.Background = _config.AlwaysOnTop ? B("#0EA5E9") : (_config.DarkMode ? B("#1E293B") : B("#E2E8F0"));
            _pinBtn.Foreground = _config.AlwaysOnTop ? Brushes.White : (_config.DarkMode ? B("#F1F5F9") : B("#0F172A"));
        }

        private void OnThemeToggle(object sender, RoutedEventArgs e)
        {
            _config.DarkMode = !_config.DarkMode;
            ConfigManager.Save(_config);

            RefreshUiAfterRebuild();
        }

        private void RefreshUiAfterRebuild()
        {
            _suppressUiEvents = true;
            BuildUi();
            _suppressUiEvents = false;

            if (_hwndSource != null)
                NativeMethods.SetWindowDarkTitleBar(_hwndSource.Handle, _config.DarkMode);

            if (_trayOpenItem != null) _trayOpenItem.Text = Loc.T("tray_open");
            if (_trayPurgeItem != null) _trayPurgeItem.Text = Loc.T("tray_purge");
            if (_trayExitItem != null) _trayExitItem.Text = Loc.T("tray_exit");

            UpdateUiFromSnapshot(_engine.TakeSnapshot());
            UpdateActiveButtons(_engine.IsActive);
            if (_engine.PurgeCount > 0 && _engine.LastPurgeTime.HasValue)
            {
                _statsPurgedText.Text = _engine.PurgeCount.ToString();
                _statsFreedText.Text = string.Format("{0:N0} MB", _engine.TotalPurgedMB);
                _statsLastText.Text = _engine.LastPurgeTime.Value.ToString("HH:mm:ss");
            }
        }
    }
}
