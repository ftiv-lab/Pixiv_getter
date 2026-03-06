using System;
using System.IO;
using PixivGetterGui.Services;

namespace PixivGetterGui.Tests;

public class GuiDiagnosticsTests
{
    [Fact]
    public void ResolveDiagnosticsLogPath_CreatesLogsDirectoryUnderBaseDirectory()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-gui-diagnostics-");
        try
        {
            var now = new DateTime(2026, 3, 6, 12, 34, 56, DateTimeKind.Local);

            var logPath = GuiDiagnostics.ResolveDiagnosticsLogPath(tempRoot.FullName, now);

            Assert.Equal(
                Path.Combine(tempRoot.FullName, "logs", "gui_diagnostics_20260306.log"),
                logPath);
            Assert.True(Directory.Exists(Path.Combine(tempRoot.FullName, "logs")));
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void WriteEntry_AppendsLevelAreaMessageAndException()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-gui-diagnostics-");
        try
        {
            var logPath = Path.Combine(tempRoot.FullName, "logs", "gui_diagnostics.log");

            GuiDiagnostics.WriteEntry(
                logPath,
                "ERROR",
                "Test.Area",
                "Something failed.",
                new InvalidOperationException("boom"));

            var text = File.ReadAllText(logPath);
            Assert.Contains("ERROR Test.Area: Something failed.", text);
            Assert.Contains("InvalidOperationException", text);
            Assert.Contains("boom", text);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("", "No stderr output.")]
    [InlineData("   ", "No stderr output.")]
    [InlineData("first line\r\nsecond line", "first line")]
    public void SummarizeProcessError_ReturnsSingleUsefulLine(string stderr, string expected)
    {
        var summary = GuiDiagnostics.SummarizeProcessError(stderr);
        Assert.Equal(expected, summary);
    }
}
