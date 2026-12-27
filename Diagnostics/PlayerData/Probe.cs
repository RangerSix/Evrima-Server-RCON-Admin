using System.Net.Sockets;

internal static class Probe
{
    // RCON-PROTOCOL.md, Requests: only GetPlayerData, no argument.
    private static readonly byte[] Request = [2, 0x77, 0];
    private static ReadOnlySpan<byte> Marker => "\nPlayerDataEnd\n"u8;
    internal const int Limit = 1024 * 1024;

    internal static bool Run(IWire wire, Memory<byte> auth, TextWriter output, CancellationToken cancel)
    {
        int sequence = 0, connects = 0, authWrites = 0;
        void Log(string message) => output.WriteLine($"event={++sequence} {message}");
        Log($"connection={Guid.NewGuid():N}");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            cancel.ThrowIfCancellationRequested();
            connects++;
            wire.Connect(deadline.Token);
            Log("connected");
            for (int phase = 0; phase <= 2; phase++)
            {
                cancel.ThrowIfCancellationRequested();
                if (phase > 0 && wire.Ready)
                {
                    Log("unexpected-input-or-close before-write");
                    return false;
                }
                if (phase == 0) authWrites++;
                if (!Exchange(wire, phase, auth, Log, cancel)) return false;
            }
            Log("consistent with a second reply; attribution unverified");
            return true;
        }
        catch (OperationCanceledException) { Log(cancel.IsCancellationRequested ? "stop=cancellation" : "stop=safety-limit"); }
        catch (Exception e) when (e is IOException or SocketException) { Log("stop=error"); }
        finally
        {
            auth.Span.Clear();
            Log($"connectAttempts={connects} authAttempts={authWrites}");
        }
        return false;
    }

    private static bool Exchange(IWire wire, int phase, Memory<byte> auth, Action<string> log, CancellationToken cancel)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        var buffer = new byte[phase == 0 ? 4096 : Limit];
        var label = phase == 0 ? "auth" : $"request={phase}";
        int size = 0;
        string stop;
        try
        {
            wire.Write(phase == 0 ? auth : Request, token);
            if (phase == 0) auth.Span.Clear();
            log($"{label} write");
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (size == buffer.Length) { stop = "safety-limit"; break; }
                int? count = wire.Read(buffer.AsMemory(size, Math.Min(8192, buffer.Length - size)),
                    TimeSpan.FromSeconds(size == 0 ? 3 : 1), token);
                if (count == null) { stop = "idle"; break; }
                if (count == 0) { stop = "EOF"; break; }
                size += count.Value;
                log($"{label} read bytes={count}");
            }
        }
        catch (OperationCanceledException) { stop = cancel.IsCancellationRequested ? "cancellation" : "safety-limit"; }
        catch (Exception e) when (e is IOException or SocketException) { stop = "error"; }

        var bytes = buffer.AsSpan(0, size);
        if (phase == 0)
        {
            bool accepted = bytes.SequenceEqual("Password Accepted"u8);
            bytes.Clear();
            log($"auth stop={stop} accepted={accepted}");
            return accepted && stop == "idle";
        }

        int matches = 0, firstEnd = -1;
        for (int offset = 0; offset < size;)
        {
            int index = bytes[offset..].IndexOf(Marker);
            if (index < 0) break;
            if (++matches == 1) firstEnd = offset + index + Marker.Length;
            offset += index + 1; // Adjacent markers can share a newline.
        }
        bool trailing = firstEnd >= 0 && size > firstEnd;
        bool header = bytes.Length > 22 && bytes[0] == '[' && bytes[20..].StartsWith("] PlayerData\n"u8);
        bytes.Clear();
        log($"{label} bytes={size} matches={matches} trailing={trailing} header={header} stop={stop}");
        return stop == "idle" && matches == 1 && !trailing && header;
    }
}