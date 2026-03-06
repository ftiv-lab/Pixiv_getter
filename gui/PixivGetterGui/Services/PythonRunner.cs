using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PixivGetterGui.Services;

public sealed record PythonRunRequest(
    string WorkingDirectory,
    string PythonExecutable,
    string Mode,
    bool DryRun,
    int Limit,
    string Speed = "normal",
    int RetryCount = 3,
    int? TargetId = null,
    string? Restrict = null
);

public sealed class PythonEvent
{
    public string Type { get; init; } = "log";
    public DateTimeOffset? Timestamp { get; init; }
    public string? Mode { get; init; }
    public string? Status { get; init; }
    public string? Stage { get; init; }
    public string? Category { get; init; }
    public string? Title { get; init; }
    public string? Message { get; init; }
    public int? Processed { get; init; }
    public int? Downloaded { get; init; }
    public int? Skipped { get; init; }
    public int? Failed { get; init; }
    public int? Total { get; init; }
    public int? Limit { get; init; }

    public static PythonEvent FromOutputLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return new PythonEvent();
        }

        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            return new PythonEvent
            {
                Type = GetString(root, "type") ?? "log",
                Timestamp = GetDateTimeOffset(root, "timestamp"),
                Mode = GetString(root, "mode"),
                Status = GetString(root, "status"),
                Stage = GetString(root, "stage"),
                Category = GetString(root, "category"),
                Title = GetString(root, "title"),
                Message = GetString(root, "message"),
                Processed = GetInt(root, "processed"),
                Downloaded = GetInt(root, "downloaded"),
                Skipped = GetInt(root, "skipped"),
                Failed = GetInt(root, "failed"),
                Total = GetInt(root, "total"),
                Limit = GetInt(root, "limit"),
            };
        }
        catch
        {
            return new PythonEvent
            {
                Type = "log",
                Message = line,
            };
        }
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
        {
            return property.GetString();
        }
        return null;
    }

    private static int? GetInt(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number)
        {
            if (property.TryGetInt32(out var intValue))
            {
                return intValue;
            }
        }
        return null;
    }

    private static DateTimeOffset? GetDateTimeOffset(JsonElement element, string name)
    {
        var raw = GetString(element, name);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return DateTimeOffset.TryParse(raw, out var parsed) ? parsed : null;
    }
}

public sealed class PythonRunner
{
    private readonly object _sync = new();
    private Process? _process;

    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _process is { HasExited: false };
            }
        }
    }

    public async Task<int> RunAsync(
        PythonRunRequest request,
        Action<PythonEvent> onEvent,
        CancellationToken cancellationToken
    )
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (onEvent is null)
        {
            throw new ArgumentNullException(nameof(onEvent));
        }

        var process = CreateProcess(request);
        lock (_sync)
        {
            if (_process is { HasExited: false })
            {
                throw new InvalidOperationException("Python process is already running.");
            }
            _process = process;
        }

        process.Start();

        var outputTask = ReadOutputAsync(process, onEvent, cancellationToken);
        var errorTask = ReadErrorAsync(process, onEvent, cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Stop();
        }

        await Task.WhenAll(outputTask, errorTask).ConfigureAwait(false);
        var exitCode = process.HasExited ? process.ExitCode : -1;

        lock (_sync)
        {
            if (ReferenceEquals(_process, process))
            {
                _process = null;
            }
        }

        return exitCode;
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_process is { HasExited: false })
            {
                try
                {
                    _process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Intentionally ignore stop race conditions.
                }
            }
        }
    }

    private static Process CreateProcess(PythonRunRequest request)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.PythonExecutable,
            WorkingDirectory = request.WorkingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        startInfo.ArgumentList.Add("-m");
        startInfo.ArgumentList.Add("pixiv_getter");
        startInfo.ArgumentList.Add("--mode");
        startInfo.ArgumentList.Add(request.Mode);
        startInfo.ArgumentList.Add("--json-output");
        startInfo.ArgumentList.Add("--speed");
        startInfo.ArgumentList.Add(request.Speed);
        startInfo.ArgumentList.Add("--retry-count");
        startInfo.ArgumentList.Add(request.RetryCount.ToString());

        if (request.DryRun)
        {
            startInfo.ArgumentList.Add("--dry-run");
        }

        if (request.Limit > 0)
        {
            startInfo.ArgumentList.Add("--limit");
            startInfo.ArgumentList.Add(request.Limit.ToString());
        }

        if (request.TargetId is > 0)
        {
            startInfo.ArgumentList.Add("--id");
            startInfo.ArgumentList.Add(request.TargetId.Value.ToString());
        }

        if (!string.IsNullOrWhiteSpace(request.Restrict))
        {
            startInfo.ArgumentList.Add("--restrict");
            startInfo.ArgumentList.Add(request.Restrict);
        }

        return new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true,
        };
    }

    private static async Task ReadOutputAsync(
        Process process,
        Action<PythonEvent> onEvent,
        CancellationToken cancellationToken
    )
    {
        while (!process.HasExited && !cancellationToken.IsCancellationRequested)
        {
            var line = await process.StandardOutput.ReadLineAsync().ConfigureAwait(false);
            if (line is null)
            {
                break;
            }
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            onEvent(PythonEvent.FromOutputLine(line));
        }
    }

    private static async Task ReadErrorAsync(
        Process process,
        Action<PythonEvent> onEvent,
        CancellationToken cancellationToken
    )
    {
        while (!process.HasExited && !cancellationToken.IsCancellationRequested)
        {
            var line = await process.StandardError.ReadLineAsync().ConfigureAwait(false);
            if (line is null)
            {
                break;
            }
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            onEvent(
                new PythonEvent
                {
                    Type = "error",
                    Stage = "stderr",
                    Category = "process",
                    Message = line,
                }
            );
        }
    }
}

