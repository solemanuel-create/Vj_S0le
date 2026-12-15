using System;
using System.IO;
using System.Linq;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Fase C — preset APC: SeedApcMappings semeia os mappings convencionais
/// (pads=layer.visible, faders=layer.opacity, cenas=scene.switch) sem
/// sobrescrever controles já mapeados. Não abre device — o seed é lógica
/// pura sobre Settings.Mappings.
/// </summary>
public class MidiModuleTests : IDisposable
{
    private readonly string _dir;

    public MidiModuleTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "vj-midi-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private (MidiModule Midi, SceneModule Scenes, ProjectModule Project) Create(int layerCount = 3)
    {
        var logger = new NullLogger();
        var project = new ProjectModule(logger, Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize();
        var media = new MediaModule(logger);
        var scenes = new SceneModule(project, media, logger);
        scenes.Initialize();
        var scene = project.Current.Scenes[scenes.ActiveSceneIndex];
        for (var i = 0; i < layerCount; i++)
            scene.Layers.Add(new LayerData { Name = $"l{i}", MediaUri = "", Visible = true });
        scenes.Reapply();
        return (new MidiModule(project, scenes, logger), scenes, project);
    }

    [Fact]
    public void SeedApcMappings_Apc25_PadsFadersScenes_Select()
    {
        var (midi, _, project) = Create(layerCount: 3);

        var added = midi.SeedApcMappings("apc25");
        // 3 pads + 3 faders + 3 selects + min(5, cenas) scene buttons.
        var expected = 3 + 3 + 3 + Math.Min(5, project.Current.Scenes.Count);
        Assert.Equal(expected, added);
        Assert.Equal(expected, project.Current.Midi.Mappings.Count);

        Assert.Contains(project.Current.Midi.Mappings,
            m => m.Action == "layer.visible" && m.Control == "note" && m.Number == 0 && m.Target == "0");
        Assert.Contains(project.Current.Midi.Mappings,
            m => m.Action == "layer.opacity" && m.Control == "cc" && m.Number == 7 && m.Channel == 0);
        Assert.Contains(project.Current.Midi.Mappings,
            m => m.Action == "layer.select" && m.Control == "note" && m.Number == 64);
        Assert.Contains(project.Current.Midi.Mappings,
            m => m.Action == "scene.switch" && m.Control == "note" && m.Number == 82);

        // Segunda chamada não duplica (dedupe por control/number/channel).
        Assert.Equal(0, midi.SeedApcMappings("apc25"));
        Assert.Equal(expected, project.Current.Midi.Mappings.Count);
    }

    [Fact]
    public void SeedApcMappings_Apc40_UsesTrackChannels()
    {
        var (midi, _, project) = Create(layerCount: 6);

        var added = midi.SeedApcMappings("apc40");
        // 6 pads (tracks ch0-1) + 6 faders? não — faders só até 8 layers,
        // aqui 6 layers -> 6 faders + 5 scenes.
        Assert.Equal(6 + 6 + Math.Min(5, project.Current.Scenes.Count), added);

        // layer 5 -> track 1, linha 0 -> note 53 ch1 (channel 1).
        Assert.Contains(project.Current.Midi.Mappings,
            m => m.Action == "layer.visible" && m.Control == "note" && m.Number == 53 && m.Channel == 1 && m.Target == "5");
    }

    [Fact]
    public void SeedApcMappings_RespectsExistingLearn()
    {
        var (midi, _, project) = Create(layerCount: 2);

        // Learn manual ocupa note 0 ch-1 antes do seed — preset não pode
        // sobrescrever (mesmo control/number/channel).
        project.Current.Midi.Mappings.Add(new MidiMappingData
        {
            Control = "note", Number = 0, Channel = -1,
            Action = "scene.switch", Target = "0"
        });

        midi.SeedApcMappings("apc25");
        var pad0 = project.Current.Midi.Mappings
            .Where(m => m.Control == "note" && m.Number == 0 && m.Channel == -1)
            .ToList();
        Assert.Single(pad0);
        Assert.Equal("scene.switch", pad0[0].Action); // learn manual preservado
        Assert.Equal("layer.visible", project.Current.Midi.Mappings
            .First(m => m.Number == 1 && m.Control == "note").Action);
    }

    [Fact]
    public void SeedApcMappings_UnknownPreset_AddsNothing()
    {
        var (midi, _, project) = Create();
        Assert.Equal(0, midi.SeedApcMappings("novation"));
        Assert.Empty(project.Current.Midi.Mappings);
    }
}
