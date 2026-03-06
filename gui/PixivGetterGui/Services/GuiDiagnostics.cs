using System;
using System.IO;
using System.Text;

namespace PixivGetterGui.Services;

internal static class GuiDiagnostics
{
    private static readonly object Sync = new();
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    internal static Action<string, string, string, Exception?>? Observer { get; set; }

    public static void LogWarning(string area, string message, Exception? ex = null)
        => Log("WARN", area, message, ex);

    public static void LogError(string area, string message, Exception? ex = null)
        => Log("ERROR", area, message, ex);

    internal static string ResolveLogDirectory(string? baseDirectory = null)
    {
        var effectiveBaseDirectory = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
        if (!string.IsNullOrWhiteSpace(effectiveBaseDirectory))
        {
            try
            {
                var localLogDir = Path.Combine(effectiveBaseDirectory, "logs");
                Directory.CreateDirectory(localLogDir);
                return localLogDir;
            }
            catch
            {
                // Fall through to LocalAppData when the app directory is unavailable.
            }
        }

        var appDataLogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PixivGetterGui",
            "logs");
        Directory.CreateDirectory(appDataLogDir);
        return appDataLogDir;
    }

    internal static string ResolveDiagnosticsLogPath(string? baseDirectory = null, DateTime? now = null)
    {
        var timestamp = now ?? DateTime.Now;
        return Path.Combine(ResolveLogDirectory(baseDirectory), $"gui_diagnostics_{timestamp:yyyyMMdd}.log");
    }

    internal static string ResolveCrashLogPath(string? baseDirectory = null, DateTime? now = null)
    {
        var timestamp = now ?? DateTime.Now;
        return Path.Combine(ResolveLogDirectory(baseDirectory), $"crash_{timestamp:yyyyMMdd_HHmmss}.log");
    }

    internal static string SummarizeProcessError(string? stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr))
        {
            return "No stderr output.";
        }

        using var reader = new StringReader(stderr);
        var firstLine = reader.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return "Stderr contained only whitespace.";
        }

        const int maxLength = 240;
        return firstLine.Length <= maxLength
            ? firstLine
            : $"{firstLine[..maxLength]}...";
    }

    internal static void WriteEntry(string logPath, string level, string area, string message, Exception? ex = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(level);
        ArgumentException.ThrowIfNullOrWhiteSpace(area);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var directory = Path.GetDirectoryName(logPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var builder = new StringBuilder();
        builder.Append('[')
            .Append(DateTime.Now.ToString("O"))
            .Append("] ")
            .Append(level)
            .Append(' ')
            .Append(area)
            .Append(": ")
            .AppendLine(message);

        if (ex is not null)
        {
            builder.AppendLine(ex.ToString());
        }

        lock (Sync)
        {
            File.AppendAllText(logPath, builder.ToString(), Utf8NoBom);
        }
    }

    private static void Log(string level, string area, string message, Exception? ex)
    {
        try
        {
            Observer?.Invoke(level, area, message, ex);
        }
        catch
        {
            // Test observers should never interfere with production diagnostics.
        }

        try
        {
            var logPath = ResolveDiagnosticsLogPath();
            WriteEntry(logPath, level, area, message, ex);
        }
        catch
        {
            // Diagnostics should never crash the application.
        }
    }
}
