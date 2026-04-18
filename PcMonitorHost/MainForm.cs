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
    private static readonly Color WindowBack = Color.FromArgb(3, 3, 8);
    private static readonly Color PanelBack = Color.FromArgb(5, 5, 15);
    private static readonly Color SectionBack = Color.FromArgb(8, 8, 20);
    private static readonly Color CardBack = Color.FromArgb(10, 10, 25);
    private static readonly Color InputBack = Color.FromArgb(15, 15, 38);
    private static readonly Color InputBorder = Color.FromArgb(0, 70, 90);
    private static readonly Color ForeText = Color.FromArgb(200, 228, 255);
    private static readonly Color SecondaryText = Color.FromArgb(40, 100, 130);
    private static readonly Color AccentColor = Color.FromArgb(0, 255, 255);    // #00FFFF neon cyan
    private static readonly Color AccentGreen = Color.FromArgb(0, 255, 136);    // #00FF88 neon green
    private static readonly Color ErrorText = Color.FromArgb(255, 60, 80);
    private static readonly Color SuccessText = Color.FromArgb(0, 255, 136);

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

    private readonly Label _connectionLabel = new() { AutoSize = true };
    private readonly Label _lastSendLabel = new() { AutoSize = true };
    private readonly StatusIndicator _statusIndicator = new() { Width = 130, Height = 24 };

    private readonly Label _lastSendTitleLabel = new() { AutoSize = true };
    private readonly Label _lastAckTitleLabel = new() { AutoSize = true };
    private readonly Label _lastAckLabel = new() { AutoSize = true };
    private readonly Label _sampleMsTitleLabel = new() { AutoSize = true };
    private readonly Label _sampleMsLabel = new() { AutoSize = true };

    private readonly TelemetryCard _cpuCard = new() { Title = "CPU LOAD", Unit = "%", AccentColor = AccentGreen, Maximum = 100f, ShowSparkline = true };
    private readonly TelemetryCard _gpuCard = new() { Title = "GPU LOAD", Unit = "%", AccentColor = Color.FromArgb(0, 180, 255), Maximum = 100f, ShowSparkline = true };
    private readonly TelemetryCard _vramCard = new() { Title = "VRAM", Unit = "%", AccentColor = Color.FromArgb(176, 0, 255), Maximum = 100f, ShowSparkline = true };
    private readonly TelemetryCard _ramCard = new() { Title = "SYSTEM RAM", Unit = "%", AccentColor = Color.FromArgb(220, 0, 255), Maximum = 100f, ShowSparkline = true };
    private readonly TelemetryCard _cpuTempCard = new() { Title = "CPU TEMP", Unit = "°C", AccentColor = Color.FromArgb(255, 200, 0), Maximum = 110f, ShowSparkline = true };
    private readonly TelemetryCard _gpuTempCard = new() { Title = "GPU TEMP", Unit = "°C", AccentColor = Color.FromArgb(255, 100, 0), Maximum = 110f, ShowSparkline = true };
    private readonly TelemetryCard _powerCard = new() { Title = "TOTAL POWER", Unit = "W", AccentColor = Color.FromArgb(255, 220, 0), Maximum = 600f, ShowSparkline = true };

    private readonly SparklineGraph _netSparkline = new() { LineColor = AccentGreen, FillColor = Color.FromArgb(34, AccentGreen), Height = 52, Maximum = 100f, ShowGrid = false };
    private readonly SparklineGraph _diskSparkline = new() { LineColor = Color.FromArgb(176, 0, 255), FillColor = Color.FromArgb(34, 176, 0, 255), Height = 52, Maximum = 100f, ShowGrid = false };

    private readonly Label _netLabel = new() { Text = "NETWORK", Font = new Font("Consolas", 8.5F, FontStyle.Bold), ForeColor = SecondaryText, AutoSize = true };
    private readonly Label _diskLabel = new() { Text = "DISKS", Font = new Font("Consolas", 8.5F, FontStyle.Bold), ForeColor = SecondaryText, AutoSize = true };
    private readonly Label _netValueLabel = new() { Text = "↓ 0.0  ↑ 0.0 MB/s", Font = new Font("Consolas", 8.5F, FontStyle.Regular), ForeColor = ForeText, AutoSize = true };
    private readonly Label _diskValueLabel = new() { Text = "N/A", Font = new Font("Consolas", 8.5F, FontStyle.Regular), ForeColor = ForeText, AutoSize = true };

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
    private DisplayState _displayState = DisplayState.Unknown;
    private nint _powerSettingNotificationHandle = nint.Zero;
    private DateTime _lastAckUtc = DateTime.MinValue;
    private bool _ackSeen;
    private bool _manualDisconnect;
    private DateTime _lastAutoReconnectLogUtc = DateTime.MinValue;

    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_POWERSETTINGCHANGE = 0x8013;
    private const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;
    private static readonly Guid GuidSessionDisplayStatus = new("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5");
    private static readonly TimeSpan AckTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan AutoReconnectLogInterval = TimeSpan.FromSeconds(6);

    public MainForm()
    {
        _settings = AppSettingsStore.Load();
        _language = _settings.Language;
        (_appIcon, _ownsAppIcon) = CreateAppIcon();

        Text = "PC Monitor Host (ESP32)";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 760);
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

        _idleSecondsInput.Value = Math.Clamp(_settings.IdleSeconds, (int)_idleSecondsInput.Minimum, (int)_idleSecondsInput.Maximum);
        _lowPowerIntervalInput.Value = Math.Clamp(_settings.LowPowerIntervalMs, (int)_lowPowerIntervalInput.Minimum, (int)_lowPowerIntervalInput.Maximum);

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
            RowCount = 4,
            Padding = new Padding(18),
            BackColor = WindowBack
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 188));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));

        root.Controls.Add(BuildConnectionSection(), 0, 0);
        root.Controls.Add(BuildSettingsSection(), 0, 1);
        root.Controls.Add(BuildContentArea(), 0, 2);
        root.Controls.Add(BuildStatusBar(), 0, 3);

        Controls.Add(root);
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

        var title = CreateSectionTitle("LINK");
        var subtitle = CreateSectionSubtitle("Serial transport and live streaming");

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
        var container = CreateSectionPanel(new Padding(18, 16, 18, 16));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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
        titleStack.Controls.Add(CreateSectionTitle("SETTINGS"));
        titleStack.Controls.Add(CreateSectionSubtitle("Behavior, startup, sensor preference and idle profile"));

        var comboGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 14, 0, 0)
        };
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        comboGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

        comboGrid.Controls.Add(CreateSettingsField(_settingsLanguageLabel, _languageCombo), 0, 0);
        comboGrid.Controls.Add(CreateSettingsField(_settingsDefaultComLabel, _defaultPortCombo), 1, 0);
        comboGrid.Controls.Add(CreateSettingsField(_cpuTempPrefLabel, _cpuTempPrefCombo), 2, 0);
        comboGrid.Controls.Add(CreateSettingsField(_gpuTempPrefLabel, _gpuTempPrefCombo), 3, 0);

        var lowerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 14, 0, 0)
        };
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
        lowerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));

        var checksFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        StyleCheckBox(_startupCheck);
        StyleCheckBox(_monitorSleepCheck);
        StyleCheckBox(_autoReconnectCheck);
        StyleCheckBox(_lowPowerCheck);

        checksFlow.Controls.Add(_startupCheck);
        checksFlow.Controls.Add(_monitorSleepCheck);
        checksFlow.Controls.Add(_autoReconnectCheck);
        checksFlow.Controls.Add(_lowPowerCheck);

        var idleFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        idleFlow.Controls.Add(CreateCompactInputBlock(_idleSecondsLabel, _idleSecondsInput, 84));
        idleFlow.Controls.Add(CreateCompactInputBlock(_lowPowerIntervalLabel, _lowPowerIntervalInput, 94));

        var savePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        StyleButton(_saveSettingsButton, true, 150, 38);
        _saveSettingsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _saveSettingsButton.Location = new Point(Math.Max(0, savePanel.Width - _saveSettingsButton.Width), 0);
        savePanel.Controls.Add(_saveSettingsButton);
        savePanel.Resize += (_, _) =>
        {
            _saveSettingsButton.Location = new Point(Math.Max(0, savePanel.ClientSize.Width - _saveSettingsButton.Width), 0);
        };

        lowerGrid.Controls.Add(checksFlow, 0, 0);
        lowerGrid.Controls.Add(idleFlow, 1, 0);
        lowerGrid.Controls.Add(savePanel, 2, 0);

        root.Controls.Add(titleStack, 0, 0);
        root.Controls.Add(comboGrid, 0, 1);
        root.Controls.Add(lowerGrid, 0, 2);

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

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        titleStack.Controls.Add(CreateSectionTitle("DEBUG"));
        titleStack.Controls.Add(CreateSectionSubtitle("Live sensor values and last serial packet payload"));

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
            CornerRadius = 12,
            BorderColor = Color.FromArgb(0, 100, 130),
            BackColor = Color.FromArgb(8, 8, 22),
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 8, 0)
        };
        _debugSensorsBox.BackColor = Color.FromArgb(8, 8, 22);
        _debugSensorsBox.ForeColor = Color.FromArgb(0, 220, 220);
        _debugSensorsBox.Font = new Font("Consolas", 9F);
        _debugSensorsBox.Text = "-- waiting for data --";
        sensorsHost.Controls.Add(_debugSensorsBox);

        var packetHost = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            BorderColor = Color.FromArgb(0, 70, 90),
            BackColor = Color.FromArgb(5, 5, 15),
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0)
        };
        _debugPacketBox.BackColor = Color.FromArgb(5, 5, 15);
        _debugPacketBox.ForeColor = Color.FromArgb(120, 200, 255);
        _debugPacketBox.Font = new Font("Consolas", 8F);
        _debugPacketBox.Text = "-- no packet sent yet --";
        packetHost.Controls.Add(_debugPacketBox);

        cols.Controls.Add(sensorsHost, 0, 0);
        cols.Controls.Add(packetHost, 1, 0);

        root.Controls.Add(titleStack, 0, 0);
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
            CornerRadius = 14,
            BorderColor = InputBorder,
            BackColor = Color.FromArgb(18, 20, 24),
            Padding = new Padding(12)
        };

        _logBox.BackColor = Color.FromArgb(18, 20, 24);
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

        var labelFont = new Font("Consolas", 8F, FontStyle.Regular);
        var valueFont = new Font("Consolas", 8.5F, FontStyle.Bold);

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
            UpdateAckLabel();
            _sendTimer.Start();
            _reconnectTimer.Stop();

            SetConnectedStatus(selectedPort, baud);
            Log(F("log.connected", selectedPort, baud));
            SendSample();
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
        _toggleLogButton.BackColor = _logPanelVisible ? AccentColor : Color.FromArgb(5, 5, 15);
        _toggleLogButton.ForeColor = _logPanelVisible ? Color.FromArgb(3, 3, 8) : AccentColor;
    }

    private async void SendSample()
    {
        if (!_serialService.IsConnected || _sendInProgress)
        {
            return;
        }

        _sendInProgress = true;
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
            string packet = SerialPacketFormatter.BuildDataPacket(sample, displaySleepRequested, false);
            _lastPacketSent = packet;

            _serialService.SendLine(packet);
            _lastSendLabel.Text = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _sampleMsLabel.Text = $"{sw.ElapsedMilliseconds} ms";
            UpdateDashboard(sample);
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
        // Build sensor summary for left pane
        var sb = new StringBuilder();
        sb.AppendLine($"── CPU ─────────────────────────");
        sb.AppendLine($"  Load       {FormatPercent(sample.CpuUsagePercent),8}");
        sb.AppendLine($"  Temp       {(sample.CpuTempC < 0 ? "N/A" : FormatTemp(sample.CpuTempC)),8}");
        sb.AppendLine($"  Cores      {sample.CpuPhysicalCores,8}  ({sample.CpuLogicalThreads} threads)");
        sb.AppendLine();
        sb.AppendLine($"── GPU ─────────────────────────");
        sb.AppendLine($"  Load       {FormatPercent(sample.GpuUsagePercent),8}");
        sb.AppendLine($"  Temp       {(sample.GpuTempC < 0 ? "N/A" : FormatTemp(sample.GpuTempC)),8}");
        sb.AppendLine($"  VRAM used  {(sample.GpuMemoryUsedGb < 0 ? "N/A" : FormatGb(sample.GpuMemoryUsedGb)),8}  / {(sample.GpuMemoryTotalGb < 0 ? "?" : FormatGb(sample.GpuMemoryTotalGb))}");
        sb.AppendLine($"  VRAM %     {FormatPercent(sample.GpuMemoryUsagePercent),8}");
        sb.AppendLine();
        sb.AppendLine($"── GPU RAW SENSORS ─────────────");
        sb.Append(_monitorService.GetGpuSensorDump());
        sb.AppendLine();
        sb.AppendLine($"── MEMORY ──────────────────────");
        sb.AppendLine($"  RAM used   {FormatGb(sample.RamUsedGb),8}  / {FormatGb(sample.RamTotalGb)}");
        sb.AppendLine($"  RAM %      {FormatPercent(sample.RamUsagePercent),8}");
        sb.AppendLine();
        sb.AppendLine($"── POWER ───────────────────────");
        sb.AppendLine($"  Total      {(sample.TotalPowerW < 0 ? "N/A" : FormatW(sample.TotalPowerW)),8}");
        sb.AppendLine();
        sb.AppendLine($"── NETWORK ─────────────────────");
        sb.AppendLine($"  Down       {sample.NetDownloadMBps,7:0.00} MB/s");
        sb.AppendLine($"  Up         {sample.NetUploadMBps,7:0.00} MB/s");
        sb.AppendLine();
        sb.AppendLine($"── DISKS ───────────────────────");
        if (sample.DiskUsages.Count == 0)
        {
            sb.AppendLine("  (no disk data)");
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

    private void OnSendTimerTick()
    {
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
        if (!_serialService.IsConnected || !_ackSeen)
        {
            return;
        }

        if (DateTime.UtcNow - _lastAckUtc > AckTimeout)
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
        _idleSecondsLabel.Text = T("settings.idleSeconds");
        _lowPowerIntervalLabel.Text = T("settings.lowPowerInterval");
        _cpuTempPrefLabel.Text = T("settings.cpuTempPref");
        _gpuTempPrefLabel.Text = T("settings.gpuTempPref");
        _saveSettingsButton.Text = T("settings.save");

        _lastSendTitleLabel.Text = T("status.lastSend");
        _lastAckTitleLabel.Text = T("status.lastAck");
        _sampleMsTitleLabel.Text = T("status.sampleMs");

        _trayOpenItem.Text = T("tray.open");
        _trayExitItem.Text = T("tray.exit");
        _trayIcon.Text = T("tray.title");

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
        Font = new Font("Consolas", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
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
                button.FlatAppearance.BorderColor = Color.FromArgb(0, 150, 170);
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 40, 55);
                button.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 25, 40);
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
            BorderColor = Color.FromArgb(0, 180, 200),
            CornerRadius = 16,
            Padding = padding,
            Margin = new Padding(0, 0, 0, 14)
        };
    }

    private static Label CreateSectionTitle(string text)
    {
        return new Label
        {
            AutoSize = true,
            Text = "> " + text,
            Font = new Font("Consolas", 10F, FontStyle.Bold),
            ForeColor = AccentColor,
            Margin = new Padding(0)
        };
    }

    private static Label CreateSectionSubtitle(string text)
    {
        return new Label
        {
            AutoSize = true,
            Text = text,
            Font = new Font("Consolas", 7.5F),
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

        label.Font = new Font("Consolas", 8F, FontStyle.Regular);
        label.ForeColor = SecondaryText;
        label.Margin = new Padding(0, 0, 0, 6);

        input.Width = width;
        input.Height = 34;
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

        label.Font = new Font("Consolas", 8F, FontStyle.Regular);
        label.ForeColor = SecondaryText;
        label.Margin = new Padding(0, 0, 0, 6);

        input.Width = width;
        input.Height = 34;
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

        label.Font = new Font("Consolas", 8F);
        label.ForeColor = SecondaryText;
        label.Margin = new Padding(0, 0, 0, 6);

        input.Dock = DockStyle.Top;
        input.Height = 34;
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
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = primary ? AccentColor : Color.FromArgb(0, 150, 170);
        button.BackColor = primary ? AccentColor : Color.FromArgb(5, 5, 15);
        button.ForeColor = primary ? Color.FromArgb(3, 3, 8) : AccentColor;
        button.Font = new Font("Consolas", 8.5F, primary ? FontStyle.Bold : FontStyle.Regular);
    }

    private static void StyleCheckBox(CheckBox checkBox)
    {
        checkBox.Font = new Font("Consolas", 8.5F);
        checkBox.ForeColor = ForeText;
        checkBox.Margin = new Padding(0, 0, 18, 8);
        checkBox.Padding = new Padding(0, 4, 0, 0);
        checkBox.UseVisualStyleBackColor = false;
        checkBox.BackColor = Color.Transparent;
    }

    private void PrepareTelemetryCard(TelemetryCard card)
    {
        card.Dock = DockStyle.Fill;
        card.Margin = new Padding(0);
        card.BackColor = CardBack;
    }

    private static Control WrapWithMargin(Control control)
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6),
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        control.Dock = DockStyle.Fill;
        host.Controls.Add(control);
        return host;
    }

    private RoundedPanel CreateMiniMetricPanel(Label titleLabel, Label valueLabel, SparklineGraph sparkline)
    {
        var panel = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            BorderColor = Color.FromArgb(0, 100, 130),
            BackColor = CardBack,
            Padding = new Padding(14, 12, 14, 12),
            Margin = new Padding(0)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        titleLabel.Margin = new Padding(0);
        titleLabel.ForeColor = SecondaryText;

        valueLabel.Margin = new Padding(0, 4, 0, 8);
        valueLabel.ForeColor = ForeText;

        sparkline.Dock = DockStyle.Fill;
        sparkline.BackColor = Color.Transparent;

        layout.Controls.Add(titleLabel, 0, 0);
        layout.Controls.Add(valueLabel, 0, 1);
        layout.Controls.Add(sparkline, 0, 2);

        panel.Controls.Add(layout);
        return panel;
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
                "settings.cpuTempPref" => "CPU temp sensor",
                "settings.gpuTempPref" => "GPU temp sensor",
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
            "settings.cpuTempPref" => "Senzor CPU teploty",
            "settings.gpuTempPref" => "Senzor GPU teploty",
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

    private static string FormatDisks(IReadOnlyList<DiskUsageSample> disks)
    {
        if (disks.Count == 0)
        {
            return "N/A";
        }

        var parts = new List<string>(disks.Count);
        for (int i = 0; i < disks.Count; i++)
        {
            DiskUsageSample disk = disks[i];
            parts.Add($"{disk.Label}:{disk.UsagePercent:0}%");
        }

        return string.Join("   ", parts);
    }

    private static string FormatVramSubtitle(HardwareSample sample)
    {
        if (sample.GpuMemoryUsedGb < 0f || sample.GpuMemoryTotalGb <= 0f)
        {
            return "VRAM data unavailable";
        }

        return $"{sample.GpuMemoryUsedGb:0.0} / {sample.GpuMemoryTotalGb:0.0} GB";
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