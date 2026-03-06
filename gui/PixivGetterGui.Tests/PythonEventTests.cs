using PixivGetterGui.Services;

namespace PixivGetterGui.Tests;

public class PythonEventTests
{
    [Fact]
    public void FromOutputLine_ValidProgressJson_ParsesCorrectly()
    {
        var line = """{"type":"progress","processed":3,"downloaded":2,"skipped":1,"failed":0,"title":"Test Title"}""";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.Equal("progress", evt.Type);
        Assert.Equal(3, evt.Processed);
        Assert.Equal(2, evt.Downloaded);
        Assert.Equal(1, evt.Skipped);
        Assert.Equal(0, evt.Failed);
        Assert.Equal("Test Title", evt.Title);
    }

    [Fact]
    public void FromOutputLine_StartEvent_ParsesModeAndLimit()
    {
        var line = """{"type":"start","mode":"bookmarks","limit":10}""";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.Equal("start", evt.Type);
        Assert.Equal("bookmarks", evt.Mode);
        Assert.Equal(10, evt.Limit);
    }

    [Fact]
    public void FromOutputLine_DoneEvent_ParsesTotals()
    {
        var line = """{"type":"done","total":5,"downloaded":3,"skipped":1,"failed":1}""";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.Equal("done", evt.Type);
        Assert.Equal(5, evt.Total);
        Assert.Equal(3, evt.Downloaded);
        Assert.Equal(1, evt.Skipped);
        Assert.Equal(1, evt.Failed);
    }

    [Fact]
    public void FromOutputLine_ErrorEvent_ParsesCategoryAndMessage()
    {
        var line = """{"type":"error","category":"network","message":"Connection timeout"}""";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.Equal("error", evt.Type);
        Assert.Equal("network", evt.Category);
        Assert.Equal("Connection timeout", evt.Message);
    }

    [Fact]
    public void FromOutputLine_InvalidJson_ReturnsLogWithMessage()
    {
        var line = "This is not JSON, just a plain log line";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.Equal("log", evt.Type);
        Assert.Equal(line, evt.Message);
    }

    [Fact]
    public void FromOutputLine_EmptyLine_ReturnsDefaultEvent()
    {
        var evt = PythonEvent.FromOutputLine("");

        Assert.Equal("log", evt.Type);
        Assert.Null(evt.Message);
    }

    [Fact]
    public void FromOutputLine_NullLine_ReturnsDefaultEvent()
    {
        var evt = PythonEvent.FromOutputLine(null!);

        Assert.Equal("log", evt.Type);
    }

    [Fact]
    public void FromOutputLine_TimestampParsing_Works()
    {
        var line = """{"type":"start","timestamp":"2026-03-01T12:00:00+09:00"}""";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.NotNull(evt.Timestamp);
        Assert.Equal(2026, evt.Timestamp!.Value.Year);
    }

    [Fact]
    public void FromOutputLine_MissingFields_DefaultsToNull()
    {
        var line = """{"type":"progress"}""";

        var evt = PythonEvent.FromOutputLine(line);

        Assert.Equal("progress", evt.Type);
        Assert.Null(evt.Processed);
        Assert.Null(evt.Downloaded);
        Assert.Null(evt.Title);
    }
}
