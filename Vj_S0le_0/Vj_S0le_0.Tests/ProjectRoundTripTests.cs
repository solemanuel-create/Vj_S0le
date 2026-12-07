using System;
using System.IO;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Phase 2 gate in code: create -> save -> "close" (fresh store/module) ->
/// open must yield the exact same state fingerprint. The fingerprint is the
/// save-state checksum idea: it ignores wall-clock noise (modified_at) and
/// compares everything that actually defines the project.
/// </summary>
public class ProjectRoundTripTests : IDisposable
{
    private readonly string _dir;

    public ProjectRoundTripTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "vj-roundtrip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort */ }
    }

    [Fact]
    public void Fingerprint_IgnoresModifiedAt_ButDetectsStateChange()
    {
        var doc = new ProjectDocument { Name = "fp", ModifiedAt = DateTimeOffset.UnixEpoch };
        var before = doc.Fingerprint();

        doc.ModifiedAt = DateTimeOffset.UtcNow.AddDays(3);
        Assert.Equal(before, doc.Fingerprint());

        doc.OutputTransform.Scale = 0.5;
        Assert.NotEqual(before, doc.Fingerprint());

        var other = doc.Clone();
        Assert.True(doc.StateEquals(other));
        other.Name = "changed";
        Assert.False(doc.StateEquals(other));
    }

    [Fact]
    public void VerifyRoundTrip_WithFreshStore_ComparesWholeDocument()
    {
        var path = Path.Combine(_dir, "deep.vjs0le.json");
        var store = new ProjectStore(new NullLogger());
        var doc = BuildFullDocument();

        var result = store.VerifyRoundTrip(doc, path);

        Assert.True(result.Ok);
        Assert.Equal(result.ExpectedFingerprint, result.ActualFingerprint);
        var reopened = new ProjectStore(new NullLogger()).Load(path);
        Assert.True(reopened.StateEquals(doc));
        Assert.Equal("projector", reopened.AdvancedOutput.Screens[0].Name);
        Assert.Equal("smoke-midi", reopened.Midi.InputDevice);
        Assert.Equal(4242, reopened.Generative.Seed);
    }

    [Fact]
    public void Module_SaveCloseOpen_RestoresIdenticalFingerprint()
    {
        var path = Path.Combine(_dir, "module.vjs0le.json");
        var module = new ProjectModule(new NullLogger(), path, TimeSpan.FromHours(1), rememberRecent: false);
        module.Initialize();
        module.Replace(BuildFullDocument(), "test");
        var expected = module.Current.Fingerprint();
        module.SaveNow("test-save");

        // A brand-new module instance is the closest thing to closing the app
        // and opening it again: nothing from the first instance is reused.
        var reopened = new ProjectModule(new NullLogger(), path, TimeSpan.FromHours(1), rememberRecent: false);
        reopened.Initialize();

        Assert.Equal(expected, reopened.Current.Fingerprint());
        Assert.True(reopened.Current.StateEquals(module.Current));
        Assert.False(reopened.IsDirty);
    }

    [Fact]
    public void Reload_DiscardsUnsavedChanges_AndReappliesDiskState()
    {
        var path = Path.Combine(_dir, "reload.vjs0le.json");
        var module = new ProjectModule(new NullLogger(), path, TimeSpan.FromHours(1), rememberRecent: false);
        module.Initialize();
        module.Replace(BuildFullDocument(), "test");
        module.SaveNow("saved");
        var saved = module.Current.Fingerprint();

        module.Current.Name = "unsaved";
        module.MarkDirty("unsaved");
        module.Reload();

        Assert.Equal(saved, module.Current.Fingerprint());
        Assert.False(module.IsDirty);
    }

    private static ProjectDocument BuildFullDocument()
    {
        var doc = new ProjectDocument { Name = "roundtrip-full" };
        doc.Metadata["test"] = "phase2";

        var scene = new SceneData { Name = "Scene A" };
        scene.Layers.Add(new LayerData
        {
            Name = "fg",
            MediaUri = "fg.png",
            Opacity = 0.42,
            Loop = "pingpong",
            InPoint = 0.5,
            OutPoint = 2.5,
            Speed = 1.5
        });
        doc.Scenes.Add(scene);
        doc.Settings.ActiveScene = 0;

        var preset = new PresetData { Name = "Preset A", SceneId = scene.Id };
        preset.Layers.Add(new PresetLayerData { LayerId = scene.Layers[0].Id, Opacity = 0.33, Visible = true });
        doc.Presets.Add(preset);

        doc.Surfaces.Add(new SurfaceData
        {
            Name = "surface",
            MediaUri = "surface.png",
            Opacity = 0.9,
            Corners = SurfaceCorner.Inset(0.1, 0.2, 0.9, 0.8),
            MaskMode = "feather",
            MaskFeather = 0.11
        });

        doc.Midi.InputDevice = "smoke-midi";
        doc.Midi.Mappings.Add(new MidiMappingData { Control = "cc", Number = 77, Channel = 3, Action = "layer.opacity", Target = "0" });

        doc.Piano.Enabled = true;
        doc.Piano.GridX = 5;
        doc.Piano.RootNote = 48;
        doc.Piano.Decay = 0.3;

        doc.Audio.Enabled = true;
        doc.Audio.InputDevice = "smoke-audio";
        doc.Audio.Gain = 1.7;
        doc.Audio.FftSize = 1024;

        doc.Shader.Enabled = true;
        doc.Shader.File = "smoke.frag";
        doc.Shader.Alpha = 0.6;

        doc.Generative.Enabled = true;
        doc.Generative.Mode = "feedback";
        doc.Generative.Speed = 2.5;
        doc.Generative.Seed = 4242;

        doc.Cinema.Enabled = true;
        doc.Cinema.Position = 12.5;
        doc.Cinema.Bpm = 128;
        doc.Cinema.Cues.Add(new CinemaCueData { Time = 2, Action = "layer.opacity", Target = "0", Value = 0.25, Lead = 0.1 });

        doc.Wall.Screens.AddRange(new[] { 0, 1 });
        doc.Wall.Scenes.AddRange(new[] { 1, 0 });
        doc.Wall.ConsoleScreen = 0;

        doc.OutputTransform.Scale = 0.87;
        doc.OutputTransform.OffsetX = 0.11;
        doc.OutputTransform.OffsetY = -0.07;

        doc.AdvancedOutput.Enabled = true;
        doc.AdvancedOutput.EditorMode = "input";
        doc.AdvancedOutput.TestCard = true;
        var screen = new AdvancedScreenData { Name = "projector", Width = 1280, Height = 720 };
        screen.Slices.Add(new AdvancedSliceData
        {
            Name = "slice",
            Opacity = 0.66,
            SourceSurfaceId = "surface",
            InputRect = new AdvancedRect { X = 0.1, Y = 0.2, Width = 0.6, Height = 0.5 }
        });
        doc.AdvancedOutput.Screens.Add(screen);

        doc.MediaBank.Add(new MediaBankEntry { Uri = "bank.png", Name = "bank" });

        return doc;
    }
}
