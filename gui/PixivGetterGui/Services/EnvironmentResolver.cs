using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PixivGetterGui.Services;

public sealed record ResolvedPythonEnvironment(
    string RootDirectory,
    string PythonExecutable,
    string Source
);

public interface IEnvironmentResolver
{
    ResolvedPythonEnvironment? ResolvePythonEnvironment();
    string ResolveWorkingRoot();
}

public sealed class EnvironmentResolver : IEnvironmentResolver
{
    private readonly string _baseDirectory;
    private readonly Func<string> _getCurrentDirectory;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<string, bool> _directoryExists;
    private readonly Func<string, string> _readAllText;

    public EnvironmentResolver()
        : this(
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory,
            File.Exists,
            Directory.Exists,
            path => File.ReadAllText(path))
    {
    }

    internal EnvironmentResolver(
        string baseDirectory,
        Func<string> getCurrentDirectory,
        Func<string, bool> fileExists,
        Func<string, bool> directoryExists,
        Func<string, string> readAllText)
    {
        _baseDirectory = baseDirectory;
        _getCurrentDirectory = getCurrentDirectory;
        _fileExists = fileExists;
        _directoryExists = directoryExists;
        _readAllText = readAllText;
    }

    public ResolvedPythonEnvironment? ResolvePythonEnvironment()
    {
        var configPath = ResolveConfigJsonPath(_baseDirectory, _getCurrentDirectory, _fileExists);
        var repoRoot = ResolveRepositoryRoot(_baseDirectory, _getCurrentDirectory, _fileExists, _directoryExists);
        var workingRoot = ResolveWorkingRoot(configPath, repoRoot, _baseDirectory);

        var bundledPython = ResolveBundledPythonPath();
        if (bundledPython is not null)
        {
            return new ResolvedPythonEnvironment(workingRoot, bundledPython, "bundled");
        }

        var configuredPython = ResolveConfiguredPythonPath(configPath);
        if (configuredPython is not null)
        {
            return new ResolvedPythonEnvironment(workingRoot, configuredPython, "configured");
        }

        if (!string.IsNullOrWhiteSpace(repoRoot))
        {
            var repoPython = Path.Combine(repoRoot, ".venv", "Scripts", "python.exe");
            if (_fileExists(repoPython))
            {
                return new ResolvedPythonEnvironment(repoRoot, repoPython, "repo-venv");
            }
        }

        return null;
    }

    public string ResolveWorkingRoot()
    {
        var configPath = ResolveConfigJsonPath(_baseDirectory, _getCurrentDirectory, _fileExists);
        var repoRoot = ResolveRepositoryRoot(_baseDirectory, _getCurrentDirectory, _fileExists, _directoryExists);
        return ResolveWorkingRoot(configPath, repoRoot, _baseDirectory);
    }

    internal static string? ResolveConfigJsonPath(
        string? baseDirectory = null,
        Func<string>? getCurrentDirectory = null,
        Func<string, bool>? fileExists = null)
    {
        var exists = fileExists ?? File.Exists;
        foreach (var directory in EnumerateSearchDirectories(baseDirectory, getCurrentDirectory))
        {
            var dataCandidate = Path.Combine(directory, "data", "config.json");
            if (exists(dataCandidate))
            {
                return dataCandidate;
            }

            var exampleCandidate = Path.Combine(directory, "data", "config.example.json");
            if (exists(exampleCandidate))
            {
                return exampleCandidate;
            }

            var legacyCandidate = Path.Combine(directory, "config.json");
            if (exists(legacyCandidate))
            {
                return legacyCandidate;
            }
        }

        return null;
    }

    internal static string? ResolveRepositoryRoot(
        string? baseDirectory = null,
        Func<string>? getCurrentDirectory = null,
        Func<string, bool>? fileExists = null,
        Func<string, bool>? directoryExists = null)
    {
        var exists = fileExists ?? File.Exists;
        var dirExists = directoryExists ?? Directory.Exists;

        foreach (var directory in EnumerateSearchDirectories(baseDirectory, getCurrentDirectory))
        {
            var pyproject = Path.Combine(directory, "pyproject.toml");
            var srcPackage = Path.Combine(directory, "src", "pixiv_getter");
            if (exists(pyproject) && dirExists(srcPackage))
            {
                return directory;
            }
        }

        return null;
    }

    internal static string ResolveWorkingRoot(string? configPath, string? repoRoot, string baseDirectory)
    {
        if (!string.IsNullOrWhiteSpace(repoRoot))
        {
            return repoRoot;
        }

        if (!string.IsNullOrWhiteSpace(configPath))
        {
            return ResolveConfigBaseDirectory(configPath);
        }

        return baseDirectory;
    }

    internal static string ResolveConfigBaseDirectory(string configPath)
    {
        var configDirectory = Path.GetDirectoryName(configPath);
        if (string.IsNullOrWhiteSpace(configDirectory))
        {
            return Path.GetDirectoryName(configPath) ?? AppContext.BaseDirectory;
        }

        var dataDirectoryName = Path.GetFileName(configDirectory);
        if (string.Equals(dataDirectoryName, "data", StringComparison.OrdinalIgnoreCase))
        {
            var rootDirectory = Directory.GetParent(configDirectory)?.FullName;
            if (!string.IsNullOrWhiteSpace(rootDirectory))
            {
                return rootDirectory;
            }
        }

        return configDirectory;
    }

    private string? ResolveBundledPythonPath()
    {
        foreach (var candidate in EnumerateBundledPythonCandidates(_baseDirectory))
        {
            if (_fileExists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private string? ResolveConfiguredPythonPath(string? configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath) || !_fileExists(configPath))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(_readAllText(configPath));
            if (!document.RootElement.TryGetProperty("python_executable", out var property)
                || property.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var rawValue = property.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return null;
            }

            var candidate = Path.IsPathRooted(rawValue)
                ? rawValue
                : Path.GetFullPath(Path.Combine(ResolveConfigBaseDirectory(configPath), rawValue));

            return _fileExists(candidate) ? candidate : null;
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> EnumerateBundledPythonCandidates(string baseDirectory)
    {
        yield return Path.Combine(baseDirectory, "python.exe");
        yield return Path.Combine(baseDirectory, "python", "python.exe");
        yield return Path.Combine(baseDirectory, "runtime", "python.exe");
        yield return Path.Combine(baseDirectory, "runtime", "python", "python.exe");
    }

    private static IEnumerable<string> EnumerateSearchDirectories(
        string? baseDirectory,
        Func<string>? getCurrentDirectory)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var startDirectory in EnumerateStartDirectories(baseDirectory, getCurrentDirectory))
        {
            if (string.IsNullOrWhiteSpace(startDirectory))
            {
                continue;
            }

            var cursor = new DirectoryInfo(startDirectory);
            for (var i = 0; i < 12 && cursor is not null; i++)
            {
                if (visited.Add(cursor.FullName))
                {
                    yield return cursor.FullName;
                }

                cursor = cursor.Parent;
            }
        }
    }

    private static IEnumerable<string> EnumerateStartDirectories(
        string? baseDirectory,
        Func<string>? getCurrentDirectory)
    {
        if (!string.IsNullOrWhiteSpace(baseDirectory))
        {
            yield return baseDirectory;
        }

        string? currentDirectory = null;
        try
        {
            currentDirectory = (getCurrentDirectory ?? Directory.GetCurrentDirectory).Invoke();
        }
        catch
        {
            currentDirectory = null;
        }

        if (!string.IsNullOrWhiteSpace(currentDirectory))
        {
            yield return currentDirectory;
        }
    }
}
