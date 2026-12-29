using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da remoção do Hand Tracking (Fase 24, 2026-12-28): o sidecar
/// tools/handtrack, o parser HandLandmarkCore, o handler OSC /vj/hand/lm,
/// o setting finger_mode e os emissores de dedo u_finger_* não voltam por
/// engano.
/// </summary>
public sealed class HandTrackingRemovedContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void Sidecar_And_Core_Are_Gone()
    {
        var root = RepoRoot();
        Assert.False(Directory.Exists(Path.Combine(root, "tools", "handtrack")));
        Assert.False(File.Exists(Path.Combine(root, "Vj_S0le_0", "Tracking", "HandLandmarkCore.cs")));
        Assert.False(File.Exists(Path.Combine(root, "Vj_S0le_0", "Tracking", "OneEuroFilter.cs")));
    }

    [Fact]
    public void No_HandOsc_Or_Finger_Remnants_In_App_Source()
    {
        var app = Path.Combine(RepoRoot(), "Vj_S0le_0");
        var files = Directory.GetFiles(app, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(app, "*.xaml", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        var banned = new[] { "hand_osc", "HandLandmarkCore", "u_finger_", "vj/hand/lm", "tools/handtrack", "FingerMode" };
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var needle in banned)
                Assert.False(text.Contains(needle, StringComparison.Ordinal),
                    $"{Path.GetFileName(file)} ainda contém '{needle}'");
        }
    }

    [Fact]
    public void Library_Shaders_Have_No_Finger_Emitters()
    {
        var dir = Path.Combine(RepoRoot(), "Vj_S0le_0", "ShaderLibrary");
        var files = Directory.GetFiles(dir, "*.fs");
        Assert.NotEmpty(files);
        foreach (var path in files)
        {
            var src = File.ReadAllText(path);
            Assert.DoesNotContain("u_finger_", src);
            Assert.DoesNotContain("Finger emitters", src);
        }
    }

    [Fact]
    public void TrackingSettings_Has_No_FingerMode_And_Keeps_Default_Source()
    {
        var settings = new Vj_S0le_0.Project.TrackingSettings();
        Assert.Equal("kinect_skeleton", settings.Source);
        Assert.Null(typeof(Vj_S0le_0.Project.TrackingSettings)
            .GetProperty("FingerMode", BindingFlags.Public | BindingFlags.Instance));
    }
}
