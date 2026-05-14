using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Timer = System.Windows.Forms.Timer;

namespace PcMonitorHost;

internal sealed class MainForm : Form
{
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
        Minimum = 40,
        Maximum = 5_000,
        Increment = 10,
        Value = 70,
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
        Minimum = 80,
        Maximum = 5000,
        Increment = 20,
        Value = 250,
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

    private bool _logPanelVisible;

    private readonly Timer _sendTimer = new();
    private readonly Timer _reconnectTimer = new();
    private readonly SerialService _serialService = new();
    private readonly HardwareMonitorService _monitorService = new();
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
    private static readonly TimeSpan DebugUiUpdateInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SerialWarmupDelay = TimeSpan.FromSeconds(2);

    public MainForm()
    {
        _settings = AppSettingsStore.Load();
        _language = _settings.Language;
        (_appIcon, _ownsAppIcon) = CreateAppIcon();

        Text = "PC Monitor Host (ESP32)";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1060, 700);
        Size = new Size(1180, 760);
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
        _monitorService.SetTempPreferences(_settings.CpuTempPreference, _settings.GpuTempPreference);
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(16),
            BackColor = WindowBack
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 250));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        root.Controls.Add(BuildTopPanel(), 0, 0);
        root.Controls.Add(BuildContentArea(), 0, 1);
        root.Controls.Add(BuildStatusBar(), 0, 2);

        // Toast notification overlay (positioned by itself relative to parent)
        _toast.Parent = root;
        Controls.Add(root);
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
        var container = CreateSectionPanel(new Padding(18, 16, 18, 16));

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Color.Transparent
        };

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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

        var controlsRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 14, 0, 0),
            Padding = new Padding(0)
        };

        controlsRow.Controls.Add(CreateInputBlock(_portLabel, _portCombo, 128));
        controlsRow.Controls.Add(CreateInputBlock(_baudLabel, _baudInput, 114));
        controlsRow.Controls.Add(CreateInputBlock(_intervalLabel, _intervalInput, 104));

        var buttonRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Margin = new Padding(18, 8, 0, 0),
            Padding = new Padding(0)
        };

        StyleButton(_refreshPortsButton, false, 132, 36);
        StyleButton(_connectButton, true, 118, 36);
        StyleButton(_toggleLogButton, false, 96, 36);

        buttonRow.Controls.Add(_refreshPortsButton);
        buttonRow.Controls.Add(_connectButton);
        buttonRow.Controls.Add(_toggleLogButton);

        controlsRow.Controls.Add(buttonRow);

        layout.Controls.Add(titleStack, 0, 0);
        layout.SetColumnSpan(titleStack, 2);
        layout.Controls.Add(controlsRow, 0, 1);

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
            RowCount = 4,
            BackColor = Color.Transparent
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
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
            Margin = new Padding(0, 10, 0, 0)
        };
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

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
            Margin = new Padding(0, 4, 0, 0),
            Padding = new Padding(0)
        };
        checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26f));
        checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
        checksGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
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
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21f));

        var savePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        StyleButton(_saveSettingsButton, true, 132, 34);
        savePanel.Controls.Add(_saveSettingsButton);
        savePanel.Resize += (_, _) =>
        {
            _saveSettingsButton.Location = new Point(Math.Max(0, savePanel.ClientSize.Width - _saveSettingsButton.Width), 6);
        };
        _saveSettingsButton.Location = new Point(0, 6);

        bottomGrid.Controls.Add(CreateCompactInputBlock(_idleSecondsLabel, _idleSecondsInput, 90), 0, 0);
        bottomGrid.Controls.Add(CreateCompactInputBlock(_lowPowerIntervalLabel, _lowPowerIntervalInput, 112), 1, 0);
        bottomGrid.Controls.Add(CreateCompactInputBlock(_cpuAlertLabel, _cpuAlertInput, 90), 2, 0);
        bottomGrid.Controls.Add(CreateCompactInputBlock(_gpuAlertLabel, _gpuAlertInput, 90), 3, 0);
        bottomGrid.Controls.Add(savePanel, 4, 0);

        root.Controls.Add(titleStack, 0, 0);
        root.Controls.Add(comboGrid, 0, 1);
        root.Controls.Add(checksGrid, 0, 2);
        root.Controls.Add(bottomGrid, 0, 3);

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
        _logPanelVisible = !_logPanelVisible;

        if (_contentSplit is null)
        {
            return;
        }

        _contentSplit.Panel2Collapsed = !_logPanelVisible;
        _contentSplit.SplitterDistance = Math.Max(320, _contentSplit.Height - 228);
        _toggleLogButton.BackColor = _logPanelVisible ? AccentColor : PanelBack;
        _toggleLogButton.ForeColor = _logPanelVisible ? Color.FromArgb(8, 12, 18) : ForeText;
        _toggleLogButton.FlatAppearance.BorderColor = _logPanelVisible ? AccentColor : InputBorder;
    }

    private async void SendSample()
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

        _sendInProgress = true;
        _sendStartedUtc = DateTime.UtcNow;
        try
        {
            var sw = Stopwatch.StartNew();
            HardwareSample rawSample = await Task.Run(_monitorService.ReadSample);
            sw.Stop();
            if (!_serialService.IsConnected || _isExiting)
            {
                return;
            }

            HardwareSample sample = _smoother.Apply(rawSample);
            bool displaySleepRequested = _settings.SleepWhenMonitorsOff && _displayState == DisplayState.Off;
            if (_pendingForceSleep) { displaySleepRequested = true; _pendingForceSleep = false; }
            else if (_pendingForceWake) { displaySleepRequested = false; _pendingForceWake = false; }

            bool overloadAlert = _sendOverloadAlert;
            _sendOverloadAlert = false;
            bool tempAlert = _sendTempAlert;
            _sendTempAlert = false;

            string packet = SerialPacketFormatter.BuildDataPacket(sample, displaySleepRequested, overloadAlert, tempAlert);
            _lastPacketSent = packet;

            _serialService.SendLine(packet);
            _lastSendUtc = DateTime.UtcNow;
            _sendHangLogged = false;
            _lastSendLabel.Text = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _sampleMsLabel.Text = $"{sw.ElapsedMilliseconds} ms";
            UpdateDashboard(sample);
            CheckTempAlerts(sample);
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
            _sendInProgress = false;
        }
    }

    private string _lastPacketSent = "";

    private void UpdateDashboard(HardwareSample sample)
    {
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
        sb.Append(_monitorService.GetGpuSensorDump());
        sb.AppendLine(_monitorService.GetGpu3dPdhDebugLine());
        sb.AppendLine();
        sb.AppendLine($"── {T("dbg.memory")} ──────────────────────");
        sb.AppendLine($"  {T("dbg.ramUsed"),-10} {FormatGb(sample.RamUsedGb),8}  / {FormatGb(sample.RamTotalGb)}");
        sb.AppendLine($"  {T("dbg.ramPct"),-10} {FormatPercent(sample.RamUsagePercent),8}");
        sb.AppendLine($"  {T("dbg.virtual"),-10} {FormatGb(sample.VirtualMemoryUsedGb),8}  / {FormatGb(sample.VirtualMemoryTotalGb)}");
        sb.AppendLine($"  {T("dbg.virtualPct"),-10} {FormatPercent(sample.VirtualMemoryUsagePercent),8}");
        sb.AppendLine();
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
        SendSample();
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

        if (!IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() =>
        {
            _ackSeen = true;
            _lastAckUtc = DateTime.UtcNow;
            UpdateAckLabel();
        });
    }

    private void UpdateAckLabel()
    {
        _lastAckLabel.Text = _ackSeen
            ? DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
            : T("status.never");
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

    private void SaveSettings()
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
        _monitorService.SetTempPreferences(_settings.CpuTempPreference, _settings.GpuTempPreference);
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
        MessageBox.Show(this, T("msg.settingsSaved"), T("msg.settingsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        _sendHangLogged = false;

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
        _monitorService.Dispose();

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _trayMenu.Dispose();

        if (_ownsAppIcon)
        {
            _appIcon.Dispose();
        }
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
        button.Width = width;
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
