using System.Reflection;
using System.Runtime.ExceptionServices;
using Evrima_Server_RCON_Admin;
using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Services;
using Evrima_Server_RCON_Admin.Themes;
using Xunit;

namespace EvrimaServerRconAdmin.Tests;

public sealed class ConnectionStatusIndicatorTests
{
    [Theory]
    [InlineData("Dashboard")]
    [InlineData("Players")]
    [InlineData("Messaging")]
    [InlineData("ServerControls")]
    [InlineData("Whitelist")]
    public void Sidebar_ShowsDisconnected_WhenConnectionIsLostDuringPageRefresh(string page) => RunOnStaThread(() =>
    {
        var session = new FakeSession();
        using var form = CreateConnectedForm(session);
        Invoke(form, $"Show{page}Page");

        Refresh(form).GetAwaiter().GetResult();
        AssertSidebar(form, "●  CONNECTED", AppTheme.Accent);

        session.DropOnNextRequest = true;
        Refresh(form).GetAwaiter().GetResult();

        AssertSidebar(form, "●  DISCONNECTED", AppTheme.Error);
        Invoke(form, "ShowDashboardPage");
        Assert.Equal("Disconnected", GetLabel(form, "_dashboardConnectionStatus").Text);
    });

    [Theory]
    [InlineData("Dashboard", "Players")]
    [InlineData("Players", "ServerControls")]
    [InlineData("ServerControls", "Messaging")]
    public void Sidebar_ShowsDisconnected_WhenRequestFailsAfterSwitchingPages(string startPage, string nextPage) => RunOnStaThread(() =>
    {
        var session = new FakeSession();
        using var form = CreateConnectedForm(session);
        Invoke(form, $"Show{startPage}Page");
        var gate = new TaskCompletionSource();
        session.Gate = gate;
        var refresh = Refresh(form);

        Invoke(form, $"Show{nextPage}Page");
        AssertSidebar(form, "●  CONNECTED", AppTheme.Accent);
        session.DropOnNextRequest = true;
        gate.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        AssertSidebar(form, "●  DISCONNECTED", AppTheme.Error);
    });

    [Fact]
    public void Sidebar_StaysNotConnected_WhenRequestFinishesAfterDisconnect() => RunOnStaThread(() =>
    {
        var session = new FakeSession();
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");
        var gate = new TaskCompletionSource();
        session.Gate = gate;
        var refresh = Refresh(form);

        ((Task)Invoke(form, "DisconnectAndReturnAsync")!).GetAwaiter().GetResult();
        session.DropOnNextRequest = true;
        gate.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        AssertSidebar(form, "●  NOT CONNECTED", AppTheme.SecondaryText);
    });

    // The session is injected directly so that no test saves the user's RCON port setting.
    internal static Form1 CreateConnectedForm(ILocalRconSession session)
    {
        var form = new Form1(new EvrimaLocalRconSessionFactory());
        Connect(form, session);
        return form;
    }

    internal static void Connect(Form1 form, ILocalRconSession session)
    {
        SetField(form, "_activeSession", session);
        SetField(form, "_whitelistManagementService", new WhitelistManagementService(session));
        Invoke(form, "BuildDashboard");
    }

    internal static Task Refresh(Form1 form) => (Task)Invoke(form, "RefreshCurrentPageAsync")!;

    private static void AssertSidebar(Form1 form, string text, Color color)
    {
        var sidebar = GetLabel(form, "_sidebarConnectionStatus");
        Assert.Equal(text, sidebar.Text);
        Assert.Equal(color, sidebar.ForeColor);
    }

    internal static object? Invoke(Form1 form, string method) =>
        typeof(Form1).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, null);

    internal static FieldInfo Field(string name) =>
        typeof(Form1).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void SetField(Form1 form, string name, object value) => Field(name).SetValue(form, value);

    private static Label GetLabel(Form1 form, string name) => (Label)Field(name).GetValue(form)!;

    internal static void RunOnStaThread(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            // No message loop is pumping, so let await continuations run inline.
            WindowsFormsSynchronizationContext.AutoInstall = false;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                test();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    internal sealed class FakeSession : ILocalRconSession
    {
        public bool IsConnected { get; private set; } = true;
        public bool DropOnNextRequest { get; set; }
        public Exception? RequestError { get; set; }
        public TaskCompletionSource? Gate { get; set; }
        public List<ServerPlayer> Players { get; } = [];
        public List<ServerPlayer>? PlayerData { get; set; }
        public List<string> DirectMessageRecipients { get; } = [];
        public int RequestCount { get; private set; }
        private bool _disposed;

        public Task<ServerDetailsSnapshot> GetServerDetailsAsync(CancellationToken cancellationToken) =>
            RespondAsync(new ServerDetailsSnapshot(new Dictionary<string, string> { ["bServerWhitelist"] = "true" }));

        public Task<IReadOnlyList<ServerPlayer>> GetPlayerListAsync(CancellationToken cancellationToken) =>
            RespondAsync<IReadOnlyList<ServerPlayer>>(Players.ToList());

        public Task<IReadOnlyList<ServerPlayer>> GetPlayerDataAsync(CancellationToken cancellationToken) =>
            RespondAsync<IReadOnlyList<ServerPlayer>>((PlayerData ?? Players).ToList());

        public Task ConnectAndVerifyAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> KickPlayerAsync(string playerId, string reason, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> BanPlayerAsync(string playerId, string reason, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> AnnounceAsync(string message, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> SendDirectMessageAsync(string player, string message, CancellationToken cancellationToken)
        {
            DirectMessageRecipients.Add(player);
            return RespondAsync("sent");
        }

        public Task<string> SaveServerAsync(string? saveName, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> WipeCorpsesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> ToggleWhitelistAsync(bool enabled, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> AddWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> RemoveWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask DisposeAsync()
        {
            _disposed = true;
            IsConnected = false;
            return ValueTask.CompletedTask;
        }

        private async Task<T> RespondAsync<T>(T response)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            RequestCount++;
            if (Gate is not null)
            {
                await Gate.Task;
            }

            if (DropOnNextRequest)
            {
                IsConnected = false;
                throw new LocalRconConnectionException("The local RCON connection was lost while requesting server data.");
            }

            if (RequestError is not null)
            {
                throw RequestError;
            }

            return response;
        }
    }
}
