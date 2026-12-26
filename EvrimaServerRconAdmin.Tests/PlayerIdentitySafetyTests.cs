using Evrima_Server_RCON_Admin;
using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Services;
using Evrima_Server_RCON_Admin.Utilities;
using Xunit;
using static EvrimaServerRconAdmin.Tests.ConnectionStatusIndicatorTests;

namespace EvrimaServerRconAdmin.Tests;

// Only the single-player two-line PlayerList shape was confirmed against a live server.
// Every multi-player, comma-name, truncated and malformed response here is SYNTHETIC.
// All names and identifiers are made up.
public sealed class PlayerIdentitySafetyTests
{
    private const string FirstId = "76561190000000001";
    private const string SecondId = "76561190000000002";
    private const string ThirdId = "76561190000000003";

    [Theory]
    [InlineData("PlayerList\n")]
    [InlineData("PlayerList\r\n\r\n")]
    [InlineData("[2026.04.01-00.00.00] PlayerList\n")]
    public void EmptyPlayerList_HasNoPlayers(string response)
    {
        Assert.Empty(EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void ConfirmedSinglePlayerFormat_IsResolved(string newline)
    {
        var response = $"PlayerList{newline}{FirstId},{newline}Alpha,{newline}";

        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList(response));

        Assert.Equal(new ServerPlayer(FirstId, "Alpha"), player);
    }

    [Fact]
    public void Synthetic_MultiplePlayers_AreOnlyCandidatesUntilConfirmed()
    {
        var players = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,Bravo,Charlie,", FirstId, SecondId, ThirdId));

        Assert.Equal([(FirstId, "Alpha"), (SecondId, "Bravo"), (ThirdId, "Charlie")], players.Select(player => (player.PlayerId, player.PlayerName)));
        Assert.All(players, player => Assert.False(player.IsIdentityResolved));
        AssertUnresolved(PlayerListDisplayData.MergeDetails(players, []), FirstId, SecondId, ThirdId);
    }

    [Theory]
    [InlineData(FirstId)]
    [InlineData(SecondId)]
    [InlineData(ThirdId)]
    [InlineData(FirstId, ThirdId)]
    [InlineData(FirstId, SecondId, ThirdId)]
    public void Synthetic_PartialPlayerData_VerifiesOnlyTheConfirmedPlayers(params string[] confirmed)
    {
        var names = new Dictionary<string, string> { [FirstId] = "Alpha", [SecondId] = "Bravo", [ThirdId] = "Charlie" };
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,Bravo,Charlie,", FirstId, SecondId, ThirdId));
        var details = EvrimaRconResponseParser.ParsePlayerData(Data(confirmed.Select(id => (id, names[id])).ToArray()));

        var players = PlayerListDisplayData.MergeDetails(list, details);

        Assert.All(players, player =>
        {
            var expected = confirmed.Contains(player.PlayerId);
            Assert.Equal(expected, player.IsIdentityResolved);
            Assert.Equal(expected ? names[player.PlayerId] : ServerPlayer.UnresolvedName, player.PlayerName);
            Assert.Equal(expected, EvrimaCommandInputValidator.TryValidatePlayerTarget(player, out _));
        });
    }

    [Theory]
    [InlineData("alpha")]
    [InlineData("Alpha2")]
    [InlineData("Alph")]
    [InlineData("Bravo")]
    public void Synthetic_MismatchedName_LeavesOnlyThatPlayerUnresolved(string detailName)
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,Bravo,", FirstId, SecondId));
        var details = EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, detailName), (SecondId, "Bravo")));

        var players = PlayerListDisplayData.MergeDetails(list, details);

        Assert.Equal([(ServerPlayer.UnresolvedName, false), ("Bravo", true)], players.Select(player => (player.PlayerName, player.IsIdentityResolved)));
    }

    [Fact]
    public void SinglePlayer_WithMismatchedDetailName_IsUnresolved()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,", FirstId));
        var details = EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, "Bravo")));

        AssertUnresolved(PlayerListDisplayData.MergeDetails(list, details), FirstId);
    }

    [Fact]
    public void SinglePlayer_WithoutTheClosingComma_NeedsPlayerData()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList($"PlayerList\n{FirstId},\nAlp");

        AssertUnresolved(list, FirstId);
        AssertUnresolved(PlayerListDisplayData.MergeDetails(list, []), FirstId);
        var details = EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, "Alpha")));
        Assert.Equal(("Alpha", true), PlayerListDisplayData.MergeDetails(list, details).Select(player => (player.PlayerName, player.IsIdentityResolved)).Single());
    }

    [Fact]
    public void Synthetic_MissingIdentifiers_VerifyNobody()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,Bravo,", FirstId, SecondId));

        // A detail row without an identifier rejects the whole detail response.
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, "Alpha")).Replace("PlayerDataEnd", "Name: Bravo, Class: Stegosaurus")));
        // Details about an identifier that is not listed confirm nothing.
        var other = EvrimaRconResponseParser.ParsePlayerData(Data((ThirdId, "Alpha")));
        AssertUnresolved(PlayerListDisplayData.MergeDetails(list, other), FirstId, SecondId);
        // A name without an identifier means no positions can be trusted.
        AssertUnresolved(EvrimaRconResponseParser.ParsePlayerList(List("Alpha,Bravo,Charlie,", FirstId, SecondId)), FirstId, SecondId);
    }

    [Fact]
    public void Synthetic_AnIdentifierDescribedTwice_IsNotConfirmed()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,Bravo,", FirstId, SecondId));
        ServerPlayer[] details = [new(FirstId, "Alpha"), new(FirstId, "Zulu"), new(SecondId, "Bravo")];

        var players = PlayerListDisplayData.MergeDetails(list, details);

        Assert.Equal([false, true], players.Select(player => player.IsIdentityResolved));
    }

    [Theory]
    [InlineData("Alpha", "Bravo")]
    [InlineData("Cap,Test", "Bravo")]
    [InlineData("Bravo", "Cap,Test")]
    public void Synthetic_TruncationAtAnyPoint_NeverVerifiesAWrongName(string firstName, string secondName)
    {
        var names = new Dictionary<string, string> { [FirstId] = firstName, [SecondId] = secondName };
        var listResponse = List($"{firstName},{secondName},", FirstId, SecondId);
        var dataResponse = Data((FirstId, firstName), (SecondId, secondName));
        var fullList = EvrimaRconResponseParser.ParsePlayerList(listResponse);
        var fullData = EvrimaRconResponseParser.ParsePlayerData(dataResponse);

        void Check(IReadOnlyList<ServerPlayer> players) => Assert.All(
            players.Where(player => player.IsIdentityResolved),
            player => Assert.Equal(names[player.PlayerId], player.PlayerName));

        for (var length = 0; length <= dataResponse.Length; length++)
        {
            Check(PlayerListDisplayData.MergeDetails(fullList, ParseOrEmpty(EvrimaRconResponseParser.ParsePlayerData, dataResponse[..length])));
        }

        for (var length = 0; length <= listResponse.Length; length++)
        {
            var list = ParseOrEmpty(EvrimaRconResponseParser.ParsePlayerList, listResponse[..length]);
            Check(PlayerListDisplayData.MergeDetails(list, fullData));
            Assert.DoesNotContain(PlayerListDisplayData.MergeDetails(list, []), player => player.IsIdentityResolved);
        }
    }

    [Theory]
    [InlineData("Cap,Test")]
    [InlineData("Cap,Te,st")]
    [InlineData("Trailing,")]
    [InlineData(",Leading")]
    [InlineData("x," + SecondId + ",Troll")]
    public void Synthetic_SinglePlayerWithCommas_KeepsTheWholeName(string name)
    {
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList(List(name + ",", FirstId)));

        Assert.Equal(new ServerPlayer(FirstId, name), player);
    }

    [Theory]
    [InlineData("Cap,Test,Bravo,")]
    [InlineData("Bravo,Cap,Te,st,")]
    [InlineData("x," + SecondId + ",Troll,Bravo,")]
    [InlineData("Trailing,,Bravo,")]
    [InlineData(",Leading,Bravo,")]
    public void Synthetic_MultiplePlayersWithCommas_AreAllUnresolved(string names)
    {
        var players = EvrimaRconResponseParser.ParsePlayerList(List(names, FirstId, SecondId));

        AssertUnresolved(players, FirstId, SecondId);
    }

    [Theory]
    [InlineData("Alpha,")]
    [InlineData("Alpha,Bravo,Charlie")]
    [InlineData("Cap,Test,")]
    public void Synthetic_IncompleteNameRow_IsNeverPartlyAssigned(string names)
    {
        var players = EvrimaRconResponseParser.ParsePlayerList(List(names, FirstId, SecondId, ThirdId));

        AssertUnresolved(players, FirstId, SecondId, ThirdId);
    }

    [Fact]
    public void Synthetic_ResponseAsLongAsTheLibraryRead_IsNotPairedByPosition()
    {
        var names = $"{new string('a', 4096)},Bravo,";

        var players = EvrimaRconResponseParser.ParsePlayerList(List(names, FirstId, SecondId));

        AssertUnresolved(players, FirstId, SecondId);
    }

    [Theory]
    [InlineData("PlayerList\n" + FirstId + "," + FirstId + ",\nAlpha,Bravo,\n")]
    [InlineData("PlayerList\n" + FirstId + "," + SecondId + "," + FirstId + ",\nAlpha,Bravo,Charlie,\n")]
    public void DuplicatePlayerIds_AreRejected(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Theory]
    // Identifiers that are not exactly 17 decimal digits.
    [InlineData("PlayerList\n7656119000000000,\nAlpha,\n")]
    [InlineData("PlayerList\n765611900000000011,\nAlpha,\n")]
    [InlineData("PlayerList\n7656119000000000A,\nAlpha,\n")]
    [InlineData("PlayerList\n\uFF17\uFF16\uFF15\uFF16\uFF11\uFF11\uFF19\uFF10\uFF10\uFF10\uFF10\uFF10\uFF10\uFF10\uFF10\uFF10\uFF11,\nAlpha,\n")]
    [InlineData("PlayerList\nAlpha,\n" + FirstId + ",\n")]
    // The name row is missing or incomplete.
    [InlineData("PlayerList\n" + FirstId + ",\n")]
    [InlineData("PlayerList\n" + FirstId + "," + SecondId + ",\n")]
    [InlineData("PlayerList\n" + FirstId + ",76561190")]
    // Extra rows, for example from a line break inside a name.
    [InlineData("PlayerList\n" + FirstId + ",\nAlpha\nBravo,\n")]
    [InlineData("PlayerList\n" + FirstId + ",Alpha,\n" + SecondId + ",Bravo,\n")]
    // Several pairs on one line cannot be told apart from a name containing commas.
    [InlineData("PlayerList" + FirstId + ",x," + SecondId + ",Troll,")]
    [InlineData("PlayerList" + FirstId + ",Alpha")]
    public void MalformedResponses_AreRejected(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Fact]
    public void Synthetic_PlayerData_KeepsCommasAndBracketsInNames()
    {
        var players = EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, "Cap,Test"), (SecondId, "[Clan, Rex"), (ThirdId, "a]b,c")));

        Assert.Equal(["Cap,Test", "[Clan, Rex", "a]b,c"], players.Select(player => player.PlayerName));
        Assert.Equal([FirstId, SecondId, ThirdId], players.Select(player => player.PlayerId));
        Assert.All(players, player => Assert.Equal(0.5, player.Growth));
    }

    [Fact]
    public void Synthetic_PlayerData_IgnoresAnIdentifierForgedInsideAName()
    {
        var name = $"x, PlayerID: {SecondId}, Gender: Male";

        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, name))));

        Assert.Equal(FirstId, player.PlayerId);
        Assert.Equal(name, player.PlayerName);
    }

    [Theory]
    [InlineData("Name: Alpha, PlayerID: EOS-123")]
    [InlineData("Name: Alpha, PlayerID: 7656119")]
    [InlineData("Name: , PlayerID: " + FirstId)]
    [InlineData("Name: Alpha, Class: Stegosaurus")]
    [InlineData("PlayerID: " + FirstId + ", Name: Alpha")]
    [InlineData("Name: Alpha, PlayerID: " + FirstId + "\nName: Bravo, PlayerID: " + FirstId)]
    public void Synthetic_MalformedOrDuplicatePlayerData_IsRejected(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerData(response));
    }

    [Fact]
    public void Synthetic_PlayerData_DropsTheLastRowWhenTheResponseMayBeCutOff()
    {
        var complete = Data((FirstId, "Alpha"));
        var response = $"{complete}\nName: x, PlayerID: {SecondId}, Class: {new string('a', 4096)}";

        var players = EvrimaRconResponseParser.ParsePlayerData(response);

        Assert.DoesNotContain(players, player => player.PlayerId == SecondId);
    }

    [Fact]
    public void Synthetic_PlayerData_ResolvesCommaNamesByIdentifier()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Cap,Test,Bravo,", FirstId, SecondId));
        var details = EvrimaRconResponseParser.ParsePlayerData(Data((SecondId, "Bravo"), (FirstId, "Cap,Test")));

        var players = PlayerListDisplayData.MergeDetails(list, details);

        Assert.Equal([(FirstId, "Cap,Test", true), (SecondId, "Bravo", true)],
            players.Select(player => (player.PlayerId, player.PlayerName, player.IsIdentityResolved)));
    }

    [Fact]
    public void Synthetic_PlayerData_ResolvesOnlyTheIdentifiersItContains()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Cap,Test,Bravo,", FirstId, SecondId));
        var details = EvrimaRconResponseParser.ParsePlayerData(Data((SecondId, "Bravo")));

        var players = PlayerListDisplayData.MergeDetails(list, details);

        Assert.False(players[0].IsIdentityResolved);
        Assert.Equal(("Bravo", true), (players[1].PlayerName, players[1].IsIdentityResolved));
    }

    [Fact]
    public void Synthetic_IncorrectAssociation_IsUnresolved_AndCastsDoubtOnUncheckedRows()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Bravo,Alpha,Charlie,", FirstId, SecondId, ThirdId));
        var details = EvrimaRconResponseParser.ParsePlayerData(Data((FirstId, "Alpha"), (SecondId, "Bravo")));

        var players = PlayerListDisplayData.MergeDetails(list, details);

        AssertUnresolved(players, FirstId, SecondId, ThirdId);
    }

    [Fact]
    public void Synthetic_SeveralPlayersWithoutConfirmingData_AreUnresolved()
    {
        // For example, a response cut off after the comma inside "Cap,Test" still has matching counts.
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Cap,Test,", FirstId, SecondId));

        AssertUnresolved(PlayerListDisplayData.MergeDetails(list, []), FirstId, SecondId);
    }

    [Fact]
    public void SinglePlayerWithoutDetailData_StaysResolved()
    {
        var list = EvrimaRconResponseParser.ParsePlayerList(List("Alpha,", FirstId));

        Assert.Equal([new ServerPlayer(FirstId, "Alpha")], PlayerListDisplayData.MergeDetails(list, []));
    }

    [Theory]
    [InlineData(PlayerAdministrationAction.Kick)]
    [InlineData(PlayerAdministrationAction.Ban)]
    public async Task KickAndBan_RejectUnresolvedPlayersBeforeConfirmation(PlayerAdministrationAction action)
    {
        var session = new FakeSession();
        var confirmations = 0;
        var service = new PlayerAdministrationService(session);

        var error = await Assert.ThrowsAsync<ArgumentException>(() => service.ExecuteAsync(
            action,
            ServerPlayer.Unresolved(FirstId),
            "reason",
            () => Task.FromResult(++confirmations > 0),
            CancellationToken.None));

        Assert.Contains("could not be matched reliably", error.Message);
        Assert.Equal(0, confirmations);
        Assert.Throws<ArgumentException>(() => EvrimaCommandFormatter.FormatPlayerAdministrationCommand(ServerPlayer.Unresolved(FirstId), "reason"));
    }

    [Theory]
    [InlineData(FirstId, true, true)]
    [InlineData(FirstId, false, false)]
    [InlineData("EOS-123", true, false)]
    [InlineData("7656119000000000", true, false)]
    [InlineData("", true, false)]
    public void PlayerTarget_RequiresAResolvedIdentityAndASeventeenDigitId(string playerId, bool resolved, bool allowed)
    {
        var player = new ServerPlayer(playerId, "Alpha", IsIdentityResolved: resolved);

        Assert.Equal(allowed, EvrimaCommandInputValidator.TryValidatePlayerTarget(player, out _));
        Assert.Equal(allowed, EvrimaCommandInputValidator.TryValidatePlayerAdministration(player, "reason", out _, out _));
    }

    [Theory]
    [InlineData("Cap,Test,Bravo,")]
    [InlineData("Alpha,Bravo,")]
    public void PlayersPage_EnablesKickAndBanOnlyForConfirmedPlayers(string nameRow) => RunOnStaThread(() =>
    {
        var session = SessionWith(nameRow, FirstId, SecondId);
        session.PlayerData = [new ServerPlayer(SecondId, "Bravo")];
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowPlayersPage");
        Refresh(form).GetAwaiter().GetResult();
        var grid = Get<DataGridView>(form, "_playerGrid");

        Select(grid, 0);
        Assert.False(Get<Button>(form, "_kickPlayerButton").Enabled);
        Assert.False(Get<Button>(form, "_banPlayerButton").Enabled);
        Select(grid, 1);
        Assert.True(Get<Button>(form, "_kickPlayerButton").Enabled);
        Assert.True(Get<Button>(form, "_banPlayerButton").Enabled);
        Assert.Contains("1 could not be matched", Get<Label>(form, "_playersResultStatus").Text);
    });

    [Fact]
    public void PlayersPage_DisablesKickAndBanWhileNamesAreBeingVerified() => RunOnStaThread(() =>
    {
        var session = SessionWith("Alpha,Bravo,", FirstId, SecondId);
        session.PlayerData = [new ServerPlayer(FirstId, "Alpha"), new ServerPlayer(SecondId, "Bravo")];
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowPlayersPage");
        var list = new TaskCompletionSource();
        session.Gate = list;
        var refresh = Refresh(form);
        var data = new TaskCompletionSource();
        session.Gate = data;
        list.SetResult();
        var grid = Get<DataGridView>(form, "_playerGrid");

        Select(grid, 0);
        Assert.False(Get<Button>(form, "_kickPlayerButton").Enabled);
        Assert.False(Get<Button>(form, "_banPlayerButton").Enabled);

        data.SetResult();
        refresh.GetAwaiter().GetResult();
        Select(grid, 0);
        Assert.True(Get<Button>(form, "_kickPlayerButton").Enabled);
    });

    [Theory]
    [InlineData("Cap,Test,Bravo,")]
    [InlineData("Alpha,Bravo,")]
    public void MessagingPage_DisablesDirectMessageForUnresolvedRecipients(string nameRow) => RunOnStaThread(() =>
    {
        var session = SessionWith(nameRow, FirstId, SecondId);
        session.PlayerData = [new ServerPlayer(SecondId, "Bravo")];
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");
        Refresh(form).GetAwaiter().GetResult();
        var picker = Get<ComboBox>(form, "_messageRecipientPicker");
        var send = Get<Button>(form, "_messagingDirectButton");
        Get<TextBox>(form, "_directMessageInput").Text = "hello";

        picker.SelectedIndex = 0;
        Assert.False(send.Enabled);
        Assert.Equal($"(unresolved) {FirstId}", picker.Text);
        ((Task)Invoke(form, "SendDirectMessageAsync")!).GetAwaiter().GetResult();
        Assert.Empty(session.DirectMessageRecipients);

        picker.SelectedIndex = 1;
        Assert.True(send.Enabled);
        ((Task)Invoke(form, "SendDirectMessageAsync")!).GetAwaiter().GetResult();
        Assert.Equal([SecondId], session.DirectMessageRecipients);
        Assert.True(send.Enabled);
    });

    [Fact]
    public void MessagingPage_ResolvesCommaNamesFromPlayerData() => RunOnStaThread(() =>
    {
        var session = SessionWith("Cap,Test,Bravo,", FirstId, SecondId);
        session.PlayerData = [new ServerPlayer(FirstId, "Cap,Test"), new ServerPlayer(SecondId, "Bravo")];
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");

        Refresh(form).GetAwaiter().GetResult();

        var picker = Get<ComboBox>(form, "_messageRecipientPicker");
        Assert.Equal("Cap,Test", picker.Text);
        Assert.True(Get<Button>(form, "_messagingDirectButton").Enabled);
    });

    [Theory]
    [InlineData("Cap,Test,Bravo,")]
    [InlineData("Alpha,Bravo,")]
    public void MessagingPage_KeepsUnresolvedRecipientsWhenPlayerDataIsUnavailable(string nameRow) => RunOnStaThread(() =>
    {
        var session = SessionWith(nameRow, FirstId, SecondId);
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");
        var list = new TaskCompletionSource();
        session.Gate = list;
        var refresh = Refresh(form);
        var data = new TaskCompletionSource();
        session.Gate = data;
        list.SetResult();

        data.SetException(new LocalRconCommandException("unsupported"));
        refresh.GetAwaiter().GetResult();

        Assert.False(Get<Button>(form, "_messagingDirectButton").Enabled);
        Assert.Contains("2 could not be matched", Get<Label>(form, "_messagingStatus").Text);
    });

    [Theory]
    [InlineData("Players")]
    [InlineData("Messaging")]
    public void DisconnectWhileVerifyingNames_IgnoresTheLateResult(string page) => RunOnStaThread(() =>
    {
        var session = SessionWith("Cap,Test,Bravo,", FirstId, SecondId);
        session.PlayerData = [new ServerPlayer(FirstId, "Cap,Test"), new ServerPlayer(SecondId, "Bravo")];
        using var form = CreateConnectedForm(session);
        Invoke(form, $"Show{page}Page");
        var list = new TaskCompletionSource();
        session.Gate = list;
        var refresh = Refresh(form);
        var data = new TaskCompletionSource();
        session.Gate = data;
        list.SetResult();
        Assert.Equal(2, session.RequestCount);
        var status = Get<Label>(form, page == "Players" ? "_playersResultStatus" : "_messagingStatus");

        ((Task)Invoke(form, "DisconnectAndReturnAsync")!).GetAwaiter().GetResult();
        var statusAfterDisconnect = status.Text;
        data.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        Assert.Equal(statusAfterDisconnect, status.Text);
        Assert.Empty((List<ServerPlayer>)Field("_knownPlayers").GetValue(form)!);
    });

    [Fact]
    public void UnresolvedDetailCannotConfirmAnUnresolvedPlayer()
    {
        var player = ServerPlayer.Unresolved(FirstId);
        AssertUnresolved(PlayerListDisplayData.MergeDetails([player], [player]), FirstId);
    }

    [Fact]
    public void MessagingPage_DropsVerifiedRecipientsOnDisconnect() => RunOnStaThread(() =>
    {
        var session = SessionWith("Alpha,", FirstId);
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");
        Refresh(form).GetAwaiter().GetResult();
        var known = Get<List<ServerPlayer>>(form, "_knownPlayers");
        Assert.Single(known);
        ((Task)Invoke(form, "DisconnectAndReturnAsync")!).GetAwaiter().GetResult();
        Assert.Empty(known);
    });

    [Fact]
    public void MessagingPage_FailedRefreshCannotReusePreviousRecipient() => RunOnStaThread(() =>
    {
        var session = SessionWith("Alpha,", FirstId);
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");
        Refresh(form).GetAwaiter().GetResult();
        var send = Get<Button>(form, "_messagingDirectButton");
        Assert.True(send.Enabled);
        var gate = new TaskCompletionSource();
        session.Gate = gate;
        var refresh = Refresh(form);
        Assert.False(send.Enabled);
        gate.SetException(new LocalRconCommandException("Invalid list"));
        refresh.GetAwaiter().GetResult();
        Assert.Null(Get<ComboBox>(form, "_messageRecipientPicker").SelectedItem);
        Get<TextBox>(form, "_directMessageInput").Text = "hello";
        ((Task)Invoke(form, "SendDirectMessageAsync")!).GetAwaiter().GetResult();
        Assert.Empty(session.DirectMessageRecipients);
    });

    [Fact]
    public void MessagingPage_ShowsIdentifiersForIdenticallyNamedRecipients() => RunOnStaThread(() =>
    {
        var session = SessionWith("Rex,Rex,Bravo,", FirstId, SecondId, ThirdId);
        session.PlayerData = [new ServerPlayer(FirstId, "Rex"), new ServerPlayer(SecondId, "Rex"), new ServerPlayer(ThirdId, "Bravo")];
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowMessagingPage");

        Refresh(form).GetAwaiter().GetResult();

        var picker = Get<ComboBox>(form, "_messageRecipientPicker");
        Assert.Equal(
            [$"Rex ({FirstId})", $"Rex ({SecondId})", "Bravo"],
            picker.Items.Cast<ServerPlayer>().Select(player => picker.GetItemText(player)));
    });

    private static IReadOnlyList<ServerPlayer> ParseOrEmpty(Func<string, IReadOnlyList<ServerPlayer>> parse, string response)
    {
        try
        {
            return parse(response);
        }
        catch (FormatException)
        {
            return [];
        }
    }

    private static string List(string nameRow, params string[] ids) => $"PlayerList\n{string.Join(",", ids)},\n{nameRow}\n";

    private static string Data(params (string Id, string Name)[] players) =>
        "[2026.04.01-00.00.00] PlayerData\n" +
        string.Concat(players.Select(player =>
            $"Name: {player.Name}, PlayerID: {player.Id}, Gender: Male, Location: X=1.0 Y=2.0 Z=3.0, Class: Stegosaurus, Growth: 0.5, MutationSlots: [1=None,2=Bulky]\n")) +
        "PlayerDataEnd";

    private static FakeSession SessionWith(string nameRow, params string[] ids)
    {
        var session = new FakeSession();
        session.Players.AddRange(EvrimaRconResponseParser.ParsePlayerList(List(nameRow, ids)));
        return session;
    }

    private static void AssertUnresolved(IReadOnlyList<ServerPlayer> players, params string[] ids)
    {
        Assert.Equal(ids, players.Select(player => player.PlayerId));
        Assert.All(players, player =>
        {
            Assert.False(player.IsIdentityResolved);
            Assert.Equal(ServerPlayer.UnresolvedName, player.PlayerName);
        });
    }

    private static T Get<T>(Form1 form, string name) => (T)Field(name).GetValue(form)!;

    private static void Select(DataGridView grid, int row)
    {
        grid.ClearSelection();
        grid.Rows[row].Selected = true;
    }
}
