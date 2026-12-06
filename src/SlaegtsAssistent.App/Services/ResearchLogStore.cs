using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using SlaegtsAssistent.Core.Research;

namespace SlaegtsAssistent.App.Services;

internal sealed record ResearchLog(int FormatVersion, ResearchAttempt[] Attempts);

internal sealed class ResearchLogStore
{
    private static readonly object WriteLock = new();
    private readonly AtomicFileWriter _writer = new();

    public ResearchAttempt[] Read(string workspace)
    {
        try
        {
            var json = File.ReadAllText(GetPath(workspace));
            var log = JsonSerializer.Deserialize(json, AppJsonContext.Default.ResearchLog);
            if (log is not { FormatVersion: 1, Attempts: { } attempts } ||
                attempts.Any(attempt => attempt is null || string.IsNullOrWhiteSpace(attempt.PersonId) ||
                    attempt.Source is null || !Enum.IsDefined(attempt.Source.Kind) || !Enum.IsDefined(attempt.Outcome) ||
                    attempt.Source.Years is { } years && (years.From < 1 || years.To > 9999 || years.From > years.To)))
                throw new InvalidDataException("Forskningsloggen har et ugyldigt format.");
            return attempts;
        }
        catch (FileNotFoundException) { return []; }
        catch (DirectoryNotFoundException) { return []; }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Forskningsloggen kunne ikke læses.", exception);
        }
    }

    public ResearchAttempt[] Append(string workspace, ResearchAttempt entry)
    {
        lock (WriteLock)
        {
            ResearchAttempt[] attempts = [.. Read(workspace), entry];
            var json = JsonSerializer.Serialize(new ResearchLog(1, attempts), AppJsonContext.Default.ResearchLog);
            _writer.WriteText(GetPath(workspace), json, Encoding.UTF8);
            return attempts;
        }
    }

    private static string GetPath(string workspace) => Path.Combine(workspace, ".slaegtsassistent", "research-log.json");
}
