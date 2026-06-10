using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Timer = System.Windows.Forms.Timer;

namespace PcMonitorHost;

internal sealed class MainForm : Form
{
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Color WindowBack = Color.FromArgb(16, 18, 22);
    private static readonly Color PanelBack = Color.FromArgb(21, 24, 29);
    private static readonly Color SectionBack = Color.FromArgb(24, 27, 33);
    private static readonly Color CardBack = Color.FromArgb(18, 21, 27);
    private static readonly Color InputBack = Color.FromArgb(13, 15, 20);
    private static readonly Color InputBorder = Color.FromArgb(53, 60, 71);
    private static readonly Color ForeText = Color.FromArgb(231, 235, 240);
    private static readonly Color SecondaryText = Color.FromArgb(134, 145, 160);
    private static readonly Color AccentColor = Color.FromArgb(96, 165, 250);
    private static readonly Color AccentGreen = Color.FromArgb(52, 211, 153);
    private static readonly Color ErrorText = Color.FromArgb(248, 113, 113);
    private static readonly Color SuccessText = Color.FromArgb(52, 211, 153);

    private readonly Label _portLabel = new() { AutoSize = true };
    private readonly Label _baudLabel = new() { AutoSize = true };
    private readonly Label _intervalLabel = new() { AutoSize = true };

