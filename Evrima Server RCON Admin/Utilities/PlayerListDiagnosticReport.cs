namespace Evrima_Server_RCON_Admin.Utilities;

public static class PlayerListDiagnosticReport
{
    private const int MaximumSampleLines = 8;

    public static string Create(bool requestCompleted, string? rawResponse, bool? parserSucceeded, string? parserError)
    {
        var report = new List<string>
        {
            $"PlayerList request completed: {requestCompleted}",
            $"Response length: {(requestCompleted ? $"{rawResponse?.Length ?? 0} characters" : "not received")}",
            $"Parser: {(parserSucceeded switch { true => "success", false => $"failure ({parserError ?? "unspecified parser error"})", _ => "not run" })}",
            "Raw player responses may contain sensitive data; this sample is redacted.",
            "Sanitized response sample (line structure only):"
        };

        if (!requestCompleted || rawResponse is null)
        {
            report.Add("[no response received]");
        }
        else
        {
            var lines = rawResponse.Split('\n');
            report.AddRange(lines.Take(MaximumSampleLines).Select((_, index) => $"Line {index + 1}: [redacted]"));
            if (lines.Length > MaximumSampleLines)
            {
                report.Add("[additional lines omitted]");
            }
        }

        return string.Join(Environment.NewLine, report);
    }
}