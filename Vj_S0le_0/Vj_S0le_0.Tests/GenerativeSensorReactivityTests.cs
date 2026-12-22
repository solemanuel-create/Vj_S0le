using System;
using System.IO;
using Vj_S0le_0.Generative;
using Xunit;

namespace Vj_S0le_0.Tests;

public sealed class GenerativeSensorReactivityTests
{
    [Fact]
    public void EveryGenerativeModeAppliesTheCommonCameraTrackingAndDepthPass()
    {
        foreach (var mode in GenerativeModule.Modes)
        {
            var source = GenerativeModule.SourceForModeName(mode);
            Assert.False(string.IsNullOrWhiteSpace(source), $"mode {mode} has no source");
            Assert.Contains("vec3 applyInputReactivity", source);
            Assert.Contains("gl_FragColor.rgb = applyInputReactivity", source);
            Assert.Contains("uniform sampler2D u_video;", source);
            Assert.Contains("uniform sampler2D u_depth;", source);
        }
    }

    [Fact]
    public void RendererBindsVideoAndDepthForGlobalAndPerLayerGenerativePasses()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Vj_S0le_0.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var renderDir = Path.Combine(root!.FullName, "Vj_S0le_0", "Render");
        var source = File.ReadAllText(Path.Combine(renderDir, "RenderModule.Generative.cs"));

        Assert.Contains("BindDepthTexture(gl, uniforms);", source);
        Assert.Contains("BindDepthTexture(gl, _genUniforms);", source);
        Assert.Contains("BindDepthTexture(gl, entry.Uniforms);", source);
        Assert.Contains("u_video\", \"u_video_on\", \"u_cam_on\", \"u_depth\", \"u_depth_on", source);
        Assert.Contains("_genVideoSrc is WebcamMediaSource or KinectMediaSource or NdiMediaSource", source);
    }
}
