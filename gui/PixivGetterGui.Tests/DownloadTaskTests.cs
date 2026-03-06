using PixivGetterGui.Models;

namespace PixivGetterGui.Tests;

public class DownloadTaskTests
{
    [Fact]
    public void Constructor_SetsProperties()
    {
        var task = new DownloadTask("user", 12345, "public", "fast", 10, 3, true);

        Assert.Equal("user", task.Mode);
        Assert.Equal(12345, task.TargetId);
        Assert.Equal("public", task.Restrict);
        Assert.Equal("fast", task.Speed);
        Assert.Equal(10, task.Limit);
        Assert.Equal(3, task.RetryCount);
        Assert.True(task.DryRun);
        Assert.Equal(Models.TaskStatus.Pending, task.Status);
    }

    [Fact]
    public void DisplayName_BookmarksMode_ShowsCorrectly()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);

        Assert.Equal("bookmarks (5件)", task.DisplayName);
    }

    [Fact]
    public void DisplayName_UserModeWithId_ShowsIdAndLimit()
    {
        var task = new DownloadTask("user", 12345, null, "normal", 10, 3, false);

        Assert.Equal("user:12345 (10件)", task.DisplayName);
    }

    [Fact]
    public void DisplayName_DryRun_ShowsDryTag()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 5, 3, true);

        Assert.Contains("[dry]", task.DisplayName);
    }

    [Fact]
    public void DisplayName_ZeroLimit_OmitsLimitSuffix()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 0, 3, false);

        Assert.Equal("bookmarks", task.DisplayName);
    }

    [Fact]
    public void StatusIcon_ReflectsStatus()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);

        Assert.Equal("\u2500", task.StatusIcon); // Pending: ─

        task.Status = Models.TaskStatus.Running;
        Assert.Equal("\u25B6", task.StatusIcon); // Running: ▶

        task.Status = Models.TaskStatus.Completed;
        Assert.Equal("\u2713", task.StatusIcon); // Completed: ✓

        task.Status = Models.TaskStatus.Failed;
        Assert.Equal("\u2717", task.StatusIcon); // Failed: ✗

        task.Status = Models.TaskStatus.Cancelled;
        Assert.Equal("\u25A0", task.StatusIcon); // Cancelled: ■
    }

    [Fact]
    public void PropertyChanged_FiresOnStatusChange()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);
        var changedProperties = new List<string>();
        task.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        task.Status = Models.TaskStatus.Running;

        Assert.Contains("Status", changedProperties);
    }

    [Fact]
    public void PropertyChanged_FiresOnProgressUpdate()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);
        var changedProperties = new List<string>();
        task.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        task.Processed = 3;
        task.Downloaded = 2;
        task.Skipped = 1;
        task.Failed = 0;
        task.ProgressPercent = 60.0;
        task.CurrentTitle = "test_image.png";

        Assert.Contains("Processed", changedProperties);
        Assert.Contains("Downloaded", changedProperties);
        Assert.Contains("Skipped", changedProperties);
        Assert.Contains("ProgressPercent", changedProperties);
        Assert.Contains("CurrentTitle", changedProperties);
    }

    [Fact]
    public void Id_IsUniquePerInstance()
    {
        var task1 = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);
        var task2 = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);

        Assert.NotEqual(task1.Id, task2.Id);
    }

    [Fact]
    public void StartTime_EndTime_CanBeSet()
    {
        var task = new DownloadTask("bookmarks", null, null, "normal", 5, 3, false);

        Assert.Null(task.StartTime);
        Assert.Null(task.EndTime);

        var now = DateTime.Now;
        task.StartTime = now;
        task.EndTime = now.AddSeconds(30);

        Assert.Equal(now, task.StartTime);
        Assert.Equal(now.AddSeconds(30), task.EndTime);
    }
}
