using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

/// <summary>
/// Video wall: the window spans the union of the listed screens and each
/// screen renders one cell mapped to a scene index (parallel to Screens).
/// </summary>
public sealed class WallSettings
{
    public const string NoShader = "@none";
    public const string EmptySource = "@empty";

    /// <summary>Empty source uses the project scene. Other values are media URIs.</summary>
    [JsonPropertyName("sources")]
    public List<string> Sources { get; set; } = new();

    [JsonPropertyName("cell_enabled")]
    public List<bool> CellEnabled { get; set; } = new();

    /// <summary>-1 shows all enabled areas.</summary>
    [JsonPropertyName("solo_cell")]
    public int SoloCell { get; set; } = -1;

    public bool IsCellVisible(int index)
        => index >= 0 && index < 4 && (SoloCell < 0 || SoloCell == index)
            && (CellEnabled == null || index >= CellEnabled.Count || CellEnabled[index]);

    /// <summary>Library file per cell. Empty inherits the global shader.</summary>
    [JsonPropertyName("shaders")]
    public List<string> Shaders { get; set; } = new();

    [JsonPropertyName("calibrations")]
    public List<WallCalibration> Calibrations { get; set; } = new();

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Monitor indexes (System.Windows.Forms.Screen.AllScreens order).</summary>
    [JsonPropertyName("screens")]
    public List<int> Screens { get; set; } = new();

    /// <summary>Scene index per cell; falls back to index % scene count.</summary>
    [JsonPropertyName("scenes")]
    public List<int> Scenes { get; set; } = new();

    /// <summary>
    /// Split the current viewport into 4 quadrant cells instead of spanning
    /// physical screens — useful for a single 4K output or preview/testing.
    /// </summary>
    [JsonPropertyName("quadrants")]
    public bool Quadrants { get; set; }

    /// <summary>
    /// Screen index reserved for the console chrome (Resolume-style advanced
    /// output): the window still spans all wall screens and video renders on
    /// every cell, but the UI panels are confined to this screen's rect —
    /// the other screens show clean fullscreen output. -1 = chrome everywhere.
    /// </summary>
    [JsonPropertyName("console_screen")]
    public int ConsoleScreen { get; set; } = -1;

    /// <summary>
    /// Per-cell mode only: every cell renders the ACTIVE scene (single
    /// program mirrored across screens) instead of the per-cell Scenes[]
    /// assignment. Scene switches propagate live to all cells.
    /// </summary>
    [JsonPropertyName("mirror")]
    public bool Mirror { get; set; }
}

/// <summary>
/// Global output transform (Resolume Output Transformation style): scales and
/// repositions the whole composed program inside the viewport — used to fit
/// content to a projector/screen of a different aspect or to push part of the
/// canvas off-edge. Applied to media+generative+shader; mapping surfaces stay
/// in absolute window space.
/// </summary>
public sealed class OutputTransformSettings
{
    /// <summary>Uniform scale of the program, 0.05..8 (1 = fill viewport).</summary>
    [JsonPropertyName("scale")]
    public double Scale { get; set; } = 1.0;

    /// <summary>Horizontal offset as a fraction of viewport width (-1..1).</summary>
    [JsonPropertyName("offset_x")]
    public double OffsetX { get; set; }

    /// <summary>Vertical offset as a fraction of viewport height (-1..1).</summary>
    [JsonPropertyName("offset_y")]
    public double OffsetY { get; set; }

    /// <summary>Rotation in degrees around the output center (-180..180).</summary>
    [JsonPropertyName("rotation")]
    public double Rotation { get; set; }

    /// <summary>Mirror the program horizontally (Resolume-style flip).</summary>
    [JsonPropertyName("mirror_x")]
    public bool MirrorX { get; set; }

    /// <summary>Mirror the program vertically.</summary>
    [JsonPropertyName("mirror_y")]
    public bool MirrorY { get; set; }

    /// <summary>Crop fractions 0..0.45 removed from each edge of the
    /// composition before the transform — crop+scale combined lets the VJ
    /// cut dead space without touching layers.</summary>
    [JsonPropertyName("crop_left")]
    public double CropLeft { get; set; }
    [JsonPropertyName("crop_top")]
    public double CropTop { get; set; }
    [JsonPropertyName("crop_right")]
    public double CropRight { get; set; }
    [JsonPropertyName("crop_bottom")]
    public double CropBottom { get; set; }
}

/// <summary>
/// Dedicated clean-feed output window (Resolume/MadMapper-style program
/// out): a borderless fullscreen window on a chosen display fed every frame
/// by the composition FBO at a fixed program resolution — independent of
/// the UI window size.
/// </summary>
public sealed class ProgramOutSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Forms.Screen index of the target display; -1 = auto
    /// (first screen that is not the primary/console).</summary>
    [JsonPropertyName("screen")]
    public int Screen { get; set; } = -1;

    /// <summary>Stable display identity (Forms.Screen.DeviceName, e.g.
    /// "\\.\DISPLAY5"). Preferred over the volatile index when re-resolving
    /// the target after hot-plug / display topology changes.</summary>
    [JsonPropertyName("screen_device")]
    public string? ScreenDevice { get; set; }

    /// <summary>Program render resolution in pixels; 0x0 = native
    /// resolution of the target display.</summary>
    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }
}

