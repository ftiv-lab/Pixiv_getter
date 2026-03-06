using System;
using System.IO;
using PixivGetterGui.Services;

namespace PixivGetterGui.Tests;

public class EnvironmentResolverTests
{
    [Fact]
    public void ResolvePythonEnvironment_PrefersBundledPython()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-env-");
        try
        {
            var appRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "app"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "data"));
            var bundledDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "python"));
            var bundledPython = Path.Combine(bundledDirectory.FullName, "python.exe");
            var configuredPython = Path.Combine(appRoot.FullName, "configured-python.exe");
            var configPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(bundledPython, string.Empty);
            File.WriteAllText(configuredPython, string.Empty);
            File.WriteAllText(configPath, $$"""{"python_executable":"{{configuredPython.Replace("\\", "\\\\")}}"}""");

            var resolver = new EnvironmentResolver(
                appRoot.FullName,
                () => appRoot.FullName,
                File.Exists,
                Directory.Exists,
                File.ReadAllText);

            var environment = resolver.ResolvePythonEnvironment();

            Assert.NotNull(environment);
            Assert.Equal("bundled", environment!.Source);
            Assert.Equal(bundledPython, environment.PythonExecutable);
            Assert.Equal(appRoot.FullName, environment.RootDirectory);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolvePythonEnvironment_UsesConfiguredPythonFromConfig()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-env-");
        try
        {
            var appRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "app"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "bin", "Release"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "data"));
            var runtimeDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "runtime"));
            var configuredPython = Path.Combine(runtimeDirectory.FullName, "python.exe");
            var configPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(configuredPython, string.Empty);
            File.WriteAllText(configPath, """{"python_executable":"runtime\\python.exe"}""");

            var resolver = new EnvironmentResolver(
                baseDirectory.FullName,
                () => baseDirectory.FullName,
                File.Exists,
                Directory.Exists,
                File.ReadAllText);

            var environment = resolver.ResolvePythonEnvironment();

            Assert.NotNull(environment);
            Assert.Equal("configured", environment!.Source);
            Assert.Equal(configuredPython, environment.PythonExecutable);
            Assert.Equal(appRoot.FullName, environment.RootDirectory);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolvePythonEnvironment_UsesConfiguredPythonFromExampleWhenRuntimeConfigIsMissing()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-env-");
        try
        {
            var appRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "app"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "bin", "Release"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "data"));
            var runtimeDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "runtime"));
            var configuredPython = Path.Combine(runtimeDirectory.FullName, "python.exe");
            var configPath = Path.Combine(dataDirectory.FullName, "config.example.json");

            File.WriteAllText(configuredPython, string.Empty);
            File.WriteAllText(configPath, """{"python_executable":"runtime\\python.exe"}""");

            var resolver = new EnvironmentResolver(
                baseDirectory.FullName,
                () => baseDirectory.FullName,
                File.Exists,
                Directory.Exists,
                File.ReadAllText);

            var environment = resolver.ResolvePythonEnvironment();

            Assert.NotNull(environment);
            Assert.Equal("configured", environment!.Source);
            Assert.Equal(configuredPython, environment.PythonExecutable);
            Assert.Equal(appRoot.FullName, environment.RootDirectory);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolvePythonEnvironment_FallsBackToRepoVenv()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-env-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "gui", "PixivGetterGui", "bin", "Release"));
            var srcPackage = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "src", "pixiv_getter"));
            var venvScripts = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, ".venv", "Scripts"));
            var repoPython = Path.Combine(venvScripts.FullName, "python.exe");

            File.WriteAllText(Path.Combine(repoRoot.FullName, "pyproject.toml"), "[project]\nname='pixiv-getter'\n");
            File.WriteAllText(Path.Combine(srcPackage.FullName, "__init__.py"), string.Empty);
            File.WriteAllText(repoPython, string.Empty);

            var resolver = new EnvironmentResolver(
                baseDirectory.FullName,
                () => baseDirectory.FullName,
                File.Exists,
                Directory.Exists,
                File.ReadAllText);

            var environment = resolver.ResolvePythonEnvironment();

            Assert.NotNull(environment);
            Assert.Equal("repo-venv", environment!.Source);
            Assert.Equal(repoPython, environment.PythonExecutable);
            Assert.Equal(repoRoot.FullName, environment.RootDirectory);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveConfigJsonPath_PrefersRuntimeConfigThenExampleThenLegacy()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-env-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var nestedBase = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "gui", "PixivGetterGui", "bin", "Release"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var legacyPath = Path.Combine(repoRoot.FullName, "config.json");
            var examplePath = Path.Combine(dataDirectory.FullName, "config.example.json");
            var runtimePath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(legacyPath, "{}");
            File.WriteAllText(examplePath, "{}");

            Assert.Equal(examplePath, EnvironmentResolver.ResolveConfigJsonPath(nestedBase.FullName));

            File.WriteAllText(runtimePath, "{}");

            Assert.Equal(runtimePath, EnvironmentResolver.ResolveConfigJsonPath(nestedBase.FullName));
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveWorkingRoot_UsesConfigBaseDirectoryWhenRepoMissing()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-env-");
        try
        {
            var appRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "app"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "bin", "Release"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(appRoot.FullName, "data"));
            var configPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(configPath, "{}");

            var resolver = new EnvironmentResolver(
                baseDirectory.FullName,
                () => baseDirectory.FullName,
                File.Exists,
                Directory.Exists,
                File.ReadAllText);

            var workingRoot = resolver.ResolveWorkingRoot();

            Assert.Equal(appRoot.FullName, workingRoot);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }
}
