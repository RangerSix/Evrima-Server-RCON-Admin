using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

public sealed class ProbeTests
{
    private const string Header = "[2000.01.01-00.00.00] PlayerData";
    private const string Marker = "\nPlayerDataEnd\n";
    private const string Frame = Header + "\nprivate-fixture" + Marker;
    private const string Secret = "dummy-secret";
    private const string Accepted = "Password Accepted";

    private sealed class SocketReport : StringWriter
    {
        public TaskCompletionSource FirstRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void WriteLine(string? value)
        {
            base.WriteLine(value);
            if (value?.Contains(" auth read bytes=", StringComparison.Ordinal) == true)
                FirstRead.TrySetResult();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoopbackRequiresCompleteAuthenticationBeforeSameSocketRequests(bool valid)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = guard.Token;
        using var output = new SocketReport();
        byte[] auth = Encoding.ASCII.GetBytes("\u0001" + Secret + "\0");
        var run = Task.Run(() =>
        {
            using var wire = new Loopback(port);
            return Probe.Run(wire, auth.ToArray(), output, token);
        }, token);

        using var peer = await listener.AcceptTcpClientAsync(token);
        var stream = peer.GetStream();
        var packet = new byte[auth.Length];
        await stream.ReadExactlyAsync(packet, token);
        Assert.True(packet.AsSpan().SequenceEqual(auth));
        await stream.WriteAsync("Password Accept"u8.ToArray(), token);
        await output.FirstRead.Task.WaitAsync(token);
        Assert.Equal(0, peer.Available);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(valid ? "ed" : "XX"), token);

        if (valid)
        {
            foreach (string reply in new[] { Header + Marker, Frame })
            {
                var request = new byte[3];
                await stream.ReadExactlyAsync(request, token);
                Assert.Equal(new byte[] { 2, 0x77, 0 }, request);
                await stream.WriteAsync(Encoding.ASCII.GetBytes(reply), token);
            }
        }

        Assert.Equal(valid, await run.WaitAsync(token));
        Assert.Equal(0, await stream.ReadAsync(new byte[1], token));
        Assert.False(listener.Pending());
        string report = output.ToString();
        Assert.False(report.Contains(Secret) || report.Contains("Password") || report.Contains(Header)
            || report.Contains("private-fixture") || report.Contains("PlayerDataEnd"));
        string[] lines = report.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Count(line => line.Contains(" auth read bytes=")) >= 2);
        int accepted = Array.FindIndex(lines, line => line.EndsWith($"auth stop=idle accepted={valid}"));
        Assert.True(accepted >= 0);
        Assert.Equal(valid ? 2 : 0, lines.Count(line => line.Contains("request=") && line.EndsWith(" write")));
        if (valid) Assert.True(Array.FindIndex(lines, line => line.EndsWith("request=1 write")) > accepted);
        Assert.Equal(valid, report.Contains("consistent with a second reply; attribution unverified"));
        Assert.Contains("connectAttempts=1 authAttempts=1", report);
    }

    private sealed class Script(params string[] chunks) : IWire
    {
        private readonly Queue<string> reads = new(chunks);
        public int Writes, Connections;
        public bool Ready => reads.TryPeek(out var chunk) && chunk == "pending";
        public CancellationTokenSource Cancel { get; } = new();
        public void Connect(CancellationToken token) => Connections++;
        public void Write(ReadOnlyMemory<byte> bytes, CancellationToken token)
        {
            if (++Writes == 1)
                Assert.True(bytes.Span.SequenceEqual(Encoding.ASCII.GetBytes("\u0001" + Secret + "\0")));
            else
                Assert.True(bytes.Span.SequenceEqual("\u0002w\0"u8));
        }

        public int? Read(Memory<byte> buffer, TimeSpan wait, CancellationToken token)
        {
            switch (reads.Dequeue())
            {
                case "idle": return null;
                case "EOF": return 0;
                case "error": throw new IOException(Secret + Frame);
                case "cancel": Cancel.Cancel(); throw new OperationCanceledException();
                case "limit":
                    reads.Clear();
                    reads.Enqueue("limit");
                    return buffer.Length;
                case var chunk: return Encoding.ASCII.GetBytes(chunk, buffer.Span);
            }
        }

        public string Run(bool expected, int writes)
        {
            using var output = new StringWriter();
            byte[] auth = Encoding.ASCII.GetBytes("\u0001" + Secret + "\0");
            bool result = Probe.Run(this, auth, output, Cancel.Token);
            string report = output.ToString();
            Assert.False(report.Contains(Secret) || report.Contains("private-fixture") || report.Contains(Header)
                || report.Contains("PlayerDataEnd") || report.Contains(Accepted));
            Assert.True(auth.All(b => b == 0));
            Assert.Equal(expected, result);
            Assert.Equal(writes, Writes);
            Assert.Equal(1, Connections);
            Assert.Contains("connectAttempts=1 authAttempts=1", report);
            return report;
        }
    }

    [Fact]
    public void EveryMarkerSplitAndOrderedSameConnectionExchanges()
    {
        for (int i = 1; i < Marker.Length; i++)
        {
            var report = new Script(Accepted, "idle", Frame[..^i], Frame[^i..], "idle", Header + Marker, "idle").Run(true, 3);
            string summary = $"request=1 bytes={Frame.Length} matches=1 trailing=False header=True stop=idle";
            Assert.Contains(summary, report);
            Assert.True(report.IndexOf(summary, StringComparison.Ordinal) < report.IndexOf("request=2 write", StringComparison.Ordinal));
            Assert.Contains("request=2 bytes=47 matches=1 trailing=False header=True stop=idle", report);
            Assert.Contains("consistent with a second reply", report);
        }
    }

    [Theory]
    [InlineData(Marker, "matches=2 trailing=True")]
    [InlineData("PlayerDataEnd\n", "matches=2 trailing=True")]
    [InlineData("late", "matches=1 trailing=True")]
    [InlineData("EOF", "stop=EOF")]
    [InlineData("error", "stop=error")]
    [InlineData("cancel", "stop=cancellation")]
    [InlineData("limit", "stop=safety-limit")]
    public void AmbiguousFirstObservationPreventsSecondWrite(string next, string expected)
    {
        var report = new Script(Accepted, "idle", Frame, next, "idle").Run(false, 2);
        Assert.Contains(expected, report);
        if (next == "limit") Assert.Contains($"request=1 bytes={Probe.Limit} ", report);
    }

    [Fact]
    public void MissingMarkerOrQueuedInputStopsBeforeSecondWrite()
    {
        Assert.Contains("matches=0", new Script(Accepted, "idle", Frame[..^1], "idle").Run(false, 2));
        Assert.Contains("before-write", new Script(Accepted, "idle", Frame, "idle", "pending").Run(false, 2));
    }

    [Fact]
    public void LeftoversBeforeSecondHeaderPreventPositiveAssessment()
    {
        var report = new Script(Accepted, "idle", Frame, "idle", "leftovers", Frame, "idle").Run(false, 3);
        Assert.Contains("header=False", report);
        Assert.DoesNotContain("consistent with", report);
    }

    [Fact]
    public void AuthenticationFailureDoesNotLeakOrSendCommands()
    {
        new Script(Secret + Frame, "idle").Run(false, 1);
        new Script("error").Run(false, 1);
    }
}