    private readonly ComboBox _portCombo = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120
    };

    private readonly NumericUpDown _baudInput = new()
    {
        Minimum = 9600,
        Maximum = 2_000_000,
        Increment = 9_600,
        Value = 115_200,
        Width = 110
    };

    private readonly NumericUpDown _intervalInput = new()
    {
        Minimum = 100,
        Maximum = 5_000,
        Increment = 25,
        Value = 250,
        Width = 100
    };

    private readonly Button _refreshPortsButton = new() { AutoSize = true };
    private readonly Button _connectButton = new() { AutoSize = true };
    private readonly Button _toggleLogButton = new() { AutoSize = true };

    private readonly Label _settingsLanguageLabel = new() { AutoSize = true };
    private readonly ComboBox _languageCombo = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120
    };

    private readonly Label _settingsDefaultComLabel = new() { AutoSize = true };
    private readonly ComboBox _defaultPortCombo = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120
    };

    private readonly CheckBox _startupCheck = new() { AutoSize = true };
    private readonly CheckBox _monitorSleepCheck = new() { AutoSize = true };
    private readonly CheckBox _autoReconnectCheck = new() { AutoSize = true };
    private readonly CheckBox _lowPowerCheck = new() { AutoSize = true };
    private readonly CheckBox _tempAlertCheck = new() { AutoSize = true };
    private readonly Label _idleSecondsLabel = new() { AutoSize = true };
    private readonly NumericUpDown _idleSecondsInput = new()
    {
        Minimum = 10,
        Maximum = 3600,
        Increment = 10,
        Value = 60,
        Width = 80
    };
    private readonly Label _lowPowerIntervalLabel = new() { AutoSize = true };
    private readonly NumericUpDown _lowPowerIntervalInput = new()
    {
        Minimum = 250,
        Maximum = 5000,
        Increment = 50,
        Value = 1000,
        Width = 90
    };

    private readonly Label _cpuAlertLabel = new() { AutoSize = true };
    private readonly NumericUpDown _cpuAlertInput = new()
    {
        Minimum = 50,
        Maximum = 120,
        Increment = 5,
        Value = 90,
        Width = 72
    };
    private readonly Label _gpuAlertLabel = new() { AutoSize = true };
    private readonly NumericUpDown _gpuAlertInput = new()
    {
        Minimum = 50,
        Maximum = 120,
        Increment = 5,
        Value = 90,
        Width = 72
    };

    private readonly Label _gpuTempPrefLabel = new() { AutoSize = true };
    private readonly ComboBox _gpuTempPrefCombo = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120
    };

    private readonly Label _cpuTempPrefLabel = new() { AutoSize = true };
    private readonly ComboBox _cpuTempPrefCombo = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120
    };
    private readonly Button _saveSettingsButton = new() { AutoSize = true };

    // Debug test buttons
    private readonly Button _testWakeButton = new() { AutoSize = true };
    private readonly Button _testOverloadButton = new() { AutoSize = true };
    private readonly Button _testTempAlertButton = new() { AutoSize = true };

    private readonly Label _connectionLabel = new() { AutoSize = true };
    private readonly Label _lastSendLabel = new() { AutoSize = true };
    private readonly StatusIndicator _statusIndicator = new() { Width = 130, Height = 24 };

    private readonly Label _lastSendTitleLabel = new() { AutoSize = true };
    private readonly Label _lastAckTitleLabel = new() { AutoSize = true };
    private readonly Label _lastAckLabel = new() { AutoSize = true };
    private readonly Label _sampleMsTitleLabel = new() { AutoSize = true };
    private readonly Label _sampleMsLabel = new() { AutoSize = true };

    private readonly TextBox _debugSensorsBox = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None
    };

    private readonly TextBox _debugPacketBox = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None
    };

    private readonly TextBox _logBox = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None
    };

    private SplitContainer? _contentSplit;
    private Panel? _workspaceContent;
    private Button? _activeWorkspaceButton;
    private readonly Button _debugTabButton = new();
    private readonly Button _settingsTabButton = new();
    private readonly Button _logTabButton = new();
    private WebView2? _webView;
    private bool _webReady;
    private Task<HardwareSample>? _sampleReadTask;

    private bool _logPanelVisible;

    private readonly Timer _sendTimer = new();
    private readonly Timer _reconnectTimer = new();
    private readonly SerialService _serialService = new();
    private readonly object _monitorLock = new();
    private HardwareMonitorService? _monitorService;
    private readonly TelemetrySmoother _smoother = new();

    private readonly NotifyIcon _trayIcon = new();
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly ToolStripMenuItem _trayOpenItem = new();
    private readonly ToolStripMenuItem _trayExitItem = new();

    private readonly AppSettings _settings;
    private readonly Icon _appIcon;
    private readonly bool _ownsAppIcon;

    private UiLanguage _language;
    private bool _languageComboUpdating;
    private bool _isExiting;
    private bool _trayHintShown;
    private bool _sendInProgress;
    private DateTime _sendStartedUtc = DateTime.MinValue;
    private DateTime _lastSendUtc = DateTime.MinValue;
    private DateTime _connectedUtc = DateTime.MinValue;
    private bool _sendHangLogged;
    private static readonly TimeSpan SendHangTimeout = TimeSpan.FromSeconds(8);
    private DisplayState _displayState = DisplayState.Unknown;
    private nint _powerSettingNotificationHandle = nint.Zero;
    private DateTime _lastAckUtc = DateTime.MinValue;
    private bool _ackSeen;
    private bool _manualDisconnect;
    private DateTime _lastAutoReconnectLogUtc = DateTime.MinValue;
    private DateTime _lastDebugUiUpdateUtc = DateTime.MinValue;
    private DateTime _lastSampleReadUtc = DateTime.MinValue;
    private long _lastSampleReadMs;
    private HardwareSample? _latestSample;
    private long _connectionGeneration;
    private DateTime _lastGpuDumpUtc = DateTime.MinValue;
    private string _cachedGpuSensorDump = string.Empty;
    private DateTime _lastWebDebugUpdateUtc = DateTime.MinValue;

    private readonly ToastNotification _toast = new();
    private DateTime _lastCpuAlertUtc = DateTime.MinValue;
    private DateTime _lastGpuAlertUtc = DateTime.MinValue;
    private static readonly TimeSpan TempAlertCooldown = TimeSpan.FromMinutes(2);

    private bool _sendOverloadAlert;
    private bool _sendTempAlert;
    private bool _pendingForceSleep;
    private bool _pendingForceWake;

    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_POWERSETTINGCHANGE = 0x8013;
    private const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;
    private static readonly Guid GuidSessionDisplayStatus = new("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5");
    private static readonly TimeSpan AckTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan AutoReconnectLogInterval = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan DebugUiUpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SensorPollInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan IdleSensorPollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan DebugGpuDumpInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan WebDebugUpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SerialWarmupDelay = TimeSpan.FromSeconds(2);
    private const int MaxLogCharacters = 60_000;
    private const int LogTrimTargetCharacters = 50_000;

    private HardwareMonitorService MonitorService
    {
        get
        {
            lock (_monitorLock)
            {
                ObjectDisposedException.ThrowIf(_isExiting, this);
                if (_monitorService is null)
                {
                    _monitorService = new HardwareMonitorService();
                    _monitorService.SetTempPreferences(_settings.CpuTempPreference, _settings.GpuTempPreference);
                }

                return _monitorService;
            }
        }
    }

    public MainForm()
    {
        _settings = AppSettingsStore.Load();
        _language = _settings.Language;
        (_appIcon, _ownsAppIcon) = CreateAppIcon();

        Text = "PC Monitor Host (ESP32)";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1120, 760);
        Size = new Size(1180, 820);
        Icon = _appIcon;

        BuildUi();
        ApplyDarkTheme();
        WireEvents();
        InitializeTray();
        ApplyLocalization();

        _sendTimer.Interval = (int)_intervalInput.Value;
        _reconnectTimer.Interval = 1500;
        FormClosing += OnFormClosing;

        ApplyLoadedSettings();
        RefreshPorts();
        SetDisconnectedStatus();

        if (!IsRunningAsAdministrator())
        {
            Log(T("log.tipAdmin"));
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterDisplayPowerNotification();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterDisplayPowerNotification();
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_POWERBROADCAST && m.WParam == (nint)PBT_POWERSETTINGCHANGE)
        {
            ProcessPowerBroadcast(m.LParam);
        }

        base.WndProc(ref m);
    }

    private void RegisterDisplayPowerNotification()
    {
        if (_powerSettingNotificationHandle != nint.Zero || !IsHandleCreated)
        {
            return;
        }

        _powerSettingNotificationHandle = RegisterPowerSettingNotification(
            Handle,
            GuidSessionDisplayStatus,
            DEVICE_NOTIFY_WINDOW_HANDLE);
    }

    private void UnregisterDisplayPowerNotification()
    {
        if (_powerSettingNotificationHandle == nint.Zero)
        {
            return;
        }

        UnregisterPowerSettingNotification(_powerSettingNotificationHandle);
        _powerSettingNotificationHandle = nint.Zero;
    }

    private void ProcessPowerBroadcast(nint lParam)
    {
        if (lParam == nint.Zero)
        {
            return;
        }

        POWERBROADCAST_SETTING setting = Marshal.PtrToStructure<POWERBROADCAST_SETTING>(lParam);
        if (setting.PowerSetting != GuidSessionDisplayStatus)
        {
            return;
        }

        nint dataPtr = nint.Add(lParam, Marshal.OffsetOf<POWERBROADCAST_SETTING>(nameof(POWERBROADCAST_SETTING.Data)).ToInt32());

        int stateValue;
        if (setting.DataLength >= sizeof(int))
        {
            stateValue = Marshal.ReadInt32(dataPtr);
        }
        else if (setting.DataLength >= sizeof(byte))
        {
            stateValue = Marshal.ReadByte(dataPtr);
        }
        else
        {
            return;
        }

        _displayState = stateValue switch
        {
            0 => DisplayState.Off,
            1 => DisplayState.On,
            2 => DisplayState.Dimmed,
            _ => DisplayState.Unknown
        };
    }

    private void WireEvents()
    {
        _refreshPortsButton.Click += (_, _) => RefreshPorts();
        _connectButton.Click += (_, _) => ToggleConnection();
        _toggleLogButton.Click += (_, _) => ToggleLogPanel();
        _intervalInput.ValueChanged += (_, _) => UpdateSendIntervalForIdle(force: true);
        _sendTimer.Tick += (_, _) => OnSendTimerTick();
        _reconnectTimer.Tick += (_, _) => TryAutoReconnect();
        _serialService.LineReceived += OnSerialLineReceived;

        _languageCombo.SelectedIndexChanged += (_, _) => OnLanguageSelectionChanged();
        _saveSettingsButton.Click += (_, _) => SaveSettings();

        _testWakeButton.Click += (_, _) => OnTestWakeClick();
        _testOverloadButton.Click += (_, _) => { _sendOverloadAlert = true; };
        _testTempAlertButton.Click += (_, _) => { _sendTempAlert = true; };

        Resize += OnFormResize;
    }

    private void InitializeTray()
    {
        _trayOpenItem.Click += (_, _) => RestoreFromTray();
        _trayExitItem.Click += (_, _) => ExitFromTray();

        _trayMenu.Items.Add(_trayOpenItem);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_trayExitItem);

        _trayIcon.Icon = _appIcon;
        _trayIcon.ContextMenuStrip = _trayMenu;
        _trayIcon.Visible = true;
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void ApplyLoadedSettings()
    {
        _startupCheck.Checked = _settings.StartWithWindows;
        _monitorSleepCheck.Checked = _settings.SleepWhenMonitorsOff;
        _autoReconnectCheck.Checked = _settings.AutoReconnect;
        _lowPowerCheck.Checked = _settings.LowPowerWhenIdle;
        _tempAlertCheck.Checked = _settings.TempAlertsEnabled;

        _idleSecondsInput.Value = Math.Clamp(_settings.IdleSeconds, (int)_idleSecondsInput.Minimum, (int)_idleSecondsInput.Maximum);
        _lowPowerIntervalInput.Value = Math.Clamp(_settings.LowPowerIntervalMs, (int)_lowPowerIntervalInput.Minimum, (int)_lowPowerIntervalInput.Maximum);
        _cpuAlertInput.Value = Math.Clamp(_settings.CpuTempAlertC, (int)_cpuAlertInput.Minimum, (int)_cpuAlertInput.Maximum);
        _gpuAlertInput.Value = Math.Clamp(_settings.GpuTempAlertC, (int)_gpuAlertInput.Minimum, (int)_gpuAlertInput.Maximum);

        try
        {
            bool startupEnabled = StartupManager.IsEnabled();
            _startupCheck.Checked = startupEnabled;
            _settings.StartWithWindows = startupEnabled;
        }
        catch
        {
        }

        PopulateLanguageCombo(_language);
        PopulateTempPreferenceCombos();
    }

    private void BuildUi()
    {
        BackColor = WindowBack;
        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = WindowBack
        };

        Controls.Add(_webView);
        Controls.Add(_toast);
        _toast.BringToFront();
        InitializeWebUi();
    }

    private async void InitializeWebUi()
    {
        if (_webView is null)
        {
            return;
        }

        try
        {
            string webRoot = FindWebRootPath();
            await _webView.EnsureCoreWebView2Async();
            if (_isExiting || IsDisposed || _webView.IsDisposed)
            {
                return;
            }

            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            _webView.CoreWebView2.NavigationCompleted += OnWebNavigationCompleted;
            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "pcmonitor.local",
                webRoot,
                CoreWebView2HostResourceAccessKind.Allow);
            _webView.CoreWebView2.Navigate("https://pcmonitor.local/index.html");
        }
        catch (Exception ex)
        {
            if (_isExiting || IsDisposed)
            {
                return;
            }

            var fallback = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = ErrorText,
                BackColor = WindowBack,
                Text = "WebView2 UI se nepodařilo spustit:\r\n" + ex.Message
            };
            Controls.Clear();
            Controls.Add(fallback);
        }
    }

    private void OnWebNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_isExiting || !e.IsSuccess)
        {
            return;
        }

        _webReady = true;
        PostWebState(includeLogs: true);
        if (_latestSample is not null)
        {
            PostWebTelemetry(_latestSample);
            PostWebDebug(_latestSample, force: true);
        }
    }

    private static string FindWebRootPath()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "wwwroot"),
            Path.Combine(Environment.CurrentDirectory, "PcMonitorHost", "wwwroot"),
            Path.Combine(Environment.CurrentDirectory, "wwwroot")
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "index.html")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("Nenalezena slozka wwwroot s HTML UI.");
    }

    private Control BuildConnectionBar()
    {
        var container = CreateSectionPanel(new Padding(18, 14, 18, 14));

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390));

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(CreateSectionTitle(T("group.link")));
        titleStack.Controls.Add(CreateSectionSubtitle(T("group.link.sub")));

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(10, 0, 10, 0)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
        fields.Controls.Add(CreateSettingsField(_portLabel, _portCombo), 0, 0);
        fields.Controls.Add(CreateSettingsField(_baudLabel, _baudInput), 1, 0);
        fields.Controls.Add(CreateSettingsField(_intervalLabel, _intervalInput), 2, 0);

        var buttonGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        buttonGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
        buttonGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
        buttonGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));

        StyleButton(_refreshPortsButton, false, 0, 36);
        StyleButton(_connectButton, true, 0, 36);
        StyleButton(_toggleLogButton, false, 0, 36);
        _refreshPortsButton.Dock = DockStyle.Fill;
        _connectButton.Dock = DockStyle.Fill;
        _toggleLogButton.Dock = DockStyle.Fill;
        _refreshPortsButton.Margin = new Padding(0, 22, 8, 18);
        _connectButton.Margin = new Padding(0, 22, 8, 18);
        _toggleLogButton.Margin = new Padding(0, 22, 0, 18);
        buttonGrid.Controls.Add(_refreshPortsButton, 0, 0);
        buttonGrid.Controls.Add(_connectButton, 1, 0);
        buttonGrid.Controls.Add(_toggleLogButton, 2, 0);

        layout.Controls.Add(titleStack, 0, 0);
        layout.Controls.Add(fields, 1, 0);
        layout.Controls.Add(buttonGrid, 2, 0);
        container.Controls.Add(layout);
        return container;
    }

    private Control BuildWorkspaceTabs()
    {
        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = WindowBack,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 12),
            Padding = new Padding(0)
        };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var tabBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = WindowBack,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _workspaceContent = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = WindowBack,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        Control debugPage = BuildDebugPanel();
        Control settingsPage = BuildSettingsPage();
        Control logPage = BuildLogPanel();

        PrepareWorkspaceTabButton(_debugTabButton, T("group.debug"));
        PrepareWorkspaceTabButton(_settingsTabButton, T("group.settings"));
        PrepareWorkspaceTabButton(_logTabButton, "LOG");

        _debugTabButton.Click += (_, _) => SelectWorkspacePage(debugPage, _debugTabButton);
        _settingsTabButton.Click += (_, _) => SelectWorkspacePage(settingsPage, _settingsTabButton);
        _logTabButton.Click += (_, _) => SelectWorkspacePage(logPage, _logTabButton);

        tabBar.Controls.Add(_debugTabButton);
        tabBar.Controls.Add(_settingsTabButton);
        tabBar.Controls.Add(_logTabButton);

        shell.Controls.Add(tabBar, 0, 0);
        shell.Controls.Add(_workspaceContent, 0, 1);

        SelectWorkspacePage(debugPage, _debugTabButton);
        return shell;
    }

    private static void PrepareWorkspaceTabButton(Button button, string text)
    {
        button.Text = text;
        button.Width = 118;
        button.Height = 34;
        button.Margin = new Padding(0, 0, 6, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        button.TextAlign = ContentAlignment.MiddleCenter;
    }

    private void SelectWorkspacePage(Control page, Button button)
    {
        if (_workspaceContent is null)
        {
            return;
        }

        _workspaceContent.SuspendLayout();
        _workspaceContent.Controls.Clear();
        page.Dock = DockStyle.Fill;
        _workspaceContent.Controls.Add(page);
        _workspaceContent.ResumeLayout();

        _activeWorkspaceButton = button;
        ApplyWorkspaceTabButtonState(_debugTabButton);
        ApplyWorkspaceTabButtonState(_settingsTabButton);
        ApplyWorkspaceTabButtonState(_logTabButton);
        _logPanelVisible = ReferenceEquals(button, _logTabButton);
        _toggleLogButton.BackColor = _logPanelVisible ? AccentColor : PanelBack;
        _toggleLogButton.ForeColor = _logPanelVisible ? Color.FromArgb(8, 12, 18) : ForeText;
        _toggleLogButton.FlatAppearance.BorderColor = _logPanelVisible ? AccentColor : InputBorder;

        if (ReferenceEquals(button, _debugTabButton) && _latestSample is not null)
        {
            _lastDebugUiUpdateUtc = DateTime.MinValue;
            UpdateDashboard(_latestSample);
        }
    }

    private void ApplyWorkspaceTabButtonState(Button button)
    {
        bool selected = ReferenceEquals(button, _activeWorkspaceButton);
        button.BackColor = selected ? AccentColor : PanelBack;
        button.ForeColor = selected ? Color.FromArgb(8, 12, 18) : ForeText;
        button.FlatAppearance.BorderColor = selected ? AccentColor : InputBorder;
        button.FlatAppearance.MouseOverBackColor = selected ? Color.FromArgb(75, 142, 220) : Color.FromArgb(35, 40, 49);
        button.FlatAppearance.MouseDownBackColor = selected ? Color.FromArgb(55, 118, 190) : Color.FromArgb(30, 35, 43);
    }

    private Control BuildAppHeader()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = WindowBack,
            Margin = new Padding(0, 0, 0, 12)
        };

        var title = new Label
        {
            AutoSize = true,
            Text = "PC Monitor Host",
            Font = new Font("Segoe UI", 16F, FontStyle.Bold),
            ForeColor = ForeText,
            Location = new Point(4, 2)
        };

        var subtitle = new Label
        {
            AutoSize = true,
            Text = "ESP32 telemetry bridge",
            Font = new Font("Segoe UI", 9F),
            ForeColor = SecondaryText,
            Location = new Point(6, 34)
        };

        panel.Controls.Add(title);
        panel.Controls.Add(subtitle);
        return panel;
    }

    private Control BuildMainWorkspace()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var leftRail = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 12, 0)
        };
        Control connection = BuildConnectionSection();
        connection.Dock = DockStyle.Top;
        connection.Height = 206;
        leftRail.Controls.Add(connection);

        var rightStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        rightStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
        rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        Control settings = BuildSettingsSection();
        settings.Margin = new Padding(0, 0, 0, 12);
        rightStack.Controls.Add(settings, 0, 0);
        rightStack.Controls.Add(BuildContentArea(), 0, 1);

        layout.Controls.Add(leftRail, 0, 0);
        layout.Controls.Add(rightStack, 1, 0);
        return layout;
    }

    private Control BuildTopPanel()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 12)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));

        Control connection = BuildConnectionSection();
        Control settings = BuildSettingsSection();
        connection.Margin = new Padding(0, 0, 10, 0);
        settings.Margin = new Padding(0);

        layout.Controls.Add(connection, 0, 0);
        layout.Controls.Add(settings, 1, 0);
        return layout;
    }

    private Control BuildConnectionSection()
    {
        var container = CreateSectionPanel(new Padding(18, 16, 18, 18));

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };

        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var title = CreateSectionTitle(T("group.link"));
        var subtitle = CreateSectionSubtitle(T("group.link.sub"));

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(title);
        titleStack.Controls.Add(subtitle);

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 8, 0, 0),
            Padding = new Padding(0)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        fields.Controls.Add(CreateSettingsField(_portLabel, _portCombo), 0, 0);
        fields.Controls.Add(CreateSettingsField(_baudLabel, _baudInput), 1, 0);
        fields.Controls.Add(CreateSettingsField(_intervalLabel, _intervalInput), 0, 1);

        var buttonGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 12, 0, 0),
            Padding = new Padding(0)
        };
        buttonGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
        buttonGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
        buttonGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));

        StyleButton(_refreshPortsButton, false, 0, 34);
        StyleButton(_connectButton, true, 0, 34);
        StyleButton(_toggleLogButton, false, 0, 34);
        _refreshPortsButton.Dock = DockStyle.Fill;
        _connectButton.Dock = DockStyle.Fill;
        _toggleLogButton.Dock = DockStyle.Fill;
        _refreshPortsButton.Margin = new Padding(0, 0, 8, 0);
        _connectButton.Margin = new Padding(0, 0, 8, 0);
        _toggleLogButton.Margin = new Padding(0);

        buttonGrid.Controls.Add(_refreshPortsButton, 0, 0);
        buttonGrid.Controls.Add(_connectButton, 1, 0);
        buttonGrid.Controls.Add(_toggleLogButton, 2, 0);

        layout.Controls.Add(titleStack, 0, 0);
        layout.Controls.Add(fields, 0, 1);
        layout.Controls.Add(buttonGrid, 0, 2);

        container.Controls.Add(layout);
        return container;
    }

    private Control BuildSettingsSection()
    {
        var container = CreateSectionPanel(new Padding(18, 14, 18, 14));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(CreateSectionTitle(T("group.settings")));
        titleStack.Controls.Add(CreateSectionSubtitle(T("group.settings.sub")));

        var comboGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 6, 0, 0)
        };
        for (int i = 0; i < 4; i++)
        {
            comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        }

        comboGrid.Controls.Add(CreateSettingsField(_settingsLanguageLabel, _languageCombo), 0, 0);
        comboGrid.Controls.Add(CreateSettingsField(_settingsDefaultComLabel, _defaultPortCombo), 1, 0);
        comboGrid.Controls.Add(CreateSettingsField(_cpuTempPrefLabel, _cpuTempPrefCombo), 2, 0);
        comboGrid.Controls.Add(CreateSettingsField(_gpuTempPrefLabel, _gpuTempPrefCombo), 3, 0);

        var lowerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 8, 0, 0),
            Padding = new Padding(0)
        };
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23f));
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        lowerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        lowerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var checksGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        for (int i = 0; i < 5; i++)
        {
            checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        }

        StyleCheckBox(_startupCheck);
        StyleCheckBox(_monitorSleepCheck);
        StyleCheckBox(_autoReconnectCheck);
        StyleCheckBox(_lowPowerCheck);
        StyleCheckBox(_tempAlertCheck);

        checksGrid.Controls.Add(_startupCheck, 0, 0);
        checksGrid.Controls.Add(_monitorSleepCheck, 1, 0);
        checksGrid.Controls.Add(_autoReconnectCheck, 2, 0);
        checksGrid.Controls.Add(_lowPowerCheck, 3, 0);
        checksGrid.Controls.Add(_tempAlertCheck, 4, 0);

        var bottomGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 0),
            Padding = new Padding(0)
        };
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

        var savePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        StyleButton(_saveSettingsButton, true, 0, 34);
        _saveSettingsButton.Dock = DockStyle.Top;
        _saveSettingsButton.Margin = new Padding(0);
        savePanel.Controls.Add(_saveSettingsButton);
        savePanel.Resize += (_, _) =>
        {
            _saveSettingsButton.Width = savePanel.ClientSize.Width;
            _saveSettingsButton.Location = new Point(0, 6);
        };
        _saveSettingsButton.Location = new Point(0, 6);

        bottomGrid.Controls.Add(CreateSettingsField(_idleSecondsLabel, _idleSecondsInput), 0, 0);
        bottomGrid.Controls.Add(CreateSettingsField(_lowPowerIntervalLabel, _lowPowerIntervalInput), 1, 0);
        bottomGrid.Controls.Add(CreateSettingsField(_cpuAlertLabel, _cpuAlertInput), 2, 0);
        bottomGrid.Controls.Add(CreateSettingsField(_gpuAlertLabel, _gpuAlertInput), 3, 0);
        bottomGrid.Controls.Add(savePanel, 4, 0);

        lowerGrid.Controls.Add(checksGrid, 0, 0);
        lowerGrid.SetColumnSpan(checksGrid, 5);
        lowerGrid.Controls.Add(bottomGrid, 0, 1);
        lowerGrid.SetColumnSpan(bottomGrid, 5);

        root.Controls.Add(titleStack, 0, 0);
        root.Controls.Add(comboGrid, 0, 1);
        root.Controls.Add(lowerGrid, 0, 2);

        container.Controls.Add(root);
        return container;
    }

    private Control BuildSettingsPage()
    {
        var container = CreateSectionPanel(new Padding(22, 18, 22, 20));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Color.Transparent
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(CreateSectionTitle(T("group.settings")));
        titleStack.Controls.Add(CreateSectionSubtitle(T("group.settings.sub")));

        var comboGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 6, 0, 0)
        };
        for (int i = 0; i < 4; i++)
        {
            comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        }
        comboGrid.Controls.Add(CreateSettingsField(_settingsLanguageLabel, _languageCombo), 0, 0);
        comboGrid.Controls.Add(CreateSettingsField(_settingsDefaultComLabel, _defaultPortCombo), 1, 0);
        comboGrid.Controls.Add(CreateSettingsField(_cpuTempPrefLabel, _cpuTempPrefCombo), 2, 0);
        comboGrid.Controls.Add(CreateSettingsField(_gpuTempPrefLabel, _gpuTempPrefCombo), 3, 0);

        var checksGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 8, 0, 0)
        };
        checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31f));
        checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
        checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31f));
        checksGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        checksGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        StyleCheckBox(_startupCheck);
        StyleCheckBox(_monitorSleepCheck);
        StyleCheckBox(_autoReconnectCheck);
        StyleCheckBox(_lowPowerCheck);
        StyleCheckBox(_tempAlertCheck);
        checksGrid.Controls.Add(_startupCheck, 0, 0);
        checksGrid.Controls.Add(_monitorSleepCheck, 1, 0);
        checksGrid.Controls.Add(_autoReconnectCheck, 2, 0);
        checksGrid.Controls.Add(_lowPowerCheck, 0, 1);
        checksGrid.Controls.Add(_tempAlertCheck, 1, 1);

        var numericGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 4, 0, 0)
        };
        for (int i = 0; i < 4; i++)
        {
            numericGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        }
        numericGrid.Controls.Add(CreateSettingsField(_idleSecondsLabel, _idleSecondsInput), 0, 0);
        numericGrid.Controls.Add(CreateSettingsField(_lowPowerIntervalLabel, _lowPowerIntervalInput), 1, 0);
        numericGrid.Controls.Add(CreateSettingsField(_cpuAlertLabel, _cpuAlertInput), 2, 0);
        numericGrid.Controls.Add(CreateSettingsField(_gpuAlertLabel, _gpuAlertInput), 3, 0);

        var saveRow = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        StyleButton(_saveSettingsButton, true, 180, 38);
        _saveSettingsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _saveSettingsButton.Margin = new Padding(0);
        saveRow.Controls.Add(_saveSettingsButton);
        saveRow.Resize += (_, _) =>
        {
            _saveSettingsButton.Location = new Point(Math.Max(0, saveRow.ClientSize.Width - _saveSettingsButton.Width), 10);
        };
        _saveSettingsButton.Location = new Point(0, 10);

        root.Controls.Add(titleStack, 0, 0);
        root.Controls.Add(comboGrid, 0, 1);
        root.Controls.Add(checksGrid, 0, 2);
        root.Controls.Add(numericGrid, 0, 3);
        root.Controls.Add(saveRow, 0, 4);

        container.Controls.Add(root);
        return container;
    }

    private Control BuildContentArea()
    {
        _contentSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 392,
            SplitterWidth = 6,
            Panel2Collapsed = true,
            BackColor = WindowBack,
            FixedPanel = FixedPanel.Panel2
        };

        _contentSplit.Panel1.BackColor = WindowBack;
        _contentSplit.Panel2.BackColor = WindowBack;

        _contentSplit.Panel1.Controls.Add(BuildDebugPanel());
        _contentSplit.Panel2.Controls.Add(BuildLogPanel());

        return _contentSplit;
    }

    private Control BuildDebugPanel()
    {
        var container = CreateSectionPanel(new Padding(18, 16, 18, 18));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Title + subtitle
        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(CreateSectionTitle(T("group.debug")));
        titleStack.Controls.Add(CreateSectionSubtitle(T("group.debug.sub")));

        // Buttons row — below title, left-aligned
        StyleButton(_testWakeButton, false, 160, 30);
        StyleButton(_testOverloadButton, false, 140, 30);
        StyleButton(_testTempAlertButton, false, 140, 30);
        _testWakeButton.Margin = new Padding(0, 8, 10, 0);
        _testOverloadButton.Margin = new Padding(0, 8, 10, 0);
        _testTempAlertButton.Margin = new Padding(0, 8, 0, 0);

        var debugBtnFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        debugBtnFlow.Controls.Add(_testWakeButton);
        debugBtnFlow.Controls.Add(_testOverloadButton);
        debugBtnFlow.Controls.Add(_testTempAlertButton);

        var header = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        header.Controls.Add(titleStack);
        header.Controls.Add(debugBtnFlow);

        // Two-column split: sensors left, last packet right
        var cols = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 12, 0, 0)
        };
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));

        var sensorsHost = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 8,
            BorderColor = InputBorder,
            BackColor = CardBack,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 0, 8, 0)
        };
        _debugSensorsBox.BackColor = CardBack;
        _debugSensorsBox.ForeColor = Color.FromArgb(218, 224, 232);
        _debugSensorsBox.Font = new Font("Consolas", 9F);
        _debugSensorsBox.Text = "-- waiting for data --";
        sensorsHost.Controls.Add(_debugSensorsBox);

        var packetHost = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 8,
            BorderColor = InputBorder,
            BackColor = CardBack,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0)
        };
        _debugPacketBox.BackColor = CardBack;
        _debugPacketBox.ForeColor = Color.FromArgb(180, 204, 235);
        _debugPacketBox.Font = new Font("Consolas", 9F);
        _debugPacketBox.Text = "-- no packet sent yet --";
        packetHost.Controls.Add(_debugPacketBox);

        cols.Controls.Add(sensorsHost, 0, 0);
        cols.Controls.Add(packetHost, 1, 0);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(cols, 0, 1);

        container.Controls.Add(root);
        return container;
    }

    private Control BuildLogPanel()
    {
        var container = CreateSectionPanel(new Padding(18, 14, 18, 18));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(CreateSectionTitle("LOG"));
        titleStack.Controls.Add(CreateSectionSubtitle("Connection events, ACKs and runtime diagnostics"));

        var clearLogBtn = new Button();
        StyleButton(clearLogBtn, false, 88, 34);
        clearLogBtn.Text = "Vymazat";
        clearLogBtn.Click += (_, _) => _logBox.Clear();

        var clearHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        clearHost.Controls.Add(clearLogBtn);
        clearHost.Resize += (_, _) =>
        {
            clearLogBtn.Location = new Point(Math.Max(0, clearHost.ClientSize.Width - clearLogBtn.Width), 4);
        };
        clearLogBtn.Location = new Point(0, 4);

        var logHost = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 8,
            BorderColor = InputBorder,
            BackColor = CardBack,
            Padding = new Padding(12)
        };

        _logBox.BackColor = CardBack;
        _logBox.ForeColor = Color.FromArgb(205, 212, 223);
        _logBox.Font = new Font("Consolas", 9F);
        logHost.Controls.Add(_logBox);

        header.Controls.Add(titleStack, 0, 0);
        header.Controls.Add(clearHost, 1, 0);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(logHost, 0, 1);

        container.Controls.Add(root);
        return container;
    }

    private Control BuildStatusBar()
    {
        var container = CreateSectionPanel(new Padding(18, 10, 18, 10));

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Color.Transparent
        };

        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

        var labelFont = new Font("Segoe UI", 8F, FontStyle.Regular);
        var valueFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);

        _statusIndicator.DotColor = ErrorText;
        _statusIndicator.Text = T("status.disconnected");

        _connectionLabel.Font = valueFont;
        _connectionLabel.ForeColor = ErrorText;
        _connectionLabel.Text = T("status.disconnected");
        _connectionLabel.Anchor = AnchorStyles.Left;

        _lastSendTitleLabel.Font = labelFont;
        _lastSendTitleLabel.ForeColor = SecondaryText;
        _lastSendLabel.Font = valueFont;
        _lastSendLabel.ForeColor = ForeText;

        _lastAckTitleLabel.Font = labelFont;
        _lastAckTitleLabel.ForeColor = SecondaryText;
        _lastAckLabel.Font = valueFont;
        _lastAckLabel.ForeColor = ForeText;

        _sampleMsTitleLabel.Font = labelFont;
        _sampleMsTitleLabel.ForeColor = SecondaryText;
        _sampleMsLabel.Font = valueFont;
        _sampleMsLabel.ForeColor = ForeText;

        var identityFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        identityFlow.Controls.Add(_statusIndicator);

        var connectionFlow = CreateStatusMetric(null, _connectionLabel);
        var sendFlow = CreateStatusMetric(_lastSendTitleLabel, _lastSendLabel);
        var ackFlow = CreateStatusMetric(_lastAckTitleLabel, _lastAckLabel);
        var sampleFlow = CreateStatusMetric(_sampleMsTitleLabel, _sampleMsLabel);

        table.Controls.Add(identityFlow, 0, 0);
        table.Controls.Add(connectionFlow, 1, 0);
        table.Controls.Add(sendFlow, 2, 0);
        table.Controls.Add(ackFlow, 3, 0);
        table.Controls.Add(sampleFlow, 4, 0);

        container.Controls.Add(table);
        return container;
    }

    private void RefreshPorts()
    {
        IReadOnlyList<string> ports = SerialService.GetPortNames();

        string? preferredCurrent = _portCombo.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(preferredCurrent))
        {
            preferredCurrent = _settings.DefaultComPort;
        }

        string? preferredDefault = _defaultPortCombo.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(preferredDefault))
        {
            preferredDefault = _settings.DefaultComPort;
        }

        PopulatePortCombo(_portCombo, ports, preferredCurrent, includePreferredIfMissing: false);
        PopulatePortCombo(_defaultPortCombo, ports, preferredDefault, includePreferredIfMissing: true);

        if (!_serialService.IsConnected &&
            !string.IsNullOrWhiteSpace(_settings.DefaultComPort) &&
            _portCombo.Items.Contains(_settings.DefaultComPort))
        {
            _portCombo.SelectedItem = _settings.DefaultComPort;
        }

        string listed = ports.Count == 0 ? T("misc.none") : string.Join(", ", ports);
        Log(F("log.portsRefreshed", listed));
        PostWebState();
    }

    private static void PopulatePortCombo(
        ComboBox combo,
        IReadOnlyList<string> ports,
        string? preferred,
        bool includePreferredIfMissing)
    {
        combo.BeginUpdate();
        try
        {
            combo.Items.Clear();
            foreach (string port in ports)
            {
                combo.Items.Add(port);
            }

            if (includePreferredIfMissing &&
                !string.IsNullOrWhiteSpace(preferred) &&
                !combo.Items.Contains(preferred))
            {
                combo.Items.Add(preferred);
            }
        }
        finally
        {
            combo.EndUpdate();
        }

        if (!string.IsNullOrWhiteSpace(preferred) && combo.Items.Contains(preferred))
        {
            combo.SelectedItem = preferred;
        }
        else if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
        else
        {
            combo.SelectedItem = null;
        }
    }

    private void ToggleConnection()
    {
        if (_serialService.IsConnected)
        {
            _manualDisconnect = true;
            Disconnect(T("log.manualDisconnect"), allowAutoReconnect: false);
            return;
        }

        if (_portCombo.SelectedItem is not string selectedPort || string.IsNullOrWhiteSpace(selectedPort))
        {
            MessageBox.Show(this, T("msg.selectCom"), T("msg.portRequiredTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            int baud = (int)_baudInput.Value;
            _serialService.Connect(selectedPort, baud);
            _smoother.Reset();
            _manualDisconnect = false;
            _ackSeen = false;
            _lastAckUtc = DateTime.MinValue;
            _lastSendUtc = DateTime.MinValue;
            _connectedUtc = DateTime.UtcNow;
            _connectionGeneration++;
            _sendHangLogged = false;
            UpdateAckLabel();
            _sendTimer.Start();
            _reconnectTimer.Stop();

            SetConnectedStatus(selectedPort, baud);
            Log(F("log.connected", selectedPort, baud));
        }
        catch (Exception ex)
        {
            SetDisconnectedStatus();
            Log(F("log.connectError", ex.Message));
            MessageBox.Show(this, ex.Message, T("msg.connectionFailed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ToggleLogPanel()
    {
        _logTabButton.PerformClick();
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(e.WebMessageAsJson);
            JsonElement message = document.RootElement.Clone();
            if (InvokeRequired)
            {
                BeginInvoke(() => HandleWebMessage(message));
            }
            else
            {
                HandleWebMessage(message);
            }
        }
        catch (Exception ex)
        {
            Log("Web UI message error: " + ex.Message);
        }
    }

    private void HandleWebMessage(JsonElement message)
    {
        string type = GetString(message, "type") ?? string.Empty;
        JsonElement data = message.TryGetProperty("data", out JsonElement payload)
            ? payload
            : default;

        switch (type)
        {
            case "ready":
            case "requestState":
                PostWebState(includeLogs: true);
                break;
            case "refreshPorts":
                RefreshPorts();
                break;
            case "connect":
                ApplyWebConnectionPayload(data);
                if (!_serialService.IsConnected)
                {
                    ToggleConnection();
                }
                break;
            case "disconnect":
                if (_serialService.IsConnected)
                {
                    ToggleConnection();
                }
                break;
            case "saveSettings":
                ApplyWebSettingsPayload(data);
                SaveSettings(showMessage: false);
                break;
            case "testWake":
                OnTestWakeClick();
                break;
            case "testOverload":
                _sendOverloadAlert = true;
                break;
            case "testTempAlert":
                _sendTempAlert = true;
                break;
            case "clearLog":
                _logBox.Clear();
                PostWebMessage("logs", new { lines = Array.Empty<string>() });
                break;
        }
    }

    private void ApplyWebConnectionPayload(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        SetComboSelection(_portCombo, GetString(data, "port"), includeIfMissing: false);
        SetNumericValue(_baudInput, GetInt(data, "baudRate", (int)_baudInput.Value));
        SetNumericValue(_intervalInput, GetInt(data, "intervalMs", (int)_intervalInput.Value));
        UpdateSendIntervalForIdle(force: true);
        PostWebState();
    }

    private void ApplyWebSettingsPayload(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (Enum.TryParse(GetString(data, "language"), ignoreCase: true, out UiLanguage language))
        {
            _language = language;
            ApplyLocalization();
        }

        SetComboSelection(_defaultPortCombo, GetString(data, "defaultComPort"), includeIfMissing: true);
        SetCheck(_startupCheck, data, "startWithWindows");
        SetCheck(_monitorSleepCheck, data, "sleepWhenMonitorsOff");
        SetCheck(_autoReconnectCheck, data, "autoReconnect");
        SetCheck(_lowPowerCheck, data, "lowPowerWhenIdle");
        SetCheck(_tempAlertCheck, data, "tempAlertsEnabled");
        SetNumericValue(_idleSecondsInput, GetInt(data, "idleSeconds", (int)_idleSecondsInput.Value));
        SetNumericValue(_lowPowerIntervalInput, GetInt(data, "lowPowerIntervalMs", (int)_lowPowerIntervalInput.Value));
        SetNumericValue(_cpuAlertInput, GetInt(data, "cpuTempAlertC", (int)_cpuAlertInput.Value));
        SetNumericValue(_gpuAlertInput, GetInt(data, "gpuTempAlertC", (int)_gpuAlertInput.Value));

        if (Enum.TryParse(GetString(data, "cpuTempPreference"), ignoreCase: true, out CpuTempPreference cpuPreference))
        {
            PopulateCpuTempCombo(cpuPreference);
        }

        if (Enum.TryParse(GetString(data, "gpuTempPreference"), ignoreCase: true, out GpuTempPreference gpuPreference))
        {
            PopulateGpuTempCombo(gpuPreference);
        }
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(propertyName, out JsonElement value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static int GetInt(JsonElement element, string propertyName, int fallback)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(propertyName, out JsonElement value))
        {
            return fallback;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out int number) => number,
            JsonValueKind.String when int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) => number,
            _ => fallback
        };
    }

    private static bool? GetBool(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(propertyName, out JsonElement value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out bool parsed) => parsed,
            _ => null
        };
    }

    private static void SetCheck(CheckBox checkBox, JsonElement data, string propertyName)
    {
        bool? value = GetBool(data, propertyName);
        if (value.HasValue)
        {
            checkBox.Checked = value.Value;
        }
    }

    private static void SetNumericValue(NumericUpDown input, int value)
    {
        input.Value = Math.Clamp(value, (int)input.Minimum, (int)input.Maximum);
    }

    private static void SetComboSelection(ComboBox combo, string? value, bool includeIfMissing)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!combo.Items.Contains(value) && includeIfMissing)
        {
            combo.Items.Add(value);
        }

        if (combo.Items.Contains(value))
        {
            combo.SelectedItem = value;
        }
    }

    private void PostWebState(bool includeLogs = false)
    {
        var payload = new
        {
            status = BuildWebStatusPayload(),
            settings = BuildWebSettingsPayload(),
            options = new
            {
                ports = GetComboStrings(_portCombo),
                defaultPorts = GetComboStrings(_defaultPortCombo),
                languages = GetLanguageOptions(),
                cpuTempPreferences = GetCpuTempOptions(),
                gpuTempPreferences = GetGpuTempOptions()
            },
            logs = includeLogs ? BuildLogLines() : null
        };

        PostWebMessage("state", payload);
    }

    private void PostWebStatus()
    {
        PostWebMessage("status", BuildWebStatusPayload());
    }

    private void PostWebTelemetry(HardwareSample sample)
    {
        using Process process = Process.GetCurrentProcess();
        var payload = new
        {
            status = BuildWebStatusPayload(),
            cpu = new
            {
                usage = sample.CpuUsagePercent,
                usageText = FormatPercent(sample.CpuUsagePercent),
                tempText = sample.CpuTempC < 0 ? T("status.na") : FormatTemp(sample.CpuTempC),
                coreText = $"{sample.CpuPhysicalCores} / {sample.CpuLogicalThreads}"
            },
            gpu = new
            {
                usage = sample.GpuUsagePercent,
                usageText = FormatPercent(sample.GpuUsagePercent),
                tempText = sample.GpuTempC < 0 ? T("status.na") : FormatTemp(sample.GpuTempC),
                vramText = sample.GpuMemoryUsedGb < 0
                    ? T("status.na")
                    : $"{FormatGb(sample.GpuMemoryUsedGb)} / {(sample.GpuMemoryTotalGb < 0 ? "?" : FormatGb(sample.GpuMemoryTotalGb))}"
            },
            memory = new
            {
                ramUsage = sample.RamUsagePercent,
                ramUsageText = FormatPercent(sample.RamUsagePercent),
                ramText = $"{FormatGb(sample.RamUsedGb)} / {FormatGb(sample.RamTotalGb)}",
                virtualText = $"{FormatGb(sample.VirtualMemoryUsedGb)} / {FormatGb(sample.VirtualMemoryTotalGb)}"
            },
            power = new { text = sample.TotalPowerW < 0 ? T("status.na") : FormatW(sample.TotalPowerW) },
            network = new { downText = FormatMBps(sample.NetDownloadMBps), upText = FormatMBps(sample.NetUploadMBps) },
            app = new
            {
                workingSetText = $"{process.WorkingSet64 / 1024 / 1024} MB",
                privateText = $"{process.PrivateMemorySize64 / 1024 / 1024} MB",
                sampleText = $"{_lastSampleReadMs} ms"
            },
            disks = sample.DiskUsages.Select(d => new { label = d.Label, usage = d.UsagePercent }).ToArray(),
        };

        PostWebMessage("telemetry", payload);
    }

    private void PostWebDebug(HardwareSample sample, bool force = false)
    {
        DateTime now = DateTime.UtcNow;
        if (!force && now - _lastWebDebugUpdateUtc < WebDebugUpdateInterval)
        {
            return;
        }

        _lastWebDebugUpdateUtc = now;
        PostWebMessage("debug", new
        {
            debugText = BuildWebDebugText(sample),
            packetText = string.IsNullOrEmpty(_lastPacketSent)
                ? "-- no packet sent yet --"
                : _lastPacketSent.Replace(";", ";\r\n  ")
        });
    }

    private void PostWebMessage(string type, object data)
    {
        if (!_webReady || _webView?.CoreWebView2 is null || _isExiting)
        {
            return;
        }

        try
        {
            string json = JsonSerializer.Serialize(new { type, data }, WebJsonOptions);
            _webView.CoreWebView2.PostWebMessageAsJson(json);
        }
        catch
        {
        }
    }

    private object BuildWebStatusPayload()
    {
        return new
        {
            connected = _serialService.IsConnected,
            text = _connectionLabel.Text,
            shortText = _statusIndicator.Text,
            selectedPort = _portCombo.SelectedItem as string ?? string.Empty,
            baudRate = (int)_baudInput.Value,
            intervalMs = (int)_intervalInput.Value,
            lastSend = _lastSendLabel.Text,
            lastAck = _lastAckLabel.Text,
            sampleMs = _sampleMsLabel.Text,
            isAdmin = IsRunningAsAdministrator()
        };
    }

    private object BuildWebSettingsPayload()
    {
        return new
        {
            language = _language.ToString(),
            defaultComPort = _defaultPortCombo.SelectedItem as string ?? _settings.DefaultComPort,
            startWithWindows = _startupCheck.Checked,
            sleepWhenMonitorsOff = _monitorSleepCheck.Checked,
            autoReconnect = _autoReconnectCheck.Checked,
            lowPowerWhenIdle = _lowPowerCheck.Checked,
            tempAlertsEnabled = _tempAlertCheck.Checked,
            idleSeconds = (int)_idleSecondsInput.Value,
            lowPowerIntervalMs = (int)_lowPowerIntervalInput.Value,
            cpuTempAlertC = (int)_cpuAlertInput.Value,
            gpuTempAlertC = (int)_gpuAlertInput.Value,
            cpuTempPreference = GetSelectedCpuTempPreference().ToString(),
            gpuTempPreference = GetSelectedGpuTempPreference().ToString()
        };
    }

    private static string[] GetComboStrings(ComboBox combo)
    {
        return combo.Items
            .Cast<object>()
            .Select(item => item.ToString() ?? string.Empty)
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToArray();
    }

    private object[] GetLanguageOptions()
    {
        return _languageCombo.Items.Cast<object>()
            .OfType<LanguageOption>()
            .Select(option => new { value = option.Language.ToString(), label = option.Label })
            .Cast<object>()
            .ToArray();
    }

    private object[] GetCpuTempOptions()
    {
        return _cpuTempPrefCombo.Items.Cast<object>()
            .OfType<CpuTempOption>()
            .Select(option => new { value = option.Preference.ToString(), label = option.Label })
            .Cast<object>()
            .ToArray();
    }

    private object[] GetGpuTempOptions()
    {
        return _gpuTempPrefCombo.Items.Cast<object>()
            .OfType<GpuTempOption>()
            .Select(option => new { value = option.Preference.ToString(), label = option.Label })
            .Cast<object>()
            .ToArray();
    }

    private string[] BuildLogLines()
    {
        return _logBox.Text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .TakeLast(220)
            .ToArray();
    }

    private string BuildWebDebugText(HardwareSample sample)
    {
        DateTime now = DateTime.UtcNow;
        if (string.IsNullOrEmpty(_cachedGpuSensorDump) || now - _lastGpuDumpUtc >= DebugGpuDumpInterval)
        {
            _cachedGpuSensorDump = MonitorService.GetGpuSensorDump() + MonitorService.GetGpu3dPdhDebugLine() + Environment.NewLine;
            _lastGpuDumpUtc = now;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"CPU        {FormatPercent(sample.CpuUsagePercent),8}   {FormatTemp(sample.CpuTempC),8}");
        sb.AppendLine($"Jadra      {sample.CpuPhysicalCores,8} / {sample.CpuLogicalThreads}");
        sb.AppendLine($"GPU        {FormatPercent(sample.GpuUsagePercent),8}   {FormatTemp(sample.GpuTempC),8}");
        sb.AppendLine($"VRAM       {FormatGb(sample.GpuMemoryUsedGb),8} / {FormatGb(sample.GpuMemoryTotalGb)}");
        sb.AppendLine($"RAM        {FormatGb(sample.RamUsedGb),8} / {FormatGb(sample.RamTotalGb)}");
        sb.AppendLine($"Pagefile   {FormatGb(sample.VirtualMemoryUsedGb),8} / {FormatGb(sample.VirtualMemoryTotalGb)}");
        sb.AppendLine($"Power      {(sample.TotalPowerW < 0 ? T("status.na") : FormatW(sample.TotalPowerW)),8}");
        sb.AppendLine($"Sit        {FormatMBps(sample.NetDownloadMBps),8} down / {FormatMBps(sample.NetUploadMBps)} up");
        sb.AppendLine();
        sb.AppendLine("DISKY");
        if (sample.DiskUsages.Count == 0)
        {
            sb.AppendLine("  " + T("dbg.noDisks"));
        }
        else
        {
            foreach (DiskUsageSample disk in sample.DiskUsages)
            {
                sb.AppendLine($"  {disk.Label,-8} {disk.UsagePercent,5:0.0}%");
            }
        }
        sb.AppendLine();
        sb.AppendLine(_cachedGpuSensorDump.TrimEnd());
        return sb.ToString();
    }

    private async void RefreshSampleIfDue()
    {
        if (!_serialService.IsConnected || _sendInProgress)
        {
            return;
        }

        if (_connectedUtc != DateTime.MinValue &&
            DateTime.UtcNow - _connectedUtc < SerialWarmupDelay)
        {
            return;
        }

        DateTime now = DateTime.UtcNow;
        TimeSpan pollInterval = GetSensorPollInterval();
        if (_latestSample is not null && now - _lastSampleReadUtc < pollInterval)
        {
            return;
        }

        _sendInProgress = true;
        _sendStartedUtc = now;
        bool hadCachedSample = _latestSample is not null;
        long generation = _connectionGeneration;
        try
        {
            var sw = Stopwatch.StartNew();
            Task<HardwareSample> readTask = Task.Run(() => MonitorService.ReadSample());
            _sampleReadTask = readTask;
            HardwareSample rawSample = await readTask;
            sw.Stop();
            if (_isExiting ||
                generation != _connectionGeneration ||
                !_serialService.IsConnected)
            {
                return;
            }

            HardwareSample sample = _smoother.Apply(rawSample);
            _latestSample = sample;
            _lastSampleReadUtc = DateTime.UtcNow;
            _lastSampleReadMs = sw.ElapsedMilliseconds;
            _sendHangLogged = false;
            _sampleMsLabel.Text = $"{_lastSampleReadMs} ms";
            CheckTempAlerts(sample);

            if (_serialService.IsConnected && !hadCachedSample)
            {
                SendLatestSample();
            }
        }
        catch (Exception ex)
        {
            if (!_isExiting)
            {
                Disconnect(F("log.runtimeError", ex.Message));
            }
        }
        finally
        {
            _sampleReadTask = null;
            _sendInProgress = false;
        }
    }

    private TimeSpan GetSensorPollInterval()
    {
        if (_settings.LowPowerWhenIdle && UserIdleDetector.IsIdleForSeconds(_settings.IdleSeconds))
        {
            return IdleSensorPollInterval;
        }

        return SensorPollInterval;
    }

    private void SendLatestSample()
    {
        if (!_serialService.IsConnected || _isExiting || _latestSample is null)
        {
            return;
        }

        if (_connectedUtc != DateTime.MinValue &&
            DateTime.UtcNow - _connectedUtc < SerialWarmupDelay)
        {
            return;
        }

        try
        {
            bool displaySleepRequested = _settings.SleepWhenMonitorsOff && _displayState == DisplayState.Off;
            if (_pendingForceSleep) { displaySleepRequested = true; _pendingForceSleep = false; }
            else if (_pendingForceWake) { displaySleepRequested = false; _pendingForceWake = false; }

            bool overloadAlert = _sendOverloadAlert;
            _sendOverloadAlert = false;
            bool tempAlert = _sendTempAlert;
            _sendTempAlert = false;

            string packet = SerialPacketFormatter.BuildDataPacket(_latestSample, displaySleepRequested, overloadAlert, tempAlert);
            _lastPacketSent = packet;

            _serialService.SendLine(packet);
            _lastSendUtc = DateTime.UtcNow;
            _lastSendLabel.Text = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            UpdateDashboard(_latestSample);
            PostWebTelemetry(_latestSample);
            PostWebDebug(_latestSample);
        }
        catch (Exception ex)
        {
            if (!_isExiting)
            {
                Disconnect(F("log.runtimeError", ex.Message));
            }
        }
    }

    private string _lastPacketSent = "";

    private void UpdateDashboard(HardwareSample sample)
    {
        if (!ReferenceEquals(_activeWorkspaceButton, _debugTabButton))
        {
            return;
        }

        DateTime now = DateTime.UtcNow;
        if (now - _lastDebugUiUpdateUtc < DebugUiUpdateInterval)
        {
            return;
        }

        _lastDebugUiUpdateUtc = now;

        // Build sensor summary for left pane
        var sb = new StringBuilder();
        sb.AppendLine($"── {T("dbg.cpu")} ─────────────────────────");
        sb.AppendLine($"  {T("dbg.load"),-10} {FormatPercent(sample.CpuUsagePercent),8}");
        sb.AppendLine($"  {T("dbg.temp"),-10} {(sample.CpuTempC < 0 ? T("status.na") : FormatTemp(sample.CpuTempC)),8}");
        sb.AppendLine($"  {T("dbg.cores"),-10} {sample.CpuPhysicalCores,8}  ({sample.CpuLogicalThreads} {T("dbg.threads")})");
        sb.AppendLine();
        sb.AppendLine($"── {T("dbg.gpu")} ─────────────────────────");
        sb.AppendLine($"  {T("dbg.load"),-10} {FormatPercent(sample.GpuUsagePercent),8}");
        sb.AppendLine($"  {T("dbg.temp"),-10} {(sample.GpuTempC < 0 ? T("status.na") : FormatTemp(sample.GpuTempC)),8}");
        sb.AppendLine($"  {T("dbg.vramUsed"),-10} {(sample.GpuMemoryUsedGb < 0 ? T("status.na") : FormatGb(sample.GpuMemoryUsedGb)),8}  / {(sample.GpuMemoryTotalGb < 0 ? "?" : FormatGb(sample.GpuMemoryTotalGb))}");
        sb.AppendLine($"  {T("dbg.vramPct"),-10} {FormatPercent(sample.GpuMemoryUsagePercent),8}");
        sb.AppendLine();
        sb.AppendLine($"── {T("dbg.gpuRaw")} ─────────────");
        if (string.IsNullOrEmpty(_cachedGpuSensorDump) || now - _lastGpuDumpUtc >= DebugGpuDumpInterval)
        {
            _cachedGpuSensorDump = MonitorService.GetGpuSensorDump() + MonitorService.GetGpu3dPdhDebugLine() + Environment.NewLine;
            _lastGpuDumpUtc = now;
        }
        sb.Append(_cachedGpuSensorDump);
        sb.AppendLine();
        sb.AppendLine($"── {T("dbg.memory")} ──────────────────────");
        sb.AppendLine($"  {T("dbg.ramUsed"),-10} {FormatGb(sample.RamUsedGb),8}  / {FormatGb(sample.RamTotalGb)}");
        sb.AppendLine($"  {T("dbg.ramPct"),-10} {FormatPercent(sample.RamUsagePercent),8}");
        sb.AppendLine($"  {T("dbg.virtual"),-10} {FormatGb(sample.VirtualMemoryUsedGb),8}  / {FormatGb(sample.VirtualMemoryTotalGb)}");
        sb.AppendLine($"  {T("dbg.virtualPct"),-10} {FormatPercent(sample.VirtualMemoryUsagePercent),8}");
        sb.AppendLine();
        using (Process process = Process.GetCurrentProcess())
        {
            sb.AppendLine("── APP ─────────────────────────");
            sb.AppendLine($"  Sample       {_lastSampleReadMs,6} ms");
            sb.AppendLine($"  RAM WS       {process.WorkingSet64 / 1024 / 1024,6} MB");
            sb.AppendLine($"  RAM private  {process.PrivateMemorySize64 / 1024 / 1024,6} MB");
            sb.AppendLine();
        }
        sb.AppendLine($"── {T("dbg.power")} ───────────────────────");
        sb.AppendLine($"  {T("dbg.total"),-10} {(sample.TotalPowerW < 0 ? T("status.na") : FormatW(sample.TotalPowerW)),8}");
        sb.AppendLine();
        sb.AppendLine($"── {T("dbg.network")} ─────────────────────");
        sb.AppendLine($"  {T("dbg.down"),-10} {sample.NetDownloadMBps,7:0.00} MB/s");
        sb.AppendLine($"  {T("dbg.up"),-10} {sample.NetUploadMBps,7:0.00} MB/s");
        sb.AppendLine();
        sb.AppendLine($"── {T("dbg.disks")} ───────────────────────");
        if (sample.DiskUsages.Count == 0)
        {
            sb.AppendLine($"  ({T("dbg.noDisks")})");
        }
        else
        {
            foreach (var d in sample.DiskUsages)
            {
                sb.AppendLine($"  {d.Label,-6}  {d.UsagePercent,5:0.0}%");
            }
        }

        int sensorsLine = SendMessageInt(_debugSensorsBox.Handle, 0x00CE, 0, 0); // EM_GETFIRSTVISIBLELINE
        _debugSensorsBox.Text = sb.ToString();
        if (sensorsLine > 0)
        {
            SendMessageInt(_debugSensorsBox.Handle, 0x00B6, 0, sensorsLine); // EM_LINESCROLL
        }

        // Last packet (right pane) is updated by SendSample
        if (!string.IsNullOrEmpty(_lastPacketSent))
        {
            int packetLine = SendMessageInt(_debugPacketBox.Handle, 0x00CE, 0, 0);
            _debugPacketBox.Text = _lastPacketSent.Replace(";", ";\r\n  ");
            if (packetLine > 0)
            {
                SendMessageInt(_debugPacketBox.Handle, 0x00B6, 0, packetLine);
            }
        }
    }

    private void CheckTempAlerts(HardwareSample sample)
    {
        if (!_settings.TempAlertsEnabled)
            return;

        DateTime now = DateTime.UtcNow;

        if (sample.CpuTempC >= _settings.CpuTempAlertC &&
            now - _lastCpuAlertUtc >= TempAlertCooldown)
        {
            _lastCpuAlertUtc = now;
            _sendTempAlert = true;
            _toast.BackColor = Color.FromArgb(80, 20, 20);
            _toast.Show(F("alert.cpuTemp", sample.CpuTempC, _settings.CpuTempAlertC), durationMs: 5000);
        }
        else if (sample.GpuTempC >= _settings.GpuTempAlertC &&
                 now - _lastGpuAlertUtc >= TempAlertCooldown)
        {
            _lastGpuAlertUtc = now;
            _sendTempAlert = true;
            _toast.BackColor = Color.FromArgb(80, 30, 0);
            _toast.Show(F("alert.gpuTemp", sample.GpuTempC, _settings.GpuTempAlertC), durationMs: 5000);
        }
    }

    private async void OnTestWakeClick()
    {
        if (!_serialService.IsConnected)
        {
            return;
        }

        _pendingForceSleep = true;
        await Task.Delay(1800);
        if (_serialService.IsConnected)
        {
            _pendingForceWake = true;
        }
    }

    private void OnSendTimerTick()
    {
        // Watchdog: if a previous send has been in-flight too long, disconnect but
        // keep the in-progress guard intact until the original task exits.
        if (_sendInProgress && DateTime.UtcNow - _sendStartedUtc > SendHangTimeout)
        {
            if (!_sendHangLogged)
            {
                _sendHangLogged = true;
                Disconnect("[watchdog] ReadSample took too long, reconnecting.", allowAutoReconnect: _settings.AutoReconnect);
            }
            return;
        }

        UpdateSendIntervalForIdle(force: false);
        CheckAckTimeout();
        RefreshSampleIfDue();
        SendLatestSample();
    }

    private void UpdateSendIntervalForIdle(bool force)
    {
        int baseInterval = (int)_intervalInput.Value;
        int targetInterval = baseInterval;

        if (_settings.LowPowerWhenIdle)
        {
            bool idle = UserIdleDetector.IsIdleForSeconds(_settings.IdleSeconds);
            if (idle)
            {
                targetInterval = _settings.LowPowerIntervalMs;
            }
        }

        if (force || _sendTimer.Interval != targetInterval)
        {
            _sendTimer.Interval = targetInterval;
        }
    }

    private void OnSerialLineReceived(string line)
    {
        if (!string.Equals(line, "ACK", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_isExiting || IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(() =>
            {
                if (_isExiting || IsDisposed)
                {
                    return;
                }

                _ackSeen = true;
                _lastAckUtc = DateTime.UtcNow;
                UpdateAckLabel();
            });
        }
        catch (InvalidOperationException)
        {
            // The form handle was destroyed between the guard and BeginInvoke.
        }
    }

    private void UpdateAckLabel()
    {
        _lastAckLabel.Text = _ackSeen
            ? DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
            : T("status.never");
        PostWebStatus();
    }

    private void CheckAckTimeout()
    {
        if (!_serialService.IsConnected)
        {
            return;
        }

        if (_connectedUtc != DateTime.MinValue &&
            DateTime.UtcNow - _connectedUtc < SerialWarmupDelay + AckTimeout)
        {
            return;
        }

        DateTime referenceUtc = _ackSeen ? _lastAckUtc : _lastSendUtc;
        if (referenceUtc == DateTime.MinValue)
        {
            return;
        }

        if (DateTime.UtcNow - referenceUtc > AckTimeout)
        {
            Disconnect(T("log.ackTimeout"), allowAutoReconnect: _settings.AutoReconnect);
        }
    }

    private void TryAutoReconnect()
    {
        if (_isExiting || _manualDisconnect || _serialService.IsConnected || !_settings.AutoReconnect)
        {
            return;
        }

        string? port = _portCombo.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(port))
        {
            port = _settings.DefaultComPort;
        }

        if (string.IsNullOrWhiteSpace(port))
        {
            return;
        }

        try
        {
            int baud = (int)_baudInput.Value;
            _serialService.Connect(port, baud);
            _smoother.Reset();
            _ackSeen = false;
            _lastAckUtc = DateTime.MinValue;
            _lastSendUtc = DateTime.MinValue;
            _connectedUtc = DateTime.UtcNow;
            _sendHangLogged = false;
            UpdateAckLabel();
            _sendTimer.Start();
            SetConnectedStatus(port, baud);
            Log(F("log.autoReconnect", port, baud));
            _reconnectTimer.Stop();
        }
        catch (Exception ex)
        {
            if (DateTime.UtcNow - _lastAutoReconnectLogUtc > AutoReconnectLogInterval)
            {
                Log(F("log.autoReconnectError", ex.Message));
                _lastAutoReconnectLogUtc = DateTime.UtcNow;
            }
        }
    }

    private void SaveSettings(bool showMessage = true)
    {
        _settings.Language = _language;
        _settings.StartWithWindows = _startupCheck.Checked;
        _settings.SleepWhenMonitorsOff = _monitorSleepCheck.Checked;
        _settings.AutoReconnect = _autoReconnectCheck.Checked;
        _settings.LowPowerWhenIdle = _lowPowerCheck.Checked;
        _settings.IdleSeconds = (int)_idleSecondsInput.Value;
        _settings.LowPowerIntervalMs = (int)_lowPowerIntervalInput.Value;
        _settings.TempAlertsEnabled = _tempAlertCheck.Checked;
        _settings.CpuTempAlertC = (int)_cpuAlertInput.Value;
        _settings.GpuTempAlertC = (int)_gpuAlertInput.Value;
        _settings.CpuTempPreference = GetSelectedCpuTempPreference();
        _settings.GpuTempPreference = GetSelectedGpuTempPreference();
        _settings.DefaultComPort = (_defaultPortCombo.SelectedItem as string ?? string.Empty).Trim();

        try
        {
            StartupManager.SetEnabled(_settings.StartWithWindows);
        }
        catch (Exception ex)
        {
            Log(F("log.startupSetError", ex.Message));
        }

        AppSettingsStore.Save(_settings);
        _monitorService?.SetTempPreferences(_settings.CpuTempPreference, _settings.GpuTempPreference);
        UpdateSendIntervalForIdle(force: true);
        if (!_settings.AutoReconnect)
        {
            _reconnectTimer.Stop();
        }

        if (!_serialService.IsConnected &&
            !string.IsNullOrWhiteSpace(_settings.DefaultComPort) &&
            _portCombo.Items.Contains(_settings.DefaultComPort))
        {
            _portCombo.SelectedItem = _settings.DefaultComPort;
        }

        Log(T("log.settingsSaved"));
        PostWebState();
        if (showMessage)
        {
            MessageBox.Show(this, T("msg.settingsSaved"), T("msg.settingsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void OnLanguageSelectionChanged()
    {
        if (_languageComboUpdating)
        {
            return;
        }

        if (_languageCombo.SelectedItem is not LanguageOption selected)
        {
            return;
        }

        _language = selected.Language;
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        Text = T("app.title");

        _portLabel.Text = T("label.com");
        _baudLabel.Text = T("label.baud");
        _intervalLabel.Text = T("label.interval");

        _refreshPortsButton.Text = T("button.refresh");
        _connectButton.Text = _serialService.IsConnected ? T("button.disconnect") : T("button.connect");
        _toggleLogButton.Text = T("button.toggleLog");

        _settingsLanguageLabel.Text = T("settings.language");
        _settingsDefaultComLabel.Text = T("settings.defaultCom");
        _startupCheck.Text = T("settings.startWithWindows");
        _monitorSleepCheck.Text = T("settings.sleepWhenMonitorsOff");
        _autoReconnectCheck.Text = T("settings.autoReconnect");
        _lowPowerCheck.Text = T("settings.lowPowerWhenIdle");
        _tempAlertCheck.Text = T("settings.tempAlerts");
        _idleSecondsLabel.Text = T("settings.idleSeconds");
        _lowPowerIntervalLabel.Text = T("settings.lowPowerInterval");
        _cpuAlertLabel.Text = T("settings.cpuTempAlert");
        _gpuAlertLabel.Text = T("settings.gpuTempAlert");
        _cpuTempPrefLabel.Text = T("settings.cpuTempPref");
        _gpuTempPrefLabel.Text = T("settings.gpuTempPref");
        _saveSettingsButton.Text = T("settings.save");

        _lastSendTitleLabel.Text = T("status.lastSend");
        _lastAckTitleLabel.Text = T("status.lastAck");
        _sampleMsTitleLabel.Text = T("status.sampleMs");

        _trayOpenItem.Text = T("tray.open");
        _trayExitItem.Text = T("tray.exit");
        _trayIcon.Text = T("tray.title");

        _testWakeButton.Text = T("dbg.testWake");
        _testOverloadButton.Text = T("dbg.testOverload");
        _testTempAlertButton.Text = T("dbg.testTempAlert");
        _debugTabButton.Text = T("group.debug");
        _settingsTabButton.Text = T("group.settings");
        _logTabButton.Text = "LOG";

        if (!_serialService.IsConnected)
        {
            _lastSendLabel.Text = T("status.never");
            _lastAckLabel.Text = T("status.never");
            _sampleMsLabel.Text = T("status.na");
            SetDisconnectedStatus();
        }

        PopulateLanguageCombo(_language);
        PopulateTempPreferenceCombos();
    }

    private void PopulateLanguageCombo(UiLanguage selectedLanguage)
    {
        _languageComboUpdating = true;
        try
        {
            _languageCombo.Items.Clear();
            _languageCombo.Items.Add(new LanguageOption(UiLanguage.Czech, T("lang.czech")));
            _languageCombo.Items.Add(new LanguageOption(UiLanguage.English, T("lang.english")));

            for (int i = 0; i < _languageCombo.Items.Count; i++)
            {
                if (_languageCombo.Items[i] is LanguageOption option && option.Language == selectedLanguage)
                {
                    _languageCombo.SelectedIndex = i;
                    break;
                }
            }
        }
        finally
        {
            _languageComboUpdating = false;
        }
    }

    private void PopulateTempPreferenceCombos()
    {
        PopulateCpuTempCombo(_settings.CpuTempPreference);
        PopulateGpuTempCombo(_settings.GpuTempPreference);
    }

    private void PopulateCpuTempCombo(CpuTempPreference selected)
    {
        _cpuTempPrefCombo.BeginUpdate();
        try
        {
            _cpuTempPrefCombo.Items.Clear();
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.Auto, T("pref.auto")));
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.Package, T("pref.cpu.package")));
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.CoreMax, T("pref.cpu.coreMax")));
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.CoreAverage, T("pref.cpu.coreAvg")));
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.Core, T("pref.cpu.core")));
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.TdieTctl, T("pref.cpu.tdie")));
            _cpuTempPrefCombo.Items.Add(new CpuTempOption(CpuTempPreference.Board, T("pref.cpu.board")));

            for (int i = 0; i < _cpuTempPrefCombo.Items.Count; i++)
            {
                if (_cpuTempPrefCombo.Items[i] is CpuTempOption option && option.Preference == selected)
                {
                    _cpuTempPrefCombo.SelectedIndex = i;
                    break;
                }
            }
        }
        finally
        {
            _cpuTempPrefCombo.EndUpdate();
        }
    }

    private void PopulateGpuTempCombo(GpuTempPreference selected)
    {
        _gpuTempPrefCombo.BeginUpdate();
        try
        {
            _gpuTempPrefCombo.Items.Clear();
            _gpuTempPrefCombo.Items.Add(new GpuTempOption(GpuTempPreference.Auto, T("pref.auto")));
            _gpuTempPrefCombo.Items.Add(new GpuTempOption(GpuTempPreference.Gpu, T("pref.gpu.gpu")));
            _gpuTempPrefCombo.Items.Add(new GpuTempOption(GpuTempPreference.GpuCore, T("pref.gpu.gpuCore")));
            _gpuTempPrefCombo.Items.Add(new GpuTempOption(GpuTempPreference.Core, T("pref.gpu.core")));
            _gpuTempPrefCombo.Items.Add(new GpuTempOption(GpuTempPreference.Edge, T("pref.gpu.edge")));
            _gpuTempPrefCombo.Items.Add(new GpuTempOption(GpuTempPreference.HotSpot, T("pref.gpu.hotspot")));

            for (int i = 0; i < _gpuTempPrefCombo.Items.Count; i++)
            {
                if (_gpuTempPrefCombo.Items[i] is GpuTempOption option && option.Preference == selected)
                {
                    _gpuTempPrefCombo.SelectedIndex = i;
                    break;
                }
            }
        }
        finally
        {
            _gpuTempPrefCombo.EndUpdate();
        }
    }

    private CpuTempPreference GetSelectedCpuTempPreference()
    {
        if (_cpuTempPrefCombo.SelectedItem is CpuTempOption option)
        {
            return option.Preference;
        }

        return CpuTempPreference.Auto;
    }

    private GpuTempPreference GetSelectedGpuTempPreference()
    {
        if (_gpuTempPrefCombo.SelectedItem is GpuTempOption option)
        {
            return option.Preference;
        }

        return GpuTempPreference.Auto;
    }

    private void OnFormResize(object? sender, EventArgs e)
    {
        if (_isExiting || WindowState != FormWindowState.Minimized)
        {
            return;
        }

        MinimizeToTray();
    }

    private void MinimizeToTray()
    {
        Hide();
        ShowInTaskbar = false;

        if (_trayHintShown)
        {
            return;
        }

        _trayHintShown = true;
        _trayIcon.ShowBalloonTip(
            1400,
            T("tray.title"),
            T("tray.running"),
            ToolTipIcon.Info);
    }

    private void RestoreFromTray()
    {
        if (_isExiting)
        {
            return;
        }

        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void ExitFromTray()
    {
        _isExiting = true;
        Close();
    }

    private void SetConnectedStatus(string port, int baud)
    {
        _connectButton.Text = T("button.disconnect");
        _connectionLabel.Text = F("status.connected", port, baud);
        _connectionLabel.ForeColor = AccentGreen;
        _statusIndicator.DotColor = AccentGreen;
        _statusIndicator.Text = T("status.connectedShort");
        _sampleMsLabel.Text = T("status.na");
        _lastAckLabel.Text = T("status.never");
        PostWebStatus();
    }

    private void SetDisconnectedStatus()
    {
        _connectButton.Text = T("button.connect");
        _connectionLabel.Text = T("status.disconnected");
        _connectionLabel.ForeColor = ErrorText;
        _statusIndicator.DotColor = ErrorText;
        _statusIndicator.Text = T("status.disconnected");

        if (!_serialService.IsConnected)
        {
            _lastSendLabel.Text = T("status.never");
            _lastAckLabel.Text = T("status.never");
            _sampleMsLabel.Text = T("status.na");
        }
        PostWebStatus();
    }

    private void Disconnect(string reason, bool allowAutoReconnect = true)
    {
        _sendTimer.Stop();
        _serialService.Disconnect();
        _smoother.Reset();
        _ackSeen = false;
        _lastAckUtc = DateTime.MinValue;
        _lastSendUtc = DateTime.MinValue;
        _connectedUtc = DateTime.MinValue;
        _connectionGeneration++;
        _sendHangLogged = false;
        _latestSample = null;
        _lastSampleReadUtc = DateTime.MinValue;
        _lastSampleReadMs = 0;
        _lastWebDebugUpdateUtc = DateTime.MinValue;

        SetDisconnectedStatus();
        Log(reason);

        if (!allowAutoReconnect || _manualDisconnect)
        {
            _reconnectTimer.Stop();
            return;
        }

        if (_settings.AutoReconnect && !_isExiting)
        {
            _reconnectTimer.Start();
        }
    }

    private void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        _logBox.AppendText(line);
        PostWebMessage("log", new { line = line.TrimEnd() });

        if (_logBox.TextLength > MaxLogCharacters)
        {
            TrimLogBox();
            PostWebMessage("logs", new { lines = BuildLogLines() });
        }
    }

    private void TrimLogBox()
    {
        int removeLength = Math.Max(0, _logBox.TextLength - LogTrimTargetCharacters);
        if (removeLength <= 0)
        {
            return;
        }

        string text = _logBox.Text;
        int newlineIndex = text.IndexOf('\n', Math.Min(removeLength, text.Length - 1));
        if (newlineIndex >= 0)
        {
            removeLength = Math.Min(text.Length, newlineIndex + 1);
        }

        _logBox.Select(0, removeLength);
        _logBox.SelectedText = string.Empty;
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _isExiting = true;
        _sendTimer.Stop();
        _reconnectTimer.Stop();
        _sendTimer.Dispose();
        _reconnectTimer.Dispose();
        UnregisterDisplayPowerNotification();
        _serialService.Dispose();
        DisposeMonitorWhenSampleReadCompletes();

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _trayMenu.Dispose();
        if (_webView?.CoreWebView2 is not null)
        {
            _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
            _webView.CoreWebView2.NavigationCompleted -= OnWebNavigationCompleted;
        }
        _webView?.Dispose();

        if (_ownsAppIcon)
        {
            _appIcon.Dispose();
        }
    }

    private void DisposeMonitorWhenSampleReadCompletes()
    {
        HardwareMonitorService? monitor;
        lock (_monitorLock)
        {
            monitor = _monitorService;
            _monitorService = null;
        }

        if (monitor is null)
        {
            return;
        }

        Task<HardwareSample>? readTask = _sampleReadTask;
        if (readTask is null || readTask.IsCompleted)
        {
            monitor.Dispose();
            return;
        }

        _ = readTask.ContinueWith(
            static (_, state) => ((HardwareMonitorService)state!).Dispose(),
            monitor,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void ApplyDarkTheme()
    {
        BackColor = WindowBack;
        ForeColor = ForeText;
        Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
        _logBox.Font = new Font("Consolas", 9F, FontStyle.Regular, GraphicsUnit.Point);

        ApplyThemeRecursive(this);
    }

    private void ApplyThemeRecursive(Control control)
    {
        switch (control)
        {
            case Form:
                control.BackColor = WindowBack;
                control.ForeColor = ForeText;
                break;
            case RoundedPanel rounded:
                rounded.ForeColor = ForeText;
                break;
            case TableLayoutPanel:
            case FlowLayoutPanel:
            case Panel:
                control.BackColor = Color.Transparent;
                control.ForeColor = ForeText;
                break;
            case SplitContainer split:
                split.BackColor = WindowBack;
                split.ForeColor = ForeText;
                split.Panel1.BackColor = WindowBack;
                split.Panel2.BackColor = WindowBack;
                break;
            case Label label:
                label.ForeColor = label.ForeColor == Color.Empty ? ForeText : label.ForeColor;
                break;
            case TextBox text:
                text.BackColor = InputBack;
                text.ForeColor = ForeText;
                text.BorderStyle = BorderStyle.None;
                break;
            case ComboBox combo:
                combo.BackColor = InputBack;
                combo.ForeColor = ForeText;
                combo.FlatStyle = FlatStyle.Flat;
                break;
            case NumericUpDown numeric:
                numeric.BackColor = InputBack;
                numeric.ForeColor = ForeText;
                break;
            case CheckBox check:
                check.BackColor = Color.Transparent;
                check.ForeColor = ForeText;
                break;
            case Button button:
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 1;
                button.FlatAppearance.BorderColor = InputBorder;
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(35, 40, 49);
                button.FlatAppearance.MouseDownBackColor = Color.FromArgb(30, 35, 43);
                break;
        }

        foreach (Control child in control.Controls)
        {
            ApplyThemeRecursive(child);
        }
    }

    private RoundedPanel CreateSectionPanel(Padding padding)
    {
        return new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = SectionBack,
            BorderColor = InputBorder,
            CornerRadius = 8,
            Padding = padding,
            Margin = new Padding(0)
        };
    }

    private static Label CreateSectionTitle(string text)
    {
        return new Label
        {
            AutoSize = true,
            Text = text,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = ForeText,
            Margin = new Padding(0)
        };
    }

    private static Label CreateSectionSubtitle(string text)
    {
        return new Label
        {
            AutoSize = true,
            Text = text,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = SecondaryText,
            Margin = new Padding(0, 4, 0, 0)
        };
    }

    private Control CreateInputBlock(Label label, Control input, int width)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 14, 0)
        };

        label.Font = new Font("Segoe UI", 8F, FontStyle.Regular);
        label.ForeColor = SecondaryText;
        label.Margin = new Padding(0, 0, 0, 5);

        input.Width = width;
        input.Height = 30;
        input.Margin = new Padding(0);

        panel.Controls.Add(label, 0, 0);
        panel.Controls.Add(input, 0, 1);
        return panel;
    }

    private Control CreateCompactInputBlock(Label label, Control input, int width)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 14, 0)
        };

        label.Font = new Font("Segoe UI", 8F, FontStyle.Regular);
        label.ForeColor = SecondaryText;
        label.Margin = new Padding(0, 0, 0, 5);

        input.Width = width;
        input.Height = 30;
        input.Margin = new Padding(0);

        panel.Controls.Add(label, 0, 0);
        panel.Controls.Add(input, 0, 1);
        return panel;
    }

    private Control CreateSettingsField(Label label, Control input)
    {
        var host = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 14, 0)
        };

        label.Font = new Font("Segoe UI", 8F);
        label.ForeColor = SecondaryText;
        label.Margin = new Padding(0, 0, 0, 5);

        input.Dock = DockStyle.Top;
        input.Height = 30;
        input.Margin = new Padding(0);

        host.Controls.Add(label, 0, 0);
        host.Controls.Add(input, 0, 1);
        return host;
    }

    private static void StyleButton(Button button, bool primary, int width, int height)
    {
        if (width > 0)
        {
            button.Width = width;
        }

        button.Height = height;
        button.Margin = new Padding(0, 0, 10, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = primary ? AccentColor : InputBorder;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(75, 142, 220) : Color.FromArgb(35, 40, 49);
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(55, 118, 190) : Color.FromArgb(30, 35, 43);
        button.BackColor = primary ? AccentColor : PanelBack;
        button.ForeColor = primary ? Color.FromArgb(8, 12, 18) : ForeText;
        button.Font = new Font("Segoe UI", 8.5F, primary ? FontStyle.Bold : FontStyle.Regular);
    }

    private static void StyleCheckBox(CheckBox checkBox)
    {
        checkBox.AutoSize = false;
        checkBox.AutoEllipsis = true;
        checkBox.Dock = DockStyle.Fill;
        checkBox.Font = new Font("Segoe UI", 8.5F);
        checkBox.ForeColor = ForeText;
        checkBox.Margin = new Padding(0, 0, 10, 0);
        checkBox.Padding = new Padding(0, 2, 0, 0);
        checkBox.UseVisualStyleBackColor = false;
        checkBox.BackColor = Color.Transparent;
    }

    private static Control CreateStatusMetric(Label? title, Label value)
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        if (title is not null)
        {
            flow.Controls.Add(title);
        }

        flow.Controls.Add(value);
        return flow;
    }

    private static (Icon Icon, bool Owns) CreateAppIcon()
    {
        Icon? loaded = TryLoadPngIcon();
        if (loaded is not null)
        {
            return (loaded, true);
        }

        return (SystemIcons.Application, false);
    }

    private static Icon? TryLoadPngIcon()
    {
        string? path = FindFanPngPath();
        if (path is null)
        {
            return null;
        }

        try
        {
            using var image = Image.FromFile(path);
            using var bitmap = new Bitmap(image, new Size(32, 32));
            nint handle = bitmap.GetHicon();

            try
            {
                using Icon fromHandle = Icon.FromHandle(handle);
                return (Icon)fromHandle.Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
        }
        catch
        {
            return null;
        }
    }

    private static string? FindFanPngPath()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "fan.png"),
            Path.Combine(AppContext.BaseDirectory, "fan.PNG"),
            Path.Combine(Environment.CurrentDirectory, "fan.png"),
            Path.Combine(Environment.CurrentDirectory, "fan.PNG")
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint hIcon);

    [DllImport("user32.dll", CharSet = CharSet.Auto, EntryPoint = "SendMessage")]
    private static extern int SendMessageInt(nint hWnd, int msg, int wParam, int lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint RegisterPowerSettingNotification(
        nint hRecipient,
        in Guid powerSettingGuid,
        int flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterPowerSettingNotification(nint handle);

    private static bool IsRunningAsAdministrator()
    {
        WindowsIdentity? identity = WindowsIdentity.GetCurrent();
        if (identity is null)
        {
            return false;
        }

        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private string F(string key, params object[] args)
    {
        return string.Format(CultureInfo.InvariantCulture, T(key), args);
    }

    private string T(string key)
    {
        if (_language == UiLanguage.English)
        {
            return key switch
            {
                "app.title" => "PC Monitor Host (ESP32)",
                "label.com" => "COM Port",
                "label.baud" => "Baud Rate",
                "label.interval" => "Interval (ms)",
                "button.refresh" => "Refresh Ports",
                "button.connect" => "Connect",
                "button.disconnect" => "Disconnect",
                "button.toggleLog" => "Log",
                "settings.language" => "Language",
                "settings.defaultCom" => "Default COM",
                "settings.startWithWindows" => "Start with Windows",
                "settings.sleepWhenMonitorsOff" => "Sleep ESP display when monitor is OFF",
                "settings.autoReconnect" => "Auto reconnect",
                "settings.lowPowerWhenIdle" => "Low power when idle",
                "settings.idleSeconds" => "Idle timeout (s)",
                "settings.lowPowerInterval" => "Low power interval (ms)",
                "settings.tempAlerts" => "Temperature alerts",
                "settings.cpuTempAlert" => "CPU alert (°C)",
                "settings.gpuTempAlert" => "GPU alert (°C)",
                "settings.cpuTempPref" => "CPU temp sensor",
                "settings.gpuTempPref" => "GPU temp sensor",
                "alert.cpuTemp" => "⚠ CPU TEMP {0:0}°C exceeds {1}°C!",
                "alert.gpuTemp" => "⚠ GPU TEMP {0:0}°C exceeds {1}°C!",
                "settings.save" => "Save Settings",
                "group.preview" => "Current Telemetry",
                "group.log" => "Log",
                "status.title" => "Status",
                "status.lastSend" => "Last send",
                "status.lastAck" => "Last ACK",
                "status.sampleMs" => "Sample",
                "status.disconnected" => "Disconnected",
                "status.connected" => "Connected to {0} @ {1}",
                "status.connectedShort" => "Connected",
                "status.never" => "Never",
                "status.na" => "N/A",
                "tray.open" => "Open",
                "tray.exit" => "Exit",
                "tray.title" => "PC Monitor Host",
                "tray.running" => "Application is running in tray. Double-click icon to restore.",
                "msg.selectCom" => "Select COM port.",
                "msg.portRequiredTitle" => "Port required",
                "msg.connectionFailed" => "Connection failed",
                "msg.settingsSaved" => "Settings saved.",
                "msg.settingsTitle" => "Settings",
                "log.tipAdmin" => "Tip: Run app as Administrator for better CPU temperature access in LibreHardwareMonitor.",
                "log.portsRefreshed" => "Ports refreshed: {0}",
                "log.connected" => "Connected: {0} @ {1}",
                "log.connectError" => "Connection error: {0}",
                "log.manualDisconnect" => "Manual disconnect.",
                "log.autoReconnect" => "Auto reconnect: {0} @ {1}",
                "log.autoReconnectError" => "Auto reconnect error: {0}",
                "log.ackTimeout" => "ACK timeout, reconnecting.",
                "log.runtimeError" => "Runtime error: {0}",
                "log.settingsSaved" => "Settings saved.",
                "log.startupSetError" => "Unable to set startup with Windows: {0}",
                "preview.cpuUsage" => "CPU usage:",
                "preview.cpuTemp" => "CPU temp:",
                "preview.cpuCt" => "CPU cores/threads:",
                "preview.ramUsage" => "RAM usage:",
                "preview.ramUsed" => "RAM used:",
                "preview.gpuUsage" => "GPU usage:",
                "preview.gpuTemp" => "GPU temp:",
                "preview.netDown" => "Net download:",
                "preview.netUp" => "Net upload:",
                "preview.disks" => "Disks:",
                "preview.power" => "Power:",
                "preview.monitorState" => "Monitor state:",
                "preview.displaySleep" => "Display sleep request:",
                "preview.packet" => "Packet:",
                "group.link" => "LINK",
                "group.link.sub" => "Serial transport and live streaming",
                "group.settings" => "SETTINGS",
                "group.settings.sub" => "Behavior, startup, sensor preference and idle profile",
                "group.debug" => "DEBUG",
                "group.debug.sub" => "Live sensor values and last serial packet payload",
                "dbg.testWake" => "Test Sleep/Wake",
                "dbg.testOverload" => "Test Overload",
                "dbg.testTempAlert" => "Test High Temp",
                "dbg.cpu" => "CPU",
                "dbg.gpu" => "GPU",
                "dbg.memory" => "MEMORY",
                "dbg.power" => "POWER",
                "dbg.network" => "NETWORK",
                "dbg.disks" => "DISKS",
                "dbg.gpuRaw" => "GPU RAW SENSORS",
                "dbg.load" => "Load",
                "dbg.temp" => "Temp",
                "dbg.cores" => "Cores",
                "dbg.threads" => "threads",
                "dbg.vramUsed" => "VRAM used",
                "dbg.vramPct" => "VRAM %",
                "dbg.ramUsed" => "RAM used",
                "dbg.ramPct" => "RAM %",
                "dbg.virtual" => "Pagefile",
                "dbg.virtualPct" => "Pagefile %",
                "dbg.total" => "Total",
                "dbg.down" => "Down",
                "dbg.up" => "Up",
                "dbg.noDisks" => "no disk data",
                "lang.czech" => "Czech",
                "lang.english" => "English",
                "pref.auto" => "Auto",
                "pref.cpu.package" => "Package",
                "pref.cpu.coreMax" => "Core max",
                "pref.cpu.coreAvg" => "Core avg",
                "pref.cpu.core" => "Core",
                "pref.cpu.tdie" => "Tdie/Tctl",
                "pref.cpu.board" => "Board",
                "pref.gpu.gpu" => "GPU",
                "pref.gpu.gpuCore" => "GPU Core",
                "pref.gpu.core" => "Core",
                "pref.gpu.edge" => "Edge",
                "pref.gpu.hotspot" => "Hot Spot",
                "misc.none" => "none",
                "misc.yes" => "YES",
                "misc.no" => "NO",
                "misc.displayOff" => "OFF",
                "misc.displayOn" => "ON",
                "misc.displayDimmed" => "DIMMED",
                "misc.displayUnknown" => "UNKNOWN",
                _ => key
            };
        }

        return key switch
        {
            "app.title" => "PC Monitor Host (ESP32)",
            "label.com" => "COM port",
            "label.baud" => "Rychlost",
            "label.interval" => "Interval (ms)",
            "button.refresh" => "Obnovit porty",
            "button.connect" => "Připojit",
            "button.disconnect" => "Odpojit",
            "button.toggleLog" => "Log",
            "settings.language" => "Jazyk",
            "settings.defaultCom" => "Výchozí COM",
            "settings.startWithWindows" => "Spouštět s Windows",
            "settings.sleepWhenMonitorsOff" => "Uspat ESP displej při vypnutém monitoru",
            "settings.autoReconnect" => "Automaticky připojit",
            "settings.lowPowerWhenIdle" => "Úsporný režim při neaktivitě",
            "settings.idleSeconds" => "Neaktivita (s)",
            "settings.lowPowerInterval" => "Interval úspory (ms)",
            "settings.tempAlerts" => "Teplotní upozornění",
            "settings.cpuTempAlert" => "CPU alert (°C)",
            "settings.gpuTempAlert" => "GPU alert (°C)",
            "settings.cpuTempPref" => "Senzor CPU teploty",
            "settings.gpuTempPref" => "Senzor GPU teploty",
            "alert.cpuTemp" => "⚠ CPU TEPLOTA {0:0}°C překročila {1}°C!",
            "alert.gpuTemp" => "⚠ GPU TEPLOTA {0:0}°C překročila {1}°C!",
            "settings.save" => "Uložit nastavení",
            "group.preview" => "Aktuální telemetrie",
            "group.log" => "Log",
            "status.title" => "Stav",
            "status.lastSend" => "Poslední odeslání",
            "status.lastAck" => "Poslední ACK",
            "status.sampleMs" => "Vzorek",
            "status.disconnected" => "Odpojeno",
            "status.connected" => "Připojeno k {0} @ {1}",
            "status.connectedShort" => "Připojeno",
            "status.never" => "Nikdy",
            "status.na" => "N/A",
            "tray.open" => "Otevřít",
            "tray.exit" => "Ukončit",
            "tray.title" => "PC Monitor Host",
            "tray.running" => "Aplikace běží na pozadí. Dvojklik na ikonu ji obnoví.",
            "msg.selectCom" => "Vyberte COM port.",
            "msg.portRequiredTitle" => "Port je povinný",
            "msg.connectionFailed" => "Připojení selhalo",
            "msg.settingsSaved" => "Nastavení uloženo.",
            "msg.settingsTitle" => "Nastavení",
            "log.tipAdmin" => "Tip: Spusťte aplikaci jako správce pro přesnější CPU teploty z LibreHardwareMonitor.",
            "log.portsRefreshed" => "Porty obnoveny: {0}",
            "log.connected" => "Připojeno: {0} @ {1}",
            "log.connectError" => "Chyba připojení: {0}",
            "log.manualDisconnect" => "Ruční odpojení.",
            "log.autoReconnect" => "Automatické připojení: {0} @ {1}",
            "log.autoReconnectError" => "Chyba automatického připojení: {0}",
            "log.ackTimeout" => "ACK timeout, znovu připojuji.",
            "log.runtimeError" => "Chyba za běhu: {0}",
            "log.settingsSaved" => "Nastavení uloženo.",
            "log.startupSetError" => "Nepodařilo se nastavit spouštění s Windows: {0}",
            "preview.cpuUsage" => "CPU využití:",
            "preview.cpuTemp" => "CPU teplota:",
            "preview.cpuCt" => "CPU jádra/vlákna:",
            "preview.ramUsage" => "RAM využití:",
            "preview.ramUsed" => "RAM použito:",
            "preview.gpuUsage" => "GPU využití:",
            "preview.gpuTemp" => "GPU teplota:",
            "preview.netDown" => "Síť download:",
            "preview.netUp" => "Síť upload:",
            "preview.disks" => "Disky:",
            "preview.power" => "Spotřeba:",
            "preview.monitorState" => "Stav monitoru:",
            "preview.displaySleep" => "Požadavek uspání:",
            "preview.packet" => "Paket:",
            "group.link" => "PŘIPOJENÍ",
            "group.link.sub" => "Sériový přenos a živé přeposílání dat",
            "group.settings" => "NASTAVENÍ",
            "group.settings.sub" => "Chování, spouštění, preference senzorů a úsporný profil",
            "group.debug" => "DEBUG",
            "group.debug.sub" => "Živé hodnoty senzorů a poslední odeslaný paket",
            "dbg.testWake" => "Test uspání/probuzení",
            "dbg.testOverload" => "Test vytížení",
            "dbg.testTempAlert" => "Test teploty",
            "dbg.cpu" => "CPU",
            "dbg.gpu" => "GPU",
            "dbg.memory" => "PAMĚŤ",
            "dbg.power" => "SPOTŘEBA",
            "dbg.network" => "SÍŤ",
            "dbg.disks" => "DISKY",
            "dbg.gpuRaw" => "GPU SUROVÉ SENZORY",
            "dbg.load" => "Využití",
            "dbg.temp" => "Teplota",
            "dbg.cores" => "Jádra",
            "dbg.threads" => "vláken",
            "dbg.vramUsed" => "VRAM",
            "dbg.vramPct" => "VRAM %",
            "dbg.ramUsed" => "RAM",
            "dbg.ramPct" => "RAM %",
            "dbg.virtual" => "Pagefile",
            "dbg.virtualPct" => "Pagefile %",
            "dbg.total" => "Celkem",
            "dbg.down" => "Stahování",
            "dbg.up" => "Odesílání",
            "dbg.noDisks" => "žádná data",
            "lang.czech" => "Čeština",
            "lang.english" => "Angličtina",
            "pref.auto" => "Auto",
            "pref.cpu.package" => "Package",
            "pref.cpu.coreMax" => "Jádro max",
            "pref.cpu.coreAvg" => "Jádro průměr",
            "pref.cpu.core" => "Jádro",
            "pref.cpu.tdie" => "Tdie/Tctl",
            "pref.cpu.board" => "Deska",
            "pref.gpu.gpu" => "GPU",
            "pref.gpu.gpuCore" => "GPU Core",
            "pref.gpu.core" => "Jádro",
            "pref.gpu.edge" => "Edge",
            "pref.gpu.hotspot" => "Hot Spot",
            "misc.none" => "žádné",
            "misc.yes" => "ANO",
            "misc.no" => "NE",
            "misc.displayOff" => "VYPNUTO",
            "misc.displayOn" => "ZAPNUTO",
            "misc.displayDimmed" => "ZTLUMENO",
            "misc.displayUnknown" => "NEZNÁMÝ",
            _ => key
        };
    }

    private static string FormatPercent(float value)
    {
        return value < 0f ? "N/A" : $"{value:0.0}%";
    }

    private static string FormatTemp(float value)
    {
        return value < 0f ? "N/A" : $"{value:0.0} °C";
    }

    private static string FormatGb(float value)
    {
        return value < 0f ? "N/A" : $"{value:0.0} GB";
    }

    private static string FormatMBps(float value)
    {
        return value < 0f ? "N/A" : $"{value:0.00} MB/s";
    }

    private static string FormatW(float value)
    {
        return value < 0f ? "N/A" : $"{value:0.0} W";
    }

    private string DisplayStateLabel(DisplayState state)
    {
        return state switch
        {
            DisplayState.Off => T("misc.displayOff"),
            DisplayState.On => T("misc.displayOn"),
            DisplayState.Dimmed => T("misc.displayDimmed"),
            _ => T("misc.displayUnknown")
        };
    }

    private enum DisplayState
    {
        Unknown,
        Off,
        On,
        Dimmed
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct POWERBROADCAST_SETTING
    {
        public Guid PowerSetting;
        public int DataLength;
        public byte Data;
    }

    private readonly record struct LanguageOption(UiLanguage Language, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly record struct CpuTempOption(CpuTempPreference Preference, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly record struct GpuTempOption(GpuTempPreference Preference, string Label)
    {
        public override string ToString() => Label;
    }
}
