using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

public sealed class HandTrackingStatusContractTests
{
    [Fact]
    public void WaitingAndStaleHandTrackingExplainHowToRestoreThePipeline()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Vj_S0le_0.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var source = File.ReadAllText(Path.Combine(root!.FullName, "Vj_S0le_0", "MainWindow.Tracking.cs"));

        Assert.Contains("Aguardando sidecar MediaPipe", source);
        Assert.Contains("tools/handtrack/requirements.txt", source);
        Assert.Contains("tools/handtrack/hand_track_osc.py", source);
        Assert.Contains("OSC In", source);
        Assert.Contains("hand_osc:stale", source);
    }
}
