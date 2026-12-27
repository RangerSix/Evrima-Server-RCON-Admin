using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Services;
using Evrima_Server_RCON_Admin.Themes;
using Evrima_Server_RCON_Admin.Utilities;

namespace Evrima_Server_RCON_Admin;

public partial class Form1 : Form
{
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);
    private readonly LocalRconSettingsStore _settingsStore = new();
    private readonly ILocalRconSessionFactory _sessionFactory;
    private TextBox _portInput = new();
    private TextBox _passwordInput = new();
    private Label _statusLabel = new();
    private Button _connectButton = new();
    private int _configuredPort = LocalRconSettingsStore.DefaultPort;
    private ILocalRconSession? _activeSession;
    private CancellationTokenSource? _connectionAttempt;
    private Panel? _dashboardContent;
    private Label? _dashboardConnectionStatus;
    private Label? _dashboardPortStatus;
    private Label? _lastCommunicationStatus;
    private Label? _dashboardPlayerCount;
    private Label? _dashboardPageTitle;
    private Label? _playersResultStatus;
    private Label? _whitelistStatusLabel;
    private Label? _whitelistStatusDetails;
    private TextBox? _playerAdministrationReason;
    private TextBox? _whitelistIdentifierInput;
    private Button? _kickPlayerButton;
    private Button? _banPlayerButton;
    private Button? _whitelistEnableButton;
    private Button? _whitelistDisableButton;
    private Button? _whitelistRefreshButton;
    private Button? _whitelistAddButton;
    private Button? _whitelistRemoveButton;
    private Label? _sidebarConnectionStatus;
    private ComboBox? _messageRecipientPicker;
    private TextBox? _announcementInput;
    private TextBox? _directMessageInput;
    private TextBox? _saveNameInput;
    private TextBox? _activityOutput;
    private Label? _messagingStatus;
    private Label? _serverControlsStatus;
    private TableLayoutPanel? _serverControlsDetails;
    private Button? _messagingAnnouncementButton;
    private Button? _messagingDirectButton;
    private Button? _saveServerButton;
    private Button? _wipeCorpsesButton;
    private readonly List<ServerPlayer> _knownPlayers = [];
    private bool _messagingCommandInProgress;
    private readonly List<string> _activityHistory = [];
    private TableLayoutPanel? _serverDetailsTable;
    private DataGridView? _playerGrid;
    private PlayerAdministrationService? _playerAdministrationService;
    private WhitelistManagementService? _whitelistManagementService;
    private DataGridView? _whitelistActivityGrid;
    private readonly List<WhitelistActivityEntry> _whitelistActivityHistory = [];
    private WhitelistStatus _whitelistStatus = WhitelistStatus.Unavailable;
    private Button? _dashboardRefreshButton;
    private Button? _playersRefreshButton;
    private DateTimeOffset? _lastSuccessfulCommunication;
    private string _currentDashboardPage = "Dashboard";

    public Form1() : this(new EvrimaLocalRconSessionFactory())
    {
    }

    public Form1(ILocalRconSessionFactory sessionFactory)
    {
        InitializeComponent();
        _sessionFactory = sessionFactory;
        ConfigureWindow();
        BuildConnectionScreen();
        LoadPortSetting();
        FormClosing += async (_, _) =>
        {
            _connectionAttempt?.Cancel();
            await DisconnectSessionAsync();
        };
    }

    private void ConfigureWindow()
    {
        Text = "Evrima Server RCON Admin";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 650);
        ClientSize = new Size(1120, 760);
        BackColor = AppTheme.Background;
        ForeColor = AppTheme.PrimaryText;
        Font = AppTheme.BodyFont;
    }

    private void BuildConnectionScreen(string? message = null, Color? messageColor = null)
    {
        ResetControls();
        var root = CreateRootLayout();
        var sidebar = CreateSidebar("NOT CONNECTED");
        root.Controls.Add(sidebar, 0, 0);

        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Background,
            Padding = new Padding(38, 30, 38, 30)
        };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(main, 1, 0);

        var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = AppTheme.Background };
        heading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        heading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        heading.Controls.Add(new Label { Text = "Connect to the local server", AutoSize = true, Font = AppTheme.HeadingFont, ForeColor = AppTheme.PrimaryText }, 0, 0);
        heading.Controls.Add(new Label { Text = "RCON access is restricted to this computer.", AutoSize = true, ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 5, 0, 0) }, 0, 1);
        main.Controls.Add(heading, 0, 0);

        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = new Padding(26) };
        main.Controls.Add(card, 0, 1);
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9, BackColor = AppTheme.Panel, AutoScroll = true };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < fields.RowCount; row++)
        {
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
        card.Controls.Add(fields);

        var localHeader = new Label { Text = "LOCAL SERVER", AutoSize = true, ForeColor = AppTheme.Accent, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4) };
        fields.Controls.Add(localHeader, 0, 0);
        var endpoint = new Label { Text = EvrimaLocalRconSession.HostAddress, AutoSize = true, ForeColor = AppTheme.PrimaryText, Font = new Font("Consolas", 13F, FontStyle.Regular), Margin = new Padding(0, 0, 0, 16) };
        fields.Controls.Add(endpoint, 0, 1);

        _portInput = new TextBox { Text = LocalRconSettingsStore.DefaultPort.ToString(), MaxLength = 5 };
        AddField(fields, 2, "RCON port", _portInput);
        _passwordInput = new TextBox { UseSystemPasswordChar = true, MaxLength = 4096 };
        AddField(fields, 4, "RCON password", _passwordInput);

        _connectButton = CreateButton("Connect", 150);
        _connectButton.Click += async (_, _) => await ConnectAsync();
        fields.Controls.Add(_connectButton, 0, 6);
        _statusLabel = new Label
        {
            Text = message ?? "Not connected. Enter the RCON password to continue.",
            AutoSize = true,
            MaximumSize = new Size(720, 0),
            ForeColor = messageColor ?? AppTheme.SecondaryText,
            Margin = new Padding(0, 16, 0, 4)
        };
        fields.Controls.Add(_statusLabel, 0, 7);
        fields.Controls.Add(new Label
        {
            Text = "The password is never saved and is required each time you connect.",
            AutoSize = true,
            MaximumSize = new Size(720, 0),
            ForeColor = AppTheme.SecondaryText,
            Margin = new Padding(0, 5, 0, 0)
        }, 0, 8);
        Controls.Add(root);
    }

    private void BuildDashboard()
    {
        ResetControls();
        var root = CreateRootLayout();
        root.Controls.Add(CreateSidebar("CONNECTED", ShowDashboardPage, ShowPlayersPage, ShowMessagingPage, ShowServerControlsPage, ShowWhitelistPage), 0, 0);

        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Background,
            Padding = new Padding(38, 30, 38, 30)
        };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(main, 1, 0);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Background };
        _dashboardPageTitle = new Label { Text = "Dashboard", AutoSize = true, Font = AppTheme.HeadingFont, ForeColor = AppTheme.PrimaryText, Location = new Point(0, 0) };
        header.Controls.Add(_dashboardPageTitle);
        var disconnectButton = CreateButton("Disconnect", 140);
        disconnectButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        disconnectButton.Location = new Point(Math.Max(0, header.ClientSize.Width - disconnectButton.Width), 2);
        header.Resize += (_, _) => disconnectButton.Location = new Point(Math.Max(0, header.ClientSize.Width - disconnectButton.Width), 2);
        disconnectButton.Click += async (_, _) => await DisconnectAndReturnAsync();
        header.Controls.Add(disconnectButton);
        _dashboardRefreshButton = CreateButton("Refresh", 110);
        _dashboardRefreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _dashboardRefreshButton.Click += async (_, _) => await RefreshCurrentPageAsync();
        header.Controls.Add(_dashboardRefreshButton);
        header.Resize += (_, _) => _dashboardRefreshButton.Location = new Point(Math.Max(0, header.ClientSize.Width - disconnectButton.Width - _dashboardRefreshButton.Width - 12), 2);
        disconnectButton.Location = new Point(Math.Max(0, header.ClientSize.Width - disconnectButton.Width), 2);
        _dashboardRefreshButton.Location = new Point(Math.Max(0, header.ClientSize.Width - disconnectButton.Width - _dashboardRefreshButton.Width - 12), 2);
        main.Controls.Add(header, 0, 0);

        _dashboardContent = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Background, AutoScroll = true };
        main.Controls.Add(_dashboardContent, 0, 1);
        Controls.Add(root);
        ShowDashboardPage();
    }

    private static TableLayoutPanel CreateRootLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Background };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return root;
    }

    private Panel CreateSidebar(string status, Action? showDashboard = null, Action? showPlayers = null, Action? showMessaging = null, Action? showServerControls = null, Action? showWhitelist = null)
    {
        var sidebar = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Sidebar, Padding = new Padding(28, 38, 22, 24) };
        sidebar.Controls.Add(new Label
        {
            Text = "EVRIMA\nSERVER ADMIN",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 19F, FontStyle.Bold),
            ForeColor = AppTheme.PrimaryText,
            Location = new Point(0, 0)
        });
        sidebar.Controls.Add(new Panel { BackColor = AppTheme.Accent, Location = new Point(0, 93), Size = new Size(46, 4) });
        sidebar.Controls.Add(new Label { Text = "LOCAL SERVER\n127.0.0.1", AutoSize = true, ForeColor = AppTheme.SecondaryText, Location = new Point(0, 122) });
        _sidebarConnectionStatus = new Label { Text = $"●  {status}", AutoSize = true, ForeColor = status == "CONNECTED" ? AppTheme.Accent : AppTheme.SecondaryText, Location = new Point(0, 190), Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
        sidebar.Controls.Add(_sidebarConnectionStatus);
        if (showDashboard is not null && showPlayers is not null && showMessaging is not null && showServerControls is not null && showWhitelist is not null)
        {
            var dashboardButton = CreateNavigationButton("Dashboard", 238);
            dashboardButton.Click += (_, _) => showDashboard();
            sidebar.Controls.Add(dashboardButton);
            var playersButton = CreateNavigationButton("Players", 282);
            playersButton.Click += (_, _) => showPlayers();
            sidebar.Controls.Add(playersButton);
            var messagingButton = CreateNavigationButton("Messaging", 326);
            messagingButton.Click += (_, _) => ShowMessagingPage();
            sidebar.Controls.Add(messagingButton);
            var serverControlsButton = CreateNavigationButton("Server Controls", 370);
            serverControlsButton.Click += (_, _) => ShowServerControlsPage();
            sidebar.Controls.Add(serverControlsButton);
            var whitelistButton = CreateNavigationButton("Whitelist", 414);
            whitelistButton.Click += (_, _) => showWhitelist();
            sidebar.Controls.Add(whitelistButton);
        }
        return sidebar;
    }

    private static Button CreateNavigationButton(string text, int top)
    {
        var button = new Button
        {
            Text = text,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(0, top),
            Size = new Size(185, 38),
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Sidebar,
            ForeColor = AppTheme.PrimaryText,
            Font = AppTheme.BodyFont,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = AppTheme.Panel;
        return button;
    }

    private void ShowDashboardPage()
    {
        if (_dashboardContent is null)
        {
            return;
        }

        _currentDashboardPage = "Dashboard";
        _dashboardPageTitle!.Text = "Dashboard";
        _dashboardRefreshButton!.Text = "Refresh";
        ClearDashboardContent();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Background,
            Padding = new Padding(0, 0, 0, 12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _dashboardContent.Controls.Add(layout);

        var cards = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, BackColor = AppTheme.Background, Margin = new Padding(0, 0, 0, 16) };
        _dashboardConnectionStatus = AddInfoCard(cards, "CONNECTION", "Connected", AppTheme.Accent);
        _dashboardPortStatus = AddInfoCard(cards, "LOCAL RCON PORT", _configuredPort.ToString(System.Globalization.CultureInfo.InvariantCulture), AppTheme.PrimaryText);
        _lastCommunicationStatus = AddInfoCard(cards, "LAST SUCCESSFUL COMMUNICATION", FormatLastCommunication(), AppTheme.PrimaryText, 275);
        _dashboardPlayerCount = AddInfoCard(cards, "CURRENT PLAYERS", "Unavailable", AppTheme.PrimaryText);
        layout.Controls.Add(cards, 0, 0);

        layout.Controls.Add(new Label { Text = "Server information", AutoSize = true, Font = new Font("Segoe UI Semibold", 14F, FontStyle.Bold), ForeColor = AppTheme.PrimaryText, Margin = new Padding(0, 8, 0, 10) }, 0, 1);
        var serverPanel = new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = AppTheme.Panel, Padding = new Padding(18), MinimumSize = new Size(600, 100) };
        _serverDetailsTable = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = AppTheme.Panel };
        _serverDetailsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        _serverDetailsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 67));
        serverPanel.Controls.Add(_serverDetailsTable);
        layout.Controls.Add(serverPanel, 0, 2);
        AddServerDetailsUnavailable("Refresh to retrieve actual server details.");
        UpdateDashboardConnectionStatus();
    }

    private void ShowMessagingPage()
    {
        if (_dashboardContent is null)
        {
            return;
        }

        _currentDashboardPage = "Messaging";
        _dashboardPageTitle!.Text = "Messaging";
        _dashboardRefreshButton!.Text = "Refresh Recipients";
        ClearDashboardContent();
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 6, BackColor = AppTheme.Background, Padding = new Padding(0, 0, 0, 12) };
        _dashboardContent.Controls.Add(layout);

        layout.Controls.Add(CreateSectionTitle("Server announcement"), 0, 0);
        var announcementPanel = CreateSectionPanel();
        var announcementLayout = CreateContentLayout(4);
        announcementPanel.Controls.Add(announcementLayout);
        announcementLayout.Controls.Add(CreateFieldLabel("Announcement message"), 0, 0);
        _announcementInput = CreateTextInput(multiline: true);
        announcementLayout.Controls.Add(_announcementInput, 0, 1);
        _messagingAnnouncementButton = CreateButton("Send Announcement", 190);
        _messagingAnnouncementButton.Click += async (_, _) => await SendAnnouncementAsync();
        announcementLayout.Controls.Add(_messagingAnnouncementButton, 0, 2);
        layout.Controls.Add(announcementPanel, 0, 1);

        layout.Controls.Add(CreateSectionTitle("Direct message"), 0, 2);
        var directPanel = CreateSectionPanel();
        var directLayout = CreateContentLayout(6);
        directPanel.Controls.Add(directLayout);
        directLayout.Controls.Add(CreateFieldLabel("Recipient (from current player list)"), 0, 0);
        _messageRecipientPicker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DataSource = _knownPlayers.ToList(), DisplayMember = nameof(ServerPlayer.DisplayName), ValueMember = nameof(ServerPlayer.PlayerId) };
        _messageRecipientPicker.BackColor = AppTheme.Sidebar;
        _messageRecipientPicker.ForeColor = AppTheme.PrimaryText;
        _messageRecipientPicker.Font = AppTheme.BodyFont;
        _messageRecipientPicker.Dock = DockStyle.Top;
        _messageRecipientPicker.Height = 36;
        _messageRecipientPicker.Margin = new Padding(0, 0, 0, 8);
        directLayout.Controls.Add(_messageRecipientPicker, 0, 1);
        directLayout.Controls.Add(CreateFieldLabel("Message"), 0, 2);
        _directMessageInput = CreateTextInput(multiline: true);
        directLayout.Controls.Add(_directMessageInput, 0, 3);
        _messagingDirectButton = CreateButton("Send Direct Message", 205);
        _messagingDirectButton.Click += async (_, _) => await SendDirectMessageAsync();
        directLayout.Controls.Add(_messagingDirectButton, 0, 4);
        _messageRecipientPicker.SelectedIndexChanged += (_, _) => UpdateDirectMessageButton();
        var recipientRefresh = CreateSecondaryButton("Refresh recipients", 170);
        recipientRefresh.Click += async (_, _) => await RefreshRecipientsAsync();
        directLayout.Controls.Add(recipientRefresh, 0, 5);
        layout.Controls.Add(directPanel, 0, 3);

        _messagingStatus = new Label { Text = "RCON command responses are shown as received; friendly client messages are not proof of server-side delivery.", AutoSize = true, MaximumSize = new Size(800, 0), ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 12, 0, 8) };
        layout.Controls.Add(_messagingStatus, 0, 4);
        _activityOutput = CreateActivityOutput();
        _activityOutput.Text = string.Join(Environment.NewLine, _activityHistory);
        layout.Controls.Add(_activityOutput, 0, 5);
        UpdateDirectMessageButton();
        UpdateDashboardConnectionStatus();
    }

    private void ShowServerControlsPage()
    {
        if (_dashboardContent is null)
        {
            return;
        }

        _currentDashboardPage = "Server Controls";
        _dashboardPageTitle!.Text = "Server Controls";
        _dashboardRefreshButton!.Text = "Refresh Details";
        ClearDashboardContent();
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 8, BackColor = AppTheme.Background, Padding = new Padding(0, 0, 0, 12) };
        _dashboardContent.Controls.Add(layout);
        layout.Controls.Add(CreateSectionTitle("Server details"), 0, 0);
        var detailsPanel = CreateSectionPanel();
        _serverControlsDetails = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = AppTheme.Panel };
        _serverControlsDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        _serverControlsDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 67));
        detailsPanel.Controls.Add(_serverControlsDetails);
        layout.Controls.Add(detailsPanel, 0, 1);

        layout.Controls.Add(CreateSectionTitle("Save server data"), 0, 2);
        var savePanel = CreateSectionPanel();
        var saveLayout = CreateContentLayout(3);
        savePanel.Controls.Add(saveLayout);
        saveLayout.Controls.Add(CreateFieldLabel("Optional backup name (letters, numbers, - or _)"), 0, 0);
        _saveNameInput = CreateTextInput();
        saveLayout.Controls.Add(_saveNameInput, 0, 1);
        _saveServerButton = CreateButton("Save Server Data", 190);
        _saveServerButton.Click += async (_, _) => await SaveServerAsync();
        saveLayout.Controls.Add(_saveServerButton, 0, 2);
        layout.Controls.Add(savePanel, 0, 3);

        layout.Controls.Add(CreateSectionTitle("Destructive action"), 0, 4);
        var wipePanel = CreateSectionPanel();
        var wipeLayout = CreateContentLayout(2);
        wipePanel.Controls.Add(wipeLayout);
        wipeLayout.Controls.Add(new Label { Text = "Wiping corpses cannot be undone.", AutoSize = true, ForeColor = AppTheme.Warning, Margin = new Padding(0, 0, 0, 8) }, 0, 0);
        _wipeCorpsesButton = CreateDangerButton("Wipe Corpses", 160);
        _wipeCorpsesButton.Click += async (_, _) => await WipeCorpsesAsync();
        wipeLayout.Controls.Add(_wipeCorpsesButton, 0, 1);
        layout.Controls.Add(wipePanel, 0, 5);

        _serverControlsStatus = new Label { Text = "Refresh to request live server details. Command results below are package responses and may not confirm server-side operations.", AutoSize = true, MaximumSize = new Size(800, 0), ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 12, 0, 8) };
        layout.Controls.Add(_serverControlsStatus, 0, 6);
        _activityOutput = CreateActivityOutput();
        _activityOutput.Text = string.Join(Environment.NewLine, _activityHistory);
        layout.Controls.Add(_activityOutput, 0, 7);
        UpdateDashboardConnectionStatus();
    }

    private async void ShowWhitelistPage()
    {
        if (_dashboardContent is null)
        {
            return;
        }

        _currentDashboardPage = "Whitelist";
        _dashboardPageTitle!.Text = "Whitelist";
        _dashboardRefreshButton!.Text = "Refresh Status";
        ClearDashboardContent();

        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 6, BackColor = AppTheme.Background, Padding = new Padding(0, 0, 0, 12) };
        _dashboardContent.Controls.Add(layout);

        layout.Controls.Add(CreateSectionTitle("Whitelist status"), 0, 0);
        var statusPanel = CreateSectionPanel();
        var statusLayout = CreateContentLayout(3);
        statusPanel.Controls.Add(statusLayout);
        var statusRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, BackColor = AppTheme.Panel, Margin = new Padding(0, 0, 0, 8) };
        statusRow.Controls.Add(CreateFieldLabel("Current status:"));
        _whitelistStatusLabel = new Label { Text = "Unavailable", AutoSize = true, ForeColor = AppTheme.Warning, Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold), Margin = new Padding(6, 4, 0, 6) };
        _whitelistStatus = WhitelistStatus.Unavailable;
        statusRow.Controls.Add(_whitelistStatusLabel);
        statusLayout.Controls.Add(statusRow, 0, 0);
        _whitelistStatusDetails = new Label { Text = "Refresh status to retrieve the ServerDetails whitelist setting.", AutoSize = true, MaximumSize = new Size(800, 0), ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 0, 0, 8) };
        statusLayout.Controls.Add(_whitelistStatusDetails, 0, 1);
        var statusButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, BackColor = AppTheme.Panel, Margin = new Padding(0) };
        _whitelistEnableButton = CreateButton("Enable Whitelist", 170);
        _whitelistEnableButton.Click += async (_, _) => await SetWhitelistEnabledAsync(true);
        _whitelistDisableButton = CreateSecondaryButton("Disable Whitelist", 170);
        _whitelistDisableButton.Click += async (_, _) => await SetWhitelistEnabledAsync(false);
        _whitelistRefreshButton = CreateSecondaryButton("Refresh Status", 150);
        _whitelistRefreshButton.Click += async (_, _) => await RefreshWhitelistStatusAsync(recordActivity: true);
        statusButtons.Controls.Add(_whitelistEnableButton);
        statusButtons.Controls.Add(_whitelistDisableButton);
        statusButtons.Controls.Add(_whitelistRefreshButton);
        statusLayout.Controls.Add(statusButtons, 0, 2);
        layout.Controls.Add(statusPanel, 0, 1);

        layout.Controls.Add(CreateSectionTitle("Player management"), 0, 2);
        var playerPanel = CreateSectionPanel();
        var playerLayout = CreateContentLayout(3);
        playerPanel.Controls.Add(playerLayout);
        playerLayout.Controls.Add(CreateFieldLabel("Player identifier (EOS or Steam ID)"), 0, 0);
        _whitelistIdentifierInput = CreateTextInput(maxLength: 128);
        playerLayout.Controls.Add(_whitelistIdentifierInput, 0, 1);
        var playerButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, BackColor = AppTheme.Panel, Margin = new Padding(0) };
        _whitelistAddButton = CreateButton("Add to Whitelist", 175);
        _whitelistAddButton.Click += async (_, _) => await ChangeWhitelistPlayerAsync(add: true);
        _whitelistRemoveButton = CreateSecondaryButton("Remove from Whitelist", 205);
        _whitelistRemoveButton.Click += async (_, _) => await ChangeWhitelistPlayerAsync(add: false);
        playerButtons.Controls.Add(_whitelistAddButton);
        playerButtons.Controls.Add(_whitelistRemoveButton);
        playerLayout.Controls.Add(playerButtons, 0, 2);
        layout.Controls.Add(playerPanel, 0, 3);

        layout.Controls.Add(CreateSectionTitle("Activity history"), 0, 4);
        _whitelistActivityGrid = CreateWhitelistActivityGrid();
        _whitelistActivityGrid.DataSource = new BindingSource { DataSource = _whitelistActivityHistory.ToList() };
        layout.Controls.Add(_whitelistActivityGrid, 0, 5);
        UpdateWhitelistControlsEnabled(processing: false);
        await RefreshWhitelistStatusAsync(recordActivity: false);
    }

    private static DataGridView CreateWhitelistActivityGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = 240,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.Sidebar,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.Sidebar;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.PrimaryText;
        grid.DefaultCellStyle.BackColor = AppTheme.Panel;
        grid.DefaultCellStyle.ForeColor = AppTheme.PrimaryText;
        grid.DefaultCellStyle.SelectionBackColor = AppTheme.Sidebar;
        grid.DefaultCellStyle.SelectionForeColor = AppTheme.PrimaryText;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Timestamp", DataPropertyName = nameof(WhitelistActivityEntry.Timestamp), FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Action", DataPropertyName = nameof(WhitelistActivityEntry.Action), FillWeight = 80 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Player identifier", DataPropertyName = nameof(WhitelistActivityEntry.PlayerIdentifier), FillWeight = 100 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "RCON response", DataPropertyName = nameof(WhitelistActivityEntry.RconResponse), FillWeight = 130, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Error information", DataPropertyName = nameof(WhitelistActivityEntry.ErrorInformation), FillWeight = 110, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });
        return grid;
    }

    private async Task RefreshWhitelistStatusAsync(bool recordActivity)
    {
        var session = _activeSession;
        if (session?.IsConnected != true || _whitelistManagementService is null)
        {
            SetWhitelistStatus(WhitelistStatus.Unavailable);
            SetWhitelistStatusDetails("Unavailable: connect to the local RCON server to retrieve whitelist status.", AppTheme.Warning);
            if (recordActivity)
            {
                AppendWhitelistActivity("Refresh Status", null, "No RCON response received.", "The local RCON session is disconnected.");
            }
            UpdateWhitelistControlsEnabled(processing: false);
            return;
        }

        UpdateWhitelistControlsEnabled(processing: true);
        SetWhitelistStatusDetails("Refreshing status from ServerDetails…", AppTheme.SecondaryText);
        try
        {
            var result = await _whitelistManagementService.RefreshStatusAsync(CancellationToken.None);
            if (session != _activeSession)
            {
                return;
            }
            SetWhitelistStatus(result.Status);
            SetWhitelistStatusDetails(result.Response, result.Status == WhitelistStatus.Unavailable ? AppTheme.Warning : AppTheme.SecondaryText);
            if (recordActivity)
            {
                AppendWhitelistActivity("Refresh Status", null, result.Response, result.Status == WhitelistStatus.Unavailable ? "Whitelist setting was missing or unrecognized." : null);
            }
            _lastSuccessfulCommunication = DateTimeOffset.Now;
        }
        catch (Exception exception) when (IsRconQueryException(exception))
        {
            if (session != _activeSession)
            {
                return;
            }
            SetWhitelistStatus(WhitelistStatus.Unavailable);
            var error = GetQueryError(exception, "whitelist status");
            SetWhitelistStatusDetails(error, AppTheme.Warning);
            if (recordActivity)
            {
                AppendWhitelistActivity("Refresh Status", null, "No usable ServerDetails response.", error);
            }
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateLastCommunicationLabel();
                UpdateDashboardConnectionStatus();
                UpdateWhitelistControlsEnabled(processing: false);
            }
        }
    }

    private async Task SetWhitelistEnabledAsync(bool enabled)
    {
        var service = _whitelistManagementService;
        var session = _activeSession;
        var action = enabled ? "Enable Whitelist" : "Disable Whitelist";
        if (session?.IsConnected != true || service is null)
        {
            SetWhitelistStatus(WhitelistStatus.Unavailable);
            SetWhitelistStatusDetails("Unavailable: reconnect before changing whitelist settings.", AppTheme.Warning);
            AppendWhitelistActivity(action, null, "No RCON response received.", "The local RCON session is disconnected.");
            UpdateWhitelistControlsEnabled(processing: false);
            return;
        }

        UpdateWhitelistControlsEnabled(processing: true);
        try
        {
            var result = await service.SetEnabledAsync(
                enabled,
                () => Task.FromResult(MessageBox.Show(
                    this,
                    enabled
                        ? "Warning: enabling the whitelist may restrict player access to the server. Continue?"
                        : "Disabling the whitelist may allow players not on the list to join. Continue?",
                    $"Confirm {action}",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) == DialogResult.Yes),
                CancellationToken.None);

            if (result.WasCancelled)
            {
                AppendWhitelistActivity(action, null, "No RCON command was sent.", "Confirmation cancelled.");
                SetWhitelistStatusDetails($"{action} cancelled; no command was sent.", AppTheme.SecondaryText);
                return;
            }

            if (session != _activeSession)
            {
                AppendWhitelistActivity(action, null, result.CommandResponse ?? "No confirming response received.", "Disconnected before the result was confirmed.");
                return;
            }

            SetWhitelistStatus(result.Status);
            var expectedStatus = enabled ? WhitelistStatus.Enabled : WhitelistStatus.Disabled;
            var statusMessage = result.Confirmed
                ? $"{(enabled ? "Enabled" : "Disabled")} state confirmed by ServerDetails."
                : result.Status == WhitelistStatus.Unavailable
                    ? $"{action} was not confirmed. Whitelist status is unavailable."
                    : $"{action} was not confirmed. ServerDetails reports {result.Status}.";
            SetWhitelistStatusDetails(statusMessage, result.Confirmed ? AppTheme.Accent : AppTheme.Warning);

            var error = result.ErrorInformation ?? (!result.Confirmed ? $"Expected {expectedStatus}; current status is {result.Status}." : null);
            var response = string.Join(Environment.NewLine, new[] { result.CommandResponse, result.StatusResponse }.Where(value => !string.IsNullOrWhiteSpace(value)));
            AppendWhitelistActivity(action, null, response, error);
            if (result.CommandResponse is not null)
            {
                _lastSuccessfulCommunication = DateTimeOffset.Now;
            }
        }
        catch (Exception exception) when (IsRconQueryException(exception) || exception is ArgumentException or InvalidOperationException)
        {
            if (session != _activeSession)
            {
                AppendWhitelistActivity(action, null, "No confirming response received.", "Disconnected before the result was confirmed.");
                return;
            }
            SetWhitelistStatus(WhitelistStatus.Unavailable);
            var error = exception is ArgumentException or InvalidOperationException ? exception.Message : GetQueryError(exception, action);
            SetWhitelistStatusDetails($"{action} was not confirmed. {error}", AppTheme.Error);
            var response = exception is ArgumentException or InvalidOperationException or LocalRconCommandNotSentException ? "No RCON command was sent." : "No confirming response received.";
            AppendWhitelistActivity(action, null, response, error);
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateLastCommunicationLabel();
                UpdateDashboardConnectionStatus();
                UpdateWhitelistControlsEnabled(processing: false);
            }
        }
    }

    private async Task ChangeWhitelistPlayerAsync(bool add)
    {
        var service = _whitelistManagementService;
        var identifier = _whitelistIdentifierInput?.Text;
        var normalizedIdentifier = identifier?.Trim();
        var action = add ? "Add to Whitelist" : "Remove from Whitelist";
        if (!EvrimaCommandInputValidator.TryValidateWhitelistIdentifier(identifier, out normalizedIdentifier, out var validationError))
        {
            SetWhitelistStatusDetails(validationError, AppTheme.Warning);
            AppendWhitelistActivity(action, identifier, "No RCON command was sent.", validationError);
            return;
        }

        var session = _activeSession;
        if (session?.IsConnected != true || service is null)
        {
            SetWhitelistStatus(WhitelistStatus.Unavailable);
            SetWhitelistStatusDetails("Unavailable: reconnect before changing whitelist members.", AppTheme.Warning);
            AppendWhitelistActivity(action, normalizedIdentifier, "No RCON response received.", "The local RCON session is disconnected.");
            UpdateWhitelistControlsEnabled(processing: false);
            return;
        }

        try
        {
            UpdateWhitelistControlsEnabled(processing: true);
            string? commandResponse = null;
            string? commandError = null;
            try
            {
                commandResponse = add
                    ? await service.AddIdentifierAsync(
                        normalizedIdentifier,
                        () => Task.FromResult(MessageBox.Show(
                            this,
                            $"Add player identifier {normalizedIdentifier} to the whitelist?",
                            "Confirm Add to Whitelist",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning) == DialogResult.Yes),
                        CancellationToken.None)
                    : await service.RemoveIdentifierAsync(
                        normalizedIdentifier,
                        () => Task.FromResult(MessageBox.Show(
                            this,
                            $"Remove player identifier {normalizedIdentifier} from the whitelist? Removing it may prevent this player from joining while the whitelist is enabled.",
                            "Confirm Remove from Whitelist",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning) == DialogResult.Yes),
                        CancellationToken.None);
                if (commandResponse is null)
                {
                    AppendWhitelistActivity(action, normalizedIdentifier, "No RCON command was sent.", "Confirmation cancelled.");
                    SetWhitelistStatusDetails($"{action} cancelled; no command was sent.", AppTheme.SecondaryText);
                    return;
                }
                if (session == _activeSession)
                {
                    _lastSuccessfulCommunication = DateTimeOffset.Now;
                }
            }
            catch (Exception exception) when (IsRconQueryException(exception) || exception is ArgumentException or InvalidOperationException or OperationCanceledException)
            {
                commandError = exception is ArgumentException or InvalidOperationException ? exception.Message : GetQueryError(exception, action);
            }

            var statusRefresh = await TryRefreshWhitelistStatusAsync(session, service);
            var response = string.Join(Environment.NewLine, new[] { commandResponse, statusRefresh.Result?.Response }.Where(value => !string.IsNullOrWhiteSpace(value)));
            var error = commandError ?? statusRefresh.Error;
            if (session != _activeSession)
            {
                AppendWhitelistActivity(action, normalizedIdentifier, response.Length == 0 ? "No RCON response received." : response, error);
                return;
            }
            var detail = commandError is not null
                ? $"{action} was not confirmed. {commandError}"
                : statusRefresh.Error is not null
                    ? $"RCON response received; whitelist status refresh failed. {statusRefresh.Error}"
                    : "RCON response received. Membership changes are not independently confirmed by ServerDetails.";
            SetWhitelistStatusDetails(detail, commandError is null && statusRefresh.Error is null ? AppTheme.Warning : AppTheme.Error);
            AppendWhitelistActivity(action, normalizedIdentifier, response.Length == 0 ? "No RCON response received." : response, error);
            UpdateLastCommunicationLabel();
            UpdateDashboardConnectionStatus();
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateWhitelistControlsEnabled(processing: false);
            }
        }
    }

    private async Task<(WhitelistStatusResult? Result, string? Error)> TryRefreshWhitelistStatusAsync(ILocalRconSession session, WhitelistManagementService service)
    {
        const string disconnected = "Unavailable: disconnected before the whitelist status could be refreshed.";
        if (session != _activeSession)
        {
            return (null, disconnected);
        }

        try
        {
            var result = await service.RefreshStatusAsync(CancellationToken.None);
            if (session != _activeSession)
            {
                return (null, disconnected);
            }
            SetWhitelistStatus(result.Status);
            if (result.Status == WhitelistStatus.Unavailable)
            {
                return (result, "ServerDetails did not include a recognizable whitelist value.");
            }

            return (result, null);
        }
        catch (Exception exception) when (IsRconQueryException(exception))
        {
            if (session != _activeSession)
            {
                return (null, disconnected);
            }
            SetWhitelistStatus(WhitelistStatus.Unavailable);
            return (null, GetQueryError(exception, "whitelist status"));
        }
    }

    private void SetWhitelistStatus(WhitelistStatus status)
    {
        _whitelistStatus = status;
        if (_whitelistStatusLabel is not null)
        {
            _whitelistStatusLabel.Text = status.ToString();
            _whitelistStatusLabel.ForeColor = status switch
            {
                WhitelistStatus.Enabled => AppTheme.Accent,
                WhitelistStatus.Disabled => AppTheme.PrimaryText,
                _ => AppTheme.Warning
            };
        }
    }

    private void SetWhitelistStatusDetails(string message, Color color)
    {
        if (_whitelistStatusDetails is not null)
        {
            _whitelistStatusDetails.Text = message;
            _whitelistStatusDetails.ForeColor = color;
        }
    }

    private void UpdateWhitelistControlsEnabled(bool processing)
    {
        var enabled = !processing && _activeSession?.IsConnected == true;
        if (_whitelistRefreshButton is not null)
        {
            _whitelistRefreshButton.Enabled = enabled;
        }
        if (_whitelistEnableButton is not null)
        {
            _whitelistEnableButton.Enabled = enabled && _whitelistStatus != WhitelistStatus.Enabled;
        }
        if (_whitelistDisableButton is not null)
        {
            _whitelistDisableButton.Enabled = enabled && _whitelistStatus != WhitelistStatus.Disabled;
        }
        if (_whitelistAddButton is not null)
        {
            _whitelistAddButton.Enabled = enabled;
        }
        if (_whitelistRemoveButton is not null)
        {
            _whitelistRemoveButton.Enabled = enabled;
        }
        if (_whitelistIdentifierInput is not null)
        {
            _whitelistIdentifierInput.Enabled = enabled;
        }
        if (_currentDashboardPage == "Whitelist" && _dashboardRefreshButton is not null)
        {
            _dashboardRefreshButton.Enabled = enabled;
        }
    }

    private void AppendWhitelistActivity(string action, string? playerIdentifier, string response, string? error)
    {
        var entry = new WhitelistActivityEntry(
            DateTimeOffset.Now.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
            action,
            playerIdentifier,
            RedactWhitelistSensitiveText(response),
            string.IsNullOrWhiteSpace(error) ? null : RedactWhitelistSensitiveText(error));
        _whitelistActivityHistory.Insert(0, entry);
        if (_whitelistActivityGrid is not null)
        {
            _whitelistActivityGrid.DataSource = new BindingSource { DataSource = _whitelistActivityHistory.ToList() };
        }
    }

    private static string RedactWhitelistSensitiveText(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(
            text,
            @"(?i)(\b(?:server\s*)?password\s*[:=]\s*)[^,\r\n]*",
            "$1[redacted]");
    }

    private static Label CreateSectionTitle(string title)
    {
        return new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI Semibold", 14F, FontStyle.Bold), ForeColor = AppTheme.PrimaryText, Margin = new Padding(0, 8, 0, 10) };
    }

    private static Panel CreateSectionPanel()
    {
        return new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = AppTheme.Panel, Padding = new Padding(18), Margin = new Padding(0, 0, 0, 12) };
    }

    private static TableLayoutPanel CreateContentLayout(int rows)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = rows, BackColor = AppTheme.Panel };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < rows; index++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
        return layout;
    }

    private static Label CreateFieldLabel(string text)
    {
        return new Label { Text = text, AutoSize = true, ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 6, 0, 5) };
    }

    private static TextBox CreateTextInput(bool multiline = false, int maxLength = 500)
    {
        return new TextBox
        {
            BackColor = AppTheme.Sidebar,
            ForeColor = AppTheme.PrimaryText,
            Font = AppTheme.BodyFont,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Top,
            Height = multiline ? 76 : 36,
            Multiline = multiline,
            MaxLength = maxLength,
            ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
            Margin = new Padding(0, 0, 0, 8)
        };
    }

    private static TextBox CreateActivityOutput()
    {
        return new TextBox
        {
            Dock = DockStyle.Top,
            Height = 150,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = AppTheme.Sidebar,
            ForeColor = AppTheme.PrimaryText,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9.5F),
            Margin = new Padding(0, 0, 0, 14)
        };
    }

    private static Button CreateSecondaryButton(string text, int width)
    {
        var button = CreateButton(text, width);
        button.BackColor = AppTheme.Sidebar;
        button.FlatAppearance.MouseOverBackColor = AppTheme.Panel;
        return button;
    }

    private static Button CreateDangerButton(string text, int width)
    {
        var button = CreateButton(text, width);
        button.BackColor = AppTheme.Error;
        button.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#E57373");
        return button;
    }

    private async Task RefreshRecipientsAsync()
    {
        var session = _activeSession;
        _knownPlayers.Clear();
        if (_messageRecipientPicker is not null)
        {
            _messageRecipientPicker.DataSource = null;
            UpdateDirectMessageButton();
        }
        if (session is null || !session.IsConnected)
        {
            SetPageStatus("Disconnected. Reconnect before retrieving recipients.", AppTheme.Error);
            return;
        }

        try
        {
            var players = await session.GetPlayerListAsync(CancellationToken.None);
            if (session != _activeSession)
            {
                return;
            }

            // A lone player is unambiguous. Otherwise names need confirming against GetPlayerData, which pairs each with its identifier.
            if (players.Any(player => !player.IsIdentityResolved))
            {
                try
                {
                    var details = await session.GetPlayerDataAsync(CancellationToken.None);
                    if (session != _activeSession)
                    {
                        return;
                    }
                    players = PlayerListDisplayData.MergeDetails(players, details);
                }
                catch (Exception ex) when (IsRconQueryException(ex))
                {
                    if (session != _activeSession)
                    {
                        return;
                    }
                    players = PlayerListDisplayData.MergeDetails(players, []);
                }
            }

            _knownPlayers.Clear();
            // Show the identifier when a name alone would not say which player is selected.
            _knownPlayers.AddRange(players.Select(player => player with { ShowIdentifier = players.Count(other => other.PlayerName == player.PlayerName) > 1 }));
            if (_messageRecipientPicker is not null)
            {
                _messageRecipientPicker.DataSource = null;
                _messageRecipientPicker.DataSource = _knownPlayers.ToList();
                _messageRecipientPicker.DisplayMember = nameof(ServerPlayer.DisplayName);
                _messageRecipientPicker.ValueMember = nameof(ServerPlayer.PlayerId);
                UpdateDirectMessageButton();
            }
            _lastSuccessfulCommunication = DateTimeOffset.Now;
            UpdateLastCommunicationLabel();
            var unresolved = DescribeUnresolved(players);
            SetPageStatus(
                players.Count == 0 ? "No connected players were returned by the server." : $"Loaded {players.Count} recipient(s) from the current player list.{unresolved}",
                unresolved.Length == 0 ? AppTheme.SecondaryText : AppTheme.Warning);
        }
        catch (Exception ex) when (IsRconQueryException(ex))
        {
            if (session != _activeSession)
            {
                return;
            }
            SetPageStatus(GetQueryError(ex, "recipient list"), AppTheme.Error);
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateDashboardConnectionStatus();
            }
        }
    }

    private async Task SendAnnouncementAsync()
    {
        if (_announcementInput is null)
        {
            SetPageStatus("Enter a valid announcement.", AppTheme.Warning);
            return;
        }
        if (!EvrimaCommandInputValidator.TryValidateAnnouncement(_announcementInput.Text, out var error))
        {
            SetPageStatus(error, AppTheme.Warning);
            return;
        }

        var message = _announcementInput.Text.Trim();
        await RunMessagingCommandAsync("Announce", () => _activeSession!.AnnounceAsync(message, CancellationToken.None));
    }

    private async Task SendDirectMessageAsync()
    {
        if (_messageRecipientPicker?.SelectedItem is not ServerPlayer recipient)
        {
            SetPageStatus("Refresh the player list and select a recipient first.", AppTheme.Warning);
            return;
        }
        if (!EvrimaCommandInputValidator.TryValidatePlayerTarget(recipient, out var targetError))
        {
            SetPageStatus(targetError, AppTheme.Warning);
            return;
        }
        if (_directMessageInput is null)
        {
            SetPageStatus("Enter a valid direct message.", AppTheme.Warning);
            return;
        }
        if (!EvrimaCommandInputValidator.TryValidateDirectMessage(_directMessageInput.Text, out var error))
        {
            SetPageStatus(error, AppTheme.Warning);
            return;
        }

        var message = _directMessageInput.Text.Trim();
        await RunMessagingCommandAsync($"Direct message to {recipient.PlayerName} ({recipient.PlayerId})", () => _activeSession!.SendDirectMessageAsync(recipient.PlayerId, message, CancellationToken.None));
    }

    private async Task RunMessagingCommandAsync(string action, Func<Task<string>> operation)
    {
        if (_activeSession?.IsConnected != true)
        {
            SetPageStatus("Disconnected. Reconnect before sending a command.", AppTheme.Error);
            return;
        }

        _messagingCommandInProgress = true;
        if (_messagingAnnouncementButton is not null) _messagingAnnouncementButton.Enabled = false;
        UpdateDirectMessageButton();
        try
        {
            var response = await operation();
            _lastSuccessfulCommunication = DateTimeOffset.Now;
            AppendActivity(action, response);
            SetPageStatus("RCON response received. The client response does not independently confirm delivery.", AppTheme.Warning);
        }
        catch (Exception ex) when (IsRconQueryException(ex) || ex is ArgumentException)
        {
            SetPageStatus(ex is ArgumentException ? ex.Message : GetQueryError(ex, action), AppTheme.Error);
            AppendActivity(action, $"Request failed: {GetQueryError(ex, action)}");
        }
        finally
        {
            _messagingCommandInProgress = false;
            if (_messagingAnnouncementButton is not null) _messagingAnnouncementButton.Enabled = true;
            UpdateDirectMessageButton();
            UpdateLastCommunicationLabel();
            UpdateDashboardConnectionStatus();
        }
    }

    private void UpdateDirectMessageButton()
    {
        if (_messagingDirectButton is not null)
        {
            _messagingDirectButton.Enabled = !_messagingCommandInProgress && _activeSession?.IsConnected == true &&
                _messageRecipientPicker?.SelectedItem is ServerPlayer recipient &&
                EvrimaCommandInputValidator.TryValidatePlayerTarget(recipient, out _);
        }
    }

    private static string DescribeUnresolved(IReadOnlyList<ServerPlayer> players)
    {
        var count = players.Count(player => !player.IsIdentityResolved);
        return count == 0 ? string.Empty : $" {count} could not be matched to a name reliably; Kick, Ban and direct messages are disabled for them.";
    }

    private async Task RefreshServerControlsAsync()
    {
        var session = _activeSession;
        if (session?.IsConnected != true)
        {
            SetPageStatus("Disconnected. Reconnect before requesting server details.", AppTheme.Error);
            DisplayServerControlsDetails(null);
            return;
        }

        try
        {
            var details = await session.GetServerDetailsAsync(CancellationToken.None);
            if (session != _activeSession)
            {
                return;
            }
            _lastSuccessfulCommunication = DateTimeOffset.Now;
            DisplayServerControlsDetails(details);
            SetPageStatus("Server details refreshed from the live RCON response.", AppTheme.Accent);
        }
        catch (Exception ex) when (IsRconQueryException(ex))
        {
            if (session != _activeSession)
            {
                return;
            }
            DisplayServerControlsDetails(null);
            SetPageStatus(GetQueryError(ex, "server information"), AppTheme.Error);
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateLastCommunicationLabel();
                UpdateDashboardConnectionStatus();
            }
        }
    }

    private void DisplayServerControlsDetails(ServerDetailsSnapshot? details)
    {
        if (_serverControlsDetails is null)
        {
            return;
        }

        _serverControlsDetails.Controls.Clear();
        _serverControlsDetails.RowStyles.Clear();
        var fields = details?.Fields.ToArray() ?? [];
        _serverControlsDetails.RowCount = Math.Max(1, fields.Length);
        if (fields.Length == 0)
        {
            _serverControlsDetails.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _serverControlsDetails.Controls.Add(new Label { Text = "Server details unavailable. Use Refresh Details to try again.", AutoSize = true, ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 4, 0, 4) }, 0, 0);
            return;
        }

        for (var index = 0; index < fields.Length; index++)
        {
            _serverControlsDetails.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _serverControlsDetails.Controls.Add(CreateFieldLabel(GetServerDetailLabel(fields[index].Key)), 0, index);
            _serverControlsDetails.Controls.Add(new Label { Text = fields[index].Value, AutoSize = true, ForeColor = AppTheme.PrimaryText, MaximumSize = new Size(650, 0), Margin = new Padding(0, 5, 0, 5) }, 1, index);
        }
    }

    private async Task SaveServerAsync()
    {
        if (!EvrimaCommandInputValidator.TryValidateSaveName(_saveNameInput?.Text, out var saveName, out var error))
        {
            SetPageStatus(error, AppTheme.Warning);
            return;
        }
        await RunServerControlCommandAsync("Save", () => _activeSession!.SaveServerAsync(saveName, CancellationToken.None));
    }

    private async Task WipeCorpsesAsync()
    {
        var confirmation = MessageBox.Show(this, "This will permanently wipe corpses from the local game server. Continue?", "Confirm Wipe Corpses", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirmation != DialogResult.Yes)
        {
            return;
        }
        await RunServerControlCommandAsync("WipeCorpses", () => _activeSession!.WipeCorpsesAsync(CancellationToken.None));
    }

    private async Task RunServerControlCommandAsync(string commandName, Func<Task<string>> operation)
    {
        if (_activeSession?.IsConnected != true)
        {
            SetPageStatus("Disconnected. Reconnect before sending a server command.", AppTheme.Error);
            return;
        }

        if (_saveServerButton is not null) _saveServerButton.Enabled = false;
        if (_wipeCorpsesButton is not null) _wipeCorpsesButton.Enabled = false;
        try
        {
            var response = await operation();
            _lastSuccessfulCommunication = DateTimeOffset.Now;
            AppendActivity(commandName, response);
            SetPageStatus("RCON response received. The client response does not independently confirm the operation.", AppTheme.Warning);
        }
        catch (Exception ex) when (IsRconQueryException(ex) || ex is ArgumentException)
        {
            SetPageStatus(ex is ArgumentException ? ex.Message : GetQueryError(ex, commandName), AppTheme.Error);
            AppendActivity(commandName, $"Request failed: {GetQueryError(ex, commandName)}");
        }
        finally
        {
            if (_saveServerButton is not null) _saveServerButton.Enabled = true;
            if (_wipeCorpsesButton is not null) _wipeCorpsesButton.Enabled = true;
            UpdateLastCommunicationLabel();
            UpdateDashboardConnectionStatus();
        }
    }

    private void AppendActivity(string action, string response)
    {
        var entry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {action}\r\nRCON client response (not server-confirmed): {response}\r\n";
        _activityHistory.Add(entry);
        _activityOutput?.AppendText(entry + Environment.NewLine);
    }

    private void SetPageStatus(string message, Color color)
    {
        var label = _currentDashboardPage switch
        {
            "Messaging" => _messagingStatus,
            "Players" => _playersResultStatus,
            "Whitelist" => _whitelistStatusDetails,
            _ => _serverControlsStatus
        };
        if (label is not null)
        {
            label.Text = message;
            label.ForeColor = color;
        }
    }

    private void ShowPlayersPage()
    {
        if (_dashboardContent is null)
        {
            return;
        }

        _currentDashboardPage = "Players";
        _dashboardPageTitle!.Text = "Players";
        _dashboardRefreshButton!.Text = "Refresh Players";
        ClearDashboardContent();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = AppTheme.Background, Padding = new Padding(0, 0, 0, 12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        _dashboardContent.Controls.Add(layout);

        var administrationPanel = CreateSectionPanel();
        var administrationLayout = CreateContentLayout(4);
        administrationPanel.Controls.Add(administrationLayout);
        _playersResultStatus = new Label { Text = "Select Refresh Players to retrieve the live player list.", AutoSize = true, ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 0, 0, 4) };
        administrationLayout.Controls.Add(_playersResultStatus, 0, 0);
        administrationLayout.Controls.Add(CreateFieldLabel("Administrative reason (required)"), 0, 1);
        _playerAdministrationReason = CreateTextInput(maxLength: 250);
        administrationLayout.Controls.Add(_playerAdministrationReason, 0, 2);
        var actionButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, BackColor = AppTheme.Panel, Margin = new Padding(0) };
        _kickPlayerButton = CreateDangerButton("Kick Player", 140);
        _kickPlayerButton.Enabled = false;
        _kickPlayerButton.Click += async (_, _) => await ExecutePlayerAdministrationAsync(PlayerAdministrationAction.Kick);
        _banPlayerButton = CreateDangerButton("Ban Player", 140);
        _banPlayerButton.Enabled = false;
        _banPlayerButton.Click += async (_, _) => await ExecutePlayerAdministrationAsync(PlayerAdministrationAction.Ban);
        actionButtons.Controls.Add(_kickPlayerButton);
        actionButtons.Controls.Add(_banPlayerButton);
        administrationLayout.Controls.Add(actionButtons, 0, 3);
        layout.Controls.Add(administrationPanel, 0, 0);

        _playerGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.Sidebar,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        _playerGrid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.Sidebar;
        _playerGrid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.PrimaryText;
        _playerGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
        _playerGrid.DefaultCellStyle.BackColor = AppTheme.Panel;
        _playerGrid.DefaultCellStyle.ForeColor = AppTheme.PrimaryText;
        _playerGrid.DefaultCellStyle.SelectionBackColor = AppTheme.Sidebar;
        _playerGrid.DefaultCellStyle.SelectionForeColor = AppTheme.PrimaryText;
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PlayerName", HeaderText = "Player name", DataPropertyName = nameof(ServerPlayer.PlayerName), FillWeight = 90 });
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PlayerId", HeaderText = "Identifier", DataPropertyName = nameof(ServerPlayer.PlayerId), FillWeight = 125 });
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Dinosaur", HeaderText = "Dinosaur", DataPropertyName = nameof(ServerPlayer.Dinosaur), FillWeight = 100 });
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Growth", HeaderText = "Growth", DataPropertyName = nameof(ServerPlayer.GrowthDisplay), FillWeight = 55 });
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Health", HeaderText = "Health", DataPropertyName = nameof(ServerPlayer.HealthDisplay), FillWeight = 55 });
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stamina", HeaderText = "Stamina", DataPropertyName = nameof(ServerPlayer.StaminaDisplay), FillWeight = 55 });
        _playerGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Location", HeaderText = "Location", DataPropertyName = nameof(ServerPlayer.Location), FillWeight = 120 });
        _playerGrid.DataSource = new BindingSource { DataSource = new List<ServerPlayer>() };
        _playerGrid.SelectionChanged += (_, _) => UpdatePlayerAdministrationButtons();
        layout.Controls.Add(_playerGrid, 0, 1);

        _activityOutput = CreateActivityOutput();
        _activityOutput.Text = string.Join(Environment.NewLine, _activityHistory);
        layout.Controls.Add(_activityOutput, 0, 2);
        UpdateDashboardConnectionStatus();
    }

    private async Task RefreshCurrentPageAsync()
    {
        if (_currentDashboardPage == "Players")
        {
            await RefreshPlayersAsync();
        }
        else if (_currentDashboardPage == "Server Controls")
        {
            await RefreshServerControlsAsync();
        }
        else if (_currentDashboardPage == "Messaging")
        {
            await RefreshRecipientsAsync();
        }
        else if (_currentDashboardPage == "Whitelist")
        {
            await RefreshWhitelistStatusAsync(recordActivity: true);
        }
        else
        {
            await RefreshDashboardAsync();
        }
    }

    private async Task RefreshDashboardAsync()
    {
        var session = _activeSession;
        if (session is null || !session.IsConnected)
        {
            UpdateDashboardConnectionStatus();
            AddServerDetailsUnavailable("Unavailable: the local RCON session is disconnected.");
            _dashboardPlayerCount!.Text = "Unavailable";
            return;
        }

        SetRefreshEnabled(false);
        _dashboardConnectionStatus!.Text = "Connected";
        _dashboardPlayerCount!.Text = "Loading…";
        AddServerDetailsUnavailable("Loading live server information…");
        try
        {
            try
            {
                var details = await session.GetServerDetailsAsync(CancellationToken.None);
                if (session != _activeSession)
                {
                    return;
                }
                _lastSuccessfulCommunication = DateTimeOffset.Now;
                DisplayServerDetails(details);
            }
            catch (Exception ex) when (IsRconQueryException(ex))
            {
                if (session != _activeSession)
                {
                    return;
                }
                AddServerDetailsUnavailable(GetQueryError(ex, "server information"));
            }

            if (session.IsConnected)
            {
                try
                {
                    var players = await session.GetPlayerListAsync(CancellationToken.None);
                    if (session != _activeSession)
                    {
                        return;
                    }
                    _lastSuccessfulCommunication = DateTimeOffset.Now;
                    if (_currentDashboardPage == "Dashboard" && _dashboardPlayerCount is not null)
                    {
                        _dashboardPlayerCount.Text = players.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                catch (Exception ex) when (IsRconQueryException(ex))
                {
                    if (session != _activeSession)
                    {
                        return;
                    }
                    if (_currentDashboardPage == "Dashboard" && _dashboardPlayerCount is not null)
                    {
                        _dashboardPlayerCount.Text = "Unavailable";
                    }
                }
            }
            else if (_currentDashboardPage == "Dashboard" && _dashboardPlayerCount is not null)
            {
                _dashboardPlayerCount.Text = "Unavailable";
            }
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateLastCommunicationLabel();
                UpdateDashboardConnectionStatus();
                SetRefreshEnabled(true);
            }
        }
    }

    private async Task RefreshPlayersAsync()
    {
        var session = _activeSession;
        if (session is null || !session.IsConnected)
        {
            if (_playersResultStatus is not null)
            {
                _playersResultStatus.Text = "Unavailable: the local RCON session is disconnected.";
                _playersResultStatus.ForeColor = AppTheme.Error;
            }
            if (_playerGrid is not null)
            {
                _playerGrid.DataSource = new BindingSource { DataSource = new List<ServerPlayer>() };
            }
            UpdatePlayerAdministrationButtons();
            UpdateDashboardConnectionStatus();
            return;
        }

        SetRefreshEnabled(false);
        SetPlayerAdministrationButtonsEnabled(false);
        _playersResultStatus!.Text = "Retrieving players…";
        _playersResultStatus.ForeColor = AppTheme.SecondaryText;
        try
        {
            var players = await session.GetPlayerListAsync(CancellationToken.None);
            // Disconnecting disposes the session, so it must not be used or reported on after this.
            if (session != _activeSession)
            {
                return;
            }
            _lastSuccessfulCommunication = DateTimeOffset.Now;
            if (_currentDashboardPage == "Players" && _playerGrid is not null && _playersResultStatus is not null)
            {
                // Kick and Ban stay disabled until the names have been checked against the detailed data.
                _playerGrid.DataSource = new BindingSource { DataSource = players.Select(player => player with { IsIdentityResolved = false }).ToList() };
                _playerGrid.ClearSelection();
                _playersResultStatus.Text = players.Count == 0
                    ? "No players are currently connected."
                    : $"{players.Count} player(s) connected. Loading optional detailed data…";
                _playersResultStatus.ForeColor = AppTheme.PrimaryText;
            }

            IReadOnlyList<ServerPlayer> detailedPlayers = Array.Empty<ServerPlayer>();
            string? detailError = null;
            try
            {
                detailedPlayers = await session.GetPlayerDataAsync(CancellationToken.None);
                if (session != _activeSession)
                {
                    return;
                }
                _lastSuccessfulCommunication = DateTimeOffset.Now;
            }
            catch (Exception ex) when (IsRconQueryException(ex))
            {
                detailError = GetQueryError(ex, "detailed player data");
            }

            if (session != _activeSession)
            {
                return;
            }

            var displayPlayers = PlayerListDisplayData.MergeDetails(players, detailedPlayers);

            if (_currentDashboardPage == "Players" && _playerGrid is not null && _playersResultStatus is not null)
            {
                _playerGrid.DataSource = new BindingSource { DataSource = displayPlayers.ToList() };
                _playerGrid.ClearSelection();
                var unresolved = DescribeUnresolved(displayPlayers);
                _playersResultStatus.Text = players.Count == 0
                    ? "No players are currently connected."
                    : detailError is null
                        ? $"{players.Count} player(s) connected. Detailed data is shown where returned by the server.{unresolved}"
                        : $"{players.Count} player(s) connected. {detailError}{unresolved}";
                _playersResultStatus.ForeColor = detailError is null && unresolved.Length == 0 ? AppTheme.PrimaryText : AppTheme.Warning;
            }
        }
        catch (Exception ex) when (IsRconQueryException(ex))
        {
            if (session != _activeSession)
            {
                return;
            }
            if (_currentDashboardPage == "Players" && _playerGrid is not null && _playersResultStatus is not null)
            {
                _playerGrid.DataSource = new BindingSource { DataSource = new List<ServerPlayer>() };
                _playersResultStatus.Text = GetQueryError(ex, "player list");
                _playersResultStatus.ForeColor = AppTheme.Error;
            }
        }
        finally
        {
            if (session == _activeSession)
            {
                UpdateLastCommunicationLabel();
                UpdateDashboardConnectionStatus();
                SetRefreshEnabled(true);
                UpdatePlayerAdministrationButtons();
            }
        }
    }

    private async Task ExecutePlayerAdministrationAsync(PlayerAdministrationAction action)
    {
        var player = _playerGrid?.SelectedRows.Count > 0
            ? _playerGrid.SelectedRows[0].DataBoundItem as ServerPlayer
            : null;
        var reason = _playerAdministrationReason?.Text;
        var service = _playerAdministrationService;
        if (service is null)
        {
            SetPageStatus("Disconnected. Reconnect before using player administration.", AppTheme.Error);
            return;
        }

        SetPlayerAdministrationButtonsEnabled(false);
        var actionName = action.ToString();
        try
        {
            var response = await service.ExecuteAsync(
                action,
                player,
                reason,
                () => Task.FromResult(MessageBox.Show(
                    this,
                    $"Confirm {actionName.ToLowerInvariant()} of {player?.PlayerName} ({player?.PlayerId})?\r\n\r\nReason: {reason?.Trim()}",
                    $"Confirm {actionName} Player",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) == DialogResult.Yes),
                CancellationToken.None);

            if (response is null)
            {
                AppendActivity($"{actionName} confirmation cancelled for {player!.PlayerName} ({player.PlayerId})", "No RCON command was sent.");
                SetPageStatus($"{actionName} cancelled. No command was sent.", AppTheme.SecondaryText);
                return;
            }

            _lastSuccessfulCommunication = DateTimeOffset.Now;
            AppendActivity($"{actionName} {player!.PlayerName} ({player.PlayerId}); reason: {reason!.Trim()}", response);
            SetPageStatus("RCON response received. The response does not independently confirm the server-side action.", AppTheme.Warning);
        }
        catch (Exception ex) when (ex is LocalRconTimeoutException and not LocalRconCommandNotSentException
            or LocalRconConnectionException { ModerationAdapterInvoked: true })
        {
            const string message = "Outcome unknown. The server may have applied the action. Verify before retrying.";
            SetPageStatus(message, AppTheme.Warning);
            AppendActivity(ex is LocalRconConnectionException ? $"{actionName} connection lost" : $"{actionName} request timed out", message);
        }
        catch (Exception ex) when (IsRconQueryException(ex) || ex is ArgumentException or InvalidOperationException)
        {
            var error = ex is ArgumentException or InvalidOperationException ? ex.Message : GetQueryError(ex, actionName);
            SetPageStatus(error, AppTheme.Error);
            AppendActivity($"{actionName} request failed", error);
        }
        finally
        {
            UpdateLastCommunicationLabel();
            UpdateDashboardConnectionStatus();
            UpdatePlayerAdministrationButtons();
        }
    }

    private void UpdatePlayerAdministrationButtons()
    {
        var player = _playerGrid?.SelectedRows.Count > 0
            ? _playerGrid.SelectedRows[0].DataBoundItem as ServerPlayer
            : null;
        var validSelection = _activeSession?.IsConnected == true && player is not null &&
            EvrimaCommandInputValidator.TryValidatePlayerAdministration(player, "selection", out _, out _);
        if (_kickPlayerButton is not null)
        {
            _kickPlayerButton.Enabled = validSelection;
        }
        if (_banPlayerButton is not null)
        {
            _banPlayerButton.Enabled = validSelection;
        }
    }

    private void SetPlayerAdministrationButtonsEnabled(bool enabled)
    {
        if (_kickPlayerButton is not null)
        {
            _kickPlayerButton.Enabled = enabled;
        }
        if (_banPlayerButton is not null)
        {
            _banPlayerButton.Enabled = enabled;
        }
    }

    private static bool IsRconQueryException(Exception exception)
    {
        return exception is LocalRconConnectionException or LocalRconTimeoutException or LocalRconCommandException or
            FormatException or NotSupportedException or IOException or System.Net.Sockets.SocketException;
    }

    private static string GetQueryError(Exception exception, string subject)
    {
        return exception switch
        {
            LocalRconCommandNotSentException => $"Unavailable: the {subject} request was not sent because the connection was busy. Try again.",
            LocalRconTimeoutException => $"Unavailable: the {subject} request timed out.",
            LocalRconCommandException or NotSupportedException => $"Unavailable: the server does not provide a valid {subject} response.",
            LocalRconConnectionException => $"Unavailable: {exception.Message}",
            _ => $"Unavailable: the {subject} response was invalid."
        };
    }

    private Label AddInfoCard(FlowLayoutPanel parent, string title, string value, Color valueColor, int width = 205)
    {
        var card = new Panel { BackColor = AppTheme.Panel, Size = new Size(width, 104), Margin = new Padding(0, 0, 12, 12), Padding = new Padding(14) };
        card.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = AppTheme.SecondaryText, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Location = new Point(14, 14) });
        var valueLabel = new Label { Text = value, AutoSize = true, MaximumSize = new Size(width - 28, 0), ForeColor = valueColor, Font = new Font("Segoe UI Semibold", 14F, FontStyle.Bold), Location = new Point(14, 44) };
        card.Controls.Add(valueLabel);
        parent.Controls.Add(card);
        return valueLabel;
    }

    private void DisplayServerDetails(ServerDetailsSnapshot snapshot)
    {
        if (_serverDetailsTable is null)
        {
            return;
        }

        _serverDetailsTable.SuspendLayout();
        _serverDetailsTable.Controls.Clear();
        _serverDetailsTable.RowStyles.Clear();
        var displayFields = snapshot.Fields
            .OrderBy(field => GetServerDetailLabel(field.Key), StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        _serverDetailsTable.RowCount = displayFields.Length;
        for (var index = 0; index < displayFields.Length; index++)
        {
            _serverDetailsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _serverDetailsTable.Controls.Add(new Label { Text = GetServerDetailLabel(displayFields[index].Key), AutoSize = true, ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 5, 14, 5) }, 0, index);
            _serverDetailsTable.Controls.Add(new Label { Text = displayFields[index].Value, AutoSize = true, ForeColor = AppTheme.PrimaryText, MaximumSize = new Size(650, 0), Margin = new Padding(0, 5, 0, 5) }, 1, index);
        }
        _serverDetailsTable.ResumeLayout();
        if (displayFields.Length == 0)
        {
            AddServerDetailsUnavailable("The server did not return any displayable server details.");
        }
    }

    private void AddServerDetailsUnavailable(string message)
    {
        if (_serverDetailsTable is null)
        {
            return;
        }

        _serverDetailsTable.Controls.Clear();
        _serverDetailsTable.RowStyles.Clear();
        _serverDetailsTable.RowCount = 1;
        _serverDetailsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _serverDetailsTable.Controls.Add(new Label { Text = message, AutoSize = true, ForeColor = message.StartsWith("Unavailable", StringComparison.Ordinal) ? AppTheme.Warning : AppTheme.SecondaryText, MaximumSize = new Size(760, 0), Margin = new Padding(0, 4, 0, 4) }, 0, 0);
    }

    private static string GetServerDetailLabel(string key)
    {
        return key switch
        {
            "ServerName" => "Server name",
            "ServerMap" => "Map",
            "ServerMaxPlayers" => "Maximum players",
            "ServerCurrentPlayers" => "Current players",
            _ => System.Text.RegularExpressions.Regex.Replace(key.TrimStart('b'), "(?<!^)([A-Z])", " $1")
        };
    }

    private string FormatLastCommunication()
    {
        return _lastSuccessfulCommunication?.ToLocalTime().ToString("g") ?? "Not yet";
    }

    private void UpdateLastCommunicationLabel()
    {
        if (_lastCommunicationStatus is not null)
        {
            _lastCommunicationStatus.Text = FormatLastCommunication();
        }
    }

    private void UpdateDashboardConnectionStatus()
    {
        var connected = _activeSession?.IsConnected == true;
        // The sidebar exists on every page. Without a session, the connection screen keeps its own text.
        if (_activeSession is not null && _sidebarConnectionStatus is not null)
        {
            _sidebarConnectionStatus.Text = connected ? "●  CONNECTED" : "●  DISCONNECTED";
            _sidebarConnectionStatus.ForeColor = connected ? AppTheme.Accent : AppTheme.Error;
        }

        if (_dashboardConnectionStatus is null)
        {
            return;
        }

        _dashboardConnectionStatus.Text = connected ? "Connected" : "Disconnected";
        _dashboardConnectionStatus.ForeColor = connected ? AppTheme.Accent : AppTheme.Error;
        _dashboardPortStatus!.Text = _configuredPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void SetRefreshEnabled(bool enabled)
    {
        if (_dashboardRefreshButton is not null)
        {
            _dashboardRefreshButton.Enabled = enabled;
        }
    }

    private void ClearDashboardContent()
    {
        if (_dashboardContent is null)
        {
            return;
        }

        if (_whitelistRefreshButton is not null)
        {
            // The Whitelist page may have disabled the shared header button; restore it on leaving.
            SetRefreshEnabled(true);
        }

        var controls = _dashboardContent.Controls.Cast<Control>().ToArray();
        _dashboardContent.Controls.Clear();
        foreach (var control in controls)
        {
            control.Dispose();
        }
        _dashboardConnectionStatus = null;
        _dashboardPortStatus = null;
        _lastCommunicationStatus = null;
        _dashboardPlayerCount = null;
        _serverDetailsTable = null;
        _playerGrid = null;
        _playersResultStatus = null;
        _whitelistStatusLabel = null;
        _whitelistStatusDetails = null;
        _whitelistIdentifierInput = null;
        _whitelistActivityGrid = null;
        _playerAdministrationReason = null;
        _messagingStatus = null;
        _serverControlsStatus = null;
        _messageRecipientPicker = null;
        _announcementInput = null;
        _directMessageInput = null;
        _saveNameInput = null;
        _activityOutput = null;
        _serverControlsDetails = null;
        _messagingAnnouncementButton = null;
        _messagingDirectButton = null;
        _saveServerButton = null;
        _wipeCorpsesButton = null;
        _kickPlayerButton = null;
        _banPlayerButton = null;
        _whitelistEnableButton = null;
        _whitelistDisableButton = null;
        _whitelistRefreshButton = null;
        _whitelistAddButton = null;
        _whitelistRemoveButton = null;
    }

    private static void AddField(TableLayoutPanel layout, int labelRow, string labelText, Control input)
    {
        layout.Controls.Add(new Label { Text = labelText, AutoSize = true, ForeColor = AppTheme.SecondaryText, Margin = new Padding(0, 7, 0, 5) }, 0, labelRow);
        input.BackColor = AppTheme.Sidebar;
        input.ForeColor = AppTheme.PrimaryText;
        input.Font = AppTheme.BodyFont;
        input.Height = 36;
        input.Dock = DockStyle.Top;
        input.Margin = new Padding(0, 0, 0, 7);
        if (input is TextBox textBox)
        {
            textBox.BorderStyle = BorderStyle.FixedSingle;
        }
        layout.Controls.Add(input, 0, labelRow + 1);
    }

    private static Button CreateButton(string text, int width)
    {
        var button = new Button
        {
            Text = text,
            Width = width,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Accent,
            ForeColor = AppTheme.PrimaryText,
            Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = AppTheme.Hover;
        return button;
    }

    private void LoadPortSetting()
    {
        try
        {
            _portInput.Text = _settingsStore.LoadPort().ToString();
            if (LocalRconPortValidator.TryParse(_portInput.Text, out var port))
            {
                _configuredPort = port;
            }
        }
        catch (IOException)
        {
            SetStatus("Could not read the saved local RCON port. Check the settings file and try again.", AppTheme.Error);
        }
        catch (UnauthorizedAccessException)
        {
            SetStatus("Access to the saved local RCON settings was denied.", AppTheme.Error);
        }
        catch (System.Text.Json.JsonException)
        {
            SetStatus("Saved local RCON settings are malformed. Correct or remove the settings file.", AppTheme.Error);
        }
        catch (InvalidDataException ex)
        {
            SetStatus(ex.Message, AppTheme.Error);
        }
    }

    private async Task ConnectAsync()
    {
        if (!LocalRconPortValidator.TryParse(_portInput.Text, out var port))
        {
            SetStatus("Enter a valid RCON port between 1 and 65535.", AppTheme.Warning);
            _passwordInput.Clear();
            return;
        }

        if (_passwordInput.TextLength == 0)
        {
            SetStatus("Enter the RCON password to connect. Passwords are never saved.", AppTheme.Warning);
            return;
        }

        try
        {
            _settingsStore.SavePort(port);
            _configuredPort = port;
        }
        catch (IOException)
        {
            SetStatus("Could not save the local RCON port setting. No connection was attempted.", AppTheme.Error);
            _passwordInput.Clear();
            return;
        }
        catch (UnauthorizedAccessException)
        {
            SetStatus("Access to the local RCON settings was denied. No connection was attempted.", AppTheme.Error);
            _passwordInput.Clear();
            return;
        }

        var password = _passwordInput.Text;
        _passwordInput.Clear();
        _connectButton.Enabled = false;
        SetStatus("Connecting to 127.0.0.1 and authenticating…", AppTheme.Warning);
        ILocalRconSession? pendingSession = null;
        using var connectionAttempt = new CancellationTokenSource();
        _connectionAttempt = connectionAttempt;
        try
        {
            pendingSession = _sessionFactory.Create(port, password, ConnectionTimeout);
            password = string.Empty;
            await pendingSession.ConnectAndVerifyAsync(connectionAttempt.Token);
            _activeSession = pendingSession;
            _playerAdministrationService = new PlayerAdministrationService(pendingSession);
            _whitelistManagementService = new WhitelistManagementService(pendingSession);
            pendingSession = null;
            _lastSuccessfulCommunication = DateTimeOffset.Now;
            BuildDashboard();
            await RefreshDashboardAsync();
        }
        catch (LocalRconTimeoutException ex)
        {
            SetStatus(ex.Message, AppTheme.Error);
        }
        catch (LocalRconAuthenticationException ex)
        {
            SetStatus(ex.Message, AppTheme.Error);
        }
        catch (LocalRconConnectionException ex)
        {
            SetStatus(ex.Message, AppTheme.Error);
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed)
            {
                SetStatus("The local RCON connection attempt was canceled.", AppTheme.SecondaryText);
            }
        }
        catch (Exception)
        {
            SetStatus("The local RCON connection could not be established. Check the port and server RCON settings.", AppTheme.Error);
        }
        finally
        {
            password = string.Empty;
            if (pendingSession is not null)
            {
                await pendingSession.DisposeAsync();
            }
            _connectionAttempt = null;
            if (_connectButton.IsDisposed is false)
            {
                _connectButton.Enabled = true;
            }
        }
    }

    private async Task DisconnectAndReturnAsync()
    {
        await DisconnectSessionAsync();
        BuildConnectionScreen("Disconnected. Enter the RCON password to reconnect.", AppTheme.SecondaryText);
        LoadPortSetting();
    }

    private async Task DisconnectSessionAsync()
    {
        var session = _activeSession;
        _activeSession = null;
        _knownPlayers.Clear();
        _playerAdministrationService = null;
        _whitelistManagementService = null;
        SetWhitelistStatus(WhitelistStatus.Unavailable);
        if (session is not null)
        {
            await session.DisposeAsync();
        }
    }

    private void SetStatus(string message, Color color)
    {
        _statusLabel.Text = message;
        _statusLabel.ForeColor = color;
    }

    private void ResetControls()
    {
        var oldControls = Controls.Cast<Control>().ToArray();
        Controls.Clear();
        foreach (var control in oldControls)
        {
            control.Dispose();
        }
    }
}
