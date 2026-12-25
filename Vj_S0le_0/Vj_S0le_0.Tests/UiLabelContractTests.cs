using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato de legibilidade da interface. O renderer já garante que PREVIEW é
/// um espelho não confirmado da COMPOSITION (ver PreviewCompositionTests);
/// estes testes impedem que rótulos antigos voltem a sugerir que existe uma
/// cena de preview separada ou que a MATRIX troca a saída do projetor.
/// </summary>
public class UiLabelContractTests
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

    private static string ReadSource(string relativePath)
        => File.ReadAllText(Path.Combine(RepoRoot(), relativePath));

    // I7: o code-behind virou partial em varios arquivos (MainWindow.*.cs).
    // Contratos que procuram handlers/metodos devem ler todos juntos.
    private static string ReadMainWindowCode()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0"), "MainWindow*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    // RenderModule também é partial (RenderModule.*.cs) — contratos do
    // renderer leem todas as partes, não só o arquivo principal.
    private static string ReadRenderModuleCode()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0", "Render"), "RenderModule*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    // ProjectDocument/ProjectStore também são parciais/por domínio
    // (ProjectDocument.*.cs, ProjectStore.*.cs) — contratos leem tudo junto.
    private static string ReadProjectDocumentCode()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0", "Project"), "ProjectDocument*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    private static string ReadProjectStoreCode()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0", "Project"), "ProjectStore*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    [Fact]
    public void PreviewAndCompositionUseTheRendererContract()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));

        Assert.Contains("Prévia · cena em edição", xaml);
        Assert.Contains("Igual ao programa", xaml);
        Assert.Contains("Programa · saída ao vivo", xaml);
        Assert.Contains("O QUE VAI À SAÍDA", xaml);
        Assert.DoesNotContain("GO LIVE alterna preview", xaml);
    }

    [Fact]
    public void Nv12WithoutDeclaredPitchNegotiatesStrideHintThenResolvesPerFrame()
    {
        var source = ReadSource(Path.Combine("Vj_S0le_0", "Media", "MediaFoundationVideoSource.cs"));

        // P1-3: NV12 sem MF_MT_DEFAULT_STRIDE não vai mais direto p/ WPF —
        // (1) retry de negociação com stride hint (decoder reporta o pitch
        // real); (2) se continuar sem stride, CopyNv12Auto resolve por frame
        // via IMF2DBuffer -> packed-length -> exceção -> fallback WPF.
        Assert.Contains("current.GetUINT32(MediaFoundationInterop.MF_MT_DEFAULT_STRIDE, out _) < 0", source);
        Assert.Contains("strideHint: true", source);
        Assert.Contains("MF NV12 stride negotiated via hint", source);
        Assert.Contains("CopyNv12Auto", source);
        Assert.Contains("IMF2DBuffer", source);
        Assert.Contains("use WPF video fallback", source);
    }

    [Fact]
    public void MatrixExplainsRowsAndColumns()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));

        Assert.Contains("LINHA=LAYER / COLUNA=CENA", xaml);
        Assert.Contains("Cada pad é um clipe da layer", xaml);
        Assert.Contains("LINHA=LAYER / COLUNA=CENA", xaml);
    }

    [Fact]
    public void LayerShaderPicker_IsVisibleOnEachLayerRowAndSeparateFromGlobalFx()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var panels = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.Panels.cs"));

        Assert.Contains("// LAYERS · FRENTE NO TOPO", xaml);
        Assert.Contains("FX DA LAYER · Mídia (sem shader)", panels);
        Assert.Contains("FX DA LAYER · gen:", panels);
        Assert.Contains("FX GLOBAL", xaml);
        Assert.Contains("Os FX por layer são escolhidos na própria linha da fonte", xaml);
        Assert.Contains("SetLayerGenMode(pickerLayer", panels);
    }

    [Fact]
    public void ArtNetDiscoveryDoesNotBlockTheWpfDispatcher()
    {
        var code = ReadSource(Path.Combine("Vj_S0le_0", "Lighting", "LightingConfigWindow.xaml.cs"));
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "Lighting", "LightingConfigWindow.xaml"));

        Assert.Contains("private async void DiscoverNodes_Click", code, StringComparison.Ordinal);
        Assert.Contains("await System.Threading.Tasks.Task.Run(() => ArtNetDiscovery.Discover(null, 1500))", code, StringComparison.Ordinal);
        Assert.Contains("Preenche o IP no campo Destino", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("S.DmxInput.Target = ip", code, StringComparison.Ordinal);
    }

    [Fact]
    public void OpacityFaders_HaveScopeColorTicks()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));

        // I3: cor = escopo, rótulo = explícito (nunca cor sozinha). O tick é
        // um Rectangle fino imediatamente antes do rótulo: LAYER=ciano,
        // SURFACE/clip=magenta, SLICE=âmbar, MASTER/SENS (global/reatividade)=claro.
        static void AssertNearestTickBrush(string xaml, int labelIndex, string label, string brush)
        {
            var window = xaml.Substring(Math.Max(0, labelIndex - 500), Math.Min(500, labelIndex));
            var tick = window.LastIndexOf("Fill=\"{StaticResource ", StringComparison.Ordinal);
            Assert.True(tick >= 0, $"nenhum tick de escopo antes de {label}");
            var start = tick + "Fill=\"{StaticResource ".Length;
            var end = window.IndexOf('}', start);
            Assert.Equal(brush, window.Substring(start, end - start));
        }

        void AssertAllLabels(string label, string brush)
        {
            var needle = $"Text=\"{label}\"";
            var pos = 0;
            var found = 0;
            while ((pos = xaml.IndexOf(needle, pos, StringComparison.Ordinal)) >= 0)
            {
                AssertNearestTickBrush(xaml, pos, label, brush);
                found++;
                pos += needle.Length;
            }
            Assert.True(found > 0, $"{label} não encontrado");
        }

        AssertAllLabels("LAYER OPACITY", "Acc");
        AssertAllLabels("SURFACE OPACITY", "Mag");
        AssertAllLabels("SLICE OPACITY", "Amber");
        AssertAllLabels("MASTER", "Text");
        AssertAllLabels("SENS", "Text");
    }

    [Fact]
    public void UiWorkspaces_AreWired()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        // I7: code-behind virou partial em MainWindow.*.cs — o contrato
        // lê todos os partials juntos via ReadMainWindowCode().
        var cs = ReadMainWindowCode();
        var doc = ReadProjectDocumentCode();

        // I5 (schema v24): workspaces de layout — presets embutidos + arranjos
        // salvos em ui.workspaces; captura modo console, abas do inspector e
        // IsExpanded dos Expanders nomeados; restaura no ApplyProjectToRuntime.
        Assert.Contains("\"ui\"", doc);
        Assert.Contains("workspaces", doc);
        Assert.Contains("UiWorkspaceData", doc);
        Assert.Contains("WorkspaceCombo", xaml);
        Assert.Contains("WorkspaceSaveBtn", xaml);
        Assert.Contains("WorkspaceDeleteBtn", xaml);
        Assert.Contains("CaptureWorkspace", cs);
        Assert.Contains("ApplyWorkspaceLayout", cs);
        Assert.Contains("RestoreUiWorkspace", cs);
        Assert.Contains("BuiltInWorkspace", cs);
        Assert.Contains("ClipGrid = _liveClipGridView", cs);
        Assert.Contains("SetLiveDeckView(ws.ClipGrid)", cs);
    }

    [Fact]
    public void LiveDeckCanSwitchBetweenScenesAndLayerBySceneClipGrid()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        Assert.Contains("x:Name=\"ClipGridViewBtn\"", xaml);
        Assert.Contains("x:Name=\"LiveClipGridHost\"", xaml);
        Assert.Contains("x:Name=\"LayerMatrixSection\"", xaml);
        Assert.Contains("SetLiveDeckView(bool showGrid)", cs);
        Assert.Contains("Content = cellContent", cs);
        Assert.Contains("SceneIndex = sceneIndex, LayerIndex = layerIndex", cs);
        Assert.Contains("_scenes.SwitchTo(idx)", cs);
        Assert.Contains("else ApplyWorkspaceLayout(BuiltInWorkspace(\"performance\"), persistActive: false)", cs);
        Assert.Contains("x:Key=\"ClipPadBtn\"", xaml);
        Assert.Contains("Content=\"CLIP GRID\"", xaml);
    }

    [Fact]
    public void ClipAccent_AndFloatingPanels_AreWired()
    {
        var cs = ReadMainWindowCode();
        var doc = ReadProjectDocumentCode();
        var store = ReadProjectStoreCode();
        var scenes = ReadSource(Path.Combine("Vj_S0le_0", "Scenes", "SceneModule.cs"));

        // Schema v25: accent_color do clipe + ui.floating_panels persistidos.
        Assert.Contains("accent_color", doc);
        Assert.Contains("AccentColor", doc);
        Assert.Contains("floating_panels", doc);
        Assert.Contains("UiFloatPanelData", doc);
        Assert.Contains("CurrentSchemaVersion = 29", doc);

        // Cor do clipe: paleta no pad (botão direito) -> SetLayerAccent (raw).
        Assert.Contains("PadAccentPalette", cs);
        Assert.Contains("SetLayerAccent", scenes);
        Assert.Contains("MouseRightButtonDown", cs);

        // Painéis flutuantes persistidos: sync no float/closing/redock e
        // restore no ApplyProjectToRuntime; load blinda tabs inválidas.
        Assert.Contains("SyncFloatPanelToProject", cs);
        Assert.Contains("RestoreFloatingPanels", cs);
        Assert.Contains("_restoringFloats", cs);
        Assert.Contains("ui.floating_panels", store);
        Assert.Contains("PanelsForTabKnown", store);
    }

    [Fact]
    public void MatrixColumnHeader_IsTheLookTrigger()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        // I2: a coluna da MATRIX é o trigger do "look" — clique no cabeçalho
        // dispara a cena inteira via SwitchTo (mesmo caminho do TAKE/teclas),
        // enquanto células/lista/deck seguem em audição (SetEditingScene).
        Assert.Contains("MatrixColumnHeader_Click", cs);
        var handler = cs.IndexOf("MatrixColumnHeader_Click(object sender", StringComparison.Ordinal);
        var take = cs.IndexOf("_scenes.SwitchTo(idx)", handler, StringComparison.Ordinal);
        Assert.True(handler >= 0 && take > handler,
            "MatrixColumnHeader_Click deve chamar _scenes.SwitchTo(idx)");
        Assert.Contains("Text = \"TAKE\"", cs);
    }

    [Fact]
    public void HelpMenuItemsJumpToTheRequestedSection()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        foreach (var section in new[] { "HelpSecIntro", "HelpSecDmx", "HelpSecShortcuts", "HelpSecWall" })
        {
            Assert.Contains(section, xaml);
            Assert.Contains($"ShowHelp({section})", cs);
        }

        Assert.Contains("GoLiveText.Text = live ? \"Sair da tela cheia\" : \"Tela cheia\"", cs);
        Assert.Contains("WallBtnText.Text = wall ? \"Wall 2×2 ligado\"", cs);
    }

    [Fact]
    public void PanicDoesNotPretendToCutLighting()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));

        // PANIC desliga vídeo/FX/cinema, mas o domínio DMX é independente:
        // o operador precisa ser lembrado de que existe BLACKOUT separado.
        Assert.Contains("Não apaga a iluminação — use BLACKOUT em // LIGHT", xaml);
        Assert.Contains("são ações separadas por design", xaml);
    }

    [Fact]
    public void InspectorTabsCoverEveryScrollSection()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        // I1 fatias 1-2: abas por visibilidade — todo grupo do scroll precisa
        // estar dentro de um TabPanel*, e o handler precisa cobrir as 5 abas.
        foreach (var panel in new[]
                 {
                     "TabPanelFontes", "TabPanelMapa", "TabPanelLuz",
                     "TabPanelSchedule", "TabPanelSistemaA", "TabPanelSaida"
                 })
            Assert.Contains(panel, xaml);

        foreach (var tab in new[] { "fontes", "mapa", "luz", "sistema", "saida" })
            Assert.Contains($"\"{tab}\"", cs);

        Assert.Contains("InspectorTab_Click", cs);
        Assert.Contains("ShowInspectorTab", cs);
        Assert.Contains("IsKeyboardFocused", xaml);
        Assert.Contains("AutomationProperties.SetItemStatus", cs);
        Assert.Contains("Aba selecionada", cs);
    }

    [Fact]
    public void VideoPickDecodesEveryExtensionItOffersAndUsesPerLayerFit()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.VideoLocal.cs"));
        var media = ReadSource(Path.Combine("Vj_S0le_0", "Media", "MediaModule.cs"));

        // O seletor VIDEO LOCAL aceitava .mkv/.wmv/.ts/... mas o MediaModule só
        // decodificava 4 extensões — o resto virava MissingMediaSource (placeholder).
        foreach (var ext in new[] { ".mkv", ".m4v", ".wmv", ".ts", ".mpg", ".mpeg" })
            Assert.Contains($"\"{ext}\"", media);

        // MediaMode is global. Imported files must carry their own aspect
        // policy instead of changing how the existing scene layers render.
        var add = xaml.IndexOf("AddVideoFilesToScene", StringComparison.Ordinal);
        var fit = xaml.IndexOf("FitMode = \"fit\"", add, StringComparison.Ordinal);
        Assert.True(add >= 0 && fit > add,
            "Cada arquivo importado deve receber fit na própria layer");
        Assert.DoesNotContain("_render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void LayerGenMode_WiredFromPickerToPerLayerFbo()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();
        var render = ReadRenderModuleCode();
        var doc = ReadProjectDocumentCode();

        // Schema v22: LayerData.gen_mode + combo no inspector + setter no
        // SceneModule + caminho de render por layer (FBO próprio, fallback
        // para a mídia quando o modo é inválido/feedback).
        Assert.Contains("\"gen_mode\"", doc);
        Assert.Contains("LayerShaderCombo", xaml);
        Assert.Contains("LayerShaderCombo_SelectionChanged", xaml);
        Assert.Contains("AJUSTES DA LAYER SELECIONADA", xaml);
        Assert.Contains("FX DA LAYER · Mídia (sem shader)", ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.Panels.cs")));
        Assert.Contains("ESCALA DO SHADER NA LAYER", xaml);
        Assert.Contains("MISTURA SHADER / MÍDIA", xaml);
        Assert.Contains("↑ Frente", ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.Panels.cs")));
        Assert.Contains("↓ Fundo", ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.Panels.cs")));
        Assert.Contains("LayerGenScaleSlider_ValueChanged", xaml);
        Assert.Contains("LayerGenOpacitySlider_ValueChanged", xaml);
        Assert.Contains("SetLayerGenMode", cs);
        Assert.Contains("DrawSceneLayer", render);
        Assert.Contains("DrawGenLayerClip", render);
        Assert.Contains("ModeRequiresFeedback", render);
    }

    [Fact]
    public void MonitorLayerBounds_AndFxBadge_AreWired()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        // Separação visual por layer (padrão OBS bounding box / Resolume clip
        // bounds): o PREVIEW precisa do overlay Canvas interativo e dos badges
        // de FX global; o PROGRAM é o canvas GL (HwndHost — WPF não sobrepõe),
        // então seus badges/status vivem no header da área de saída.
        Assert.Contains("PreviewLayerOverlay", xaml);
        Assert.Contains("PreviewFxBadge", xaml);
        Assert.Contains("ProgramFxBadge", xaml);
        Assert.Contains("ProgramStatusText", xaml);
        Assert.Contains("RefreshLayerOverlays", cs);
        Assert.Contains("BuildLayerOverlay", cs);
        Assert.Contains("UniformToFill", cs);
        Assert.Contains("HasLayerDraft", cs);
    }

    [Fact]
    public void MissingMediaState_IsVisibleInLayerListAndMatrix()
    {
        var panels = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.Panels.cs"));
        var draw = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.GlDraw.cs"));
        Assert.Contains("MediaSourceState.Missing => \"MÍDIA AUSENTE\"", panels);
        Assert.Contains("MediaSourceState.Faulted => \"FALHA AO ABRIR\"", panels);
        Assert.Contains("ToolTip = $\"{failureLabel}: {layer.Source.LastError ?? uri}\"", panels);
        Assert.Contains("RefreshActiveMediaStatusIfChanged();", draw);
    }

    [Fact]
    public void EscapedModuleFailure_IsConnectedToGlobalStatus()
    {
        var draw = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.GlDraw.cs"));
        var manager = ReadSource(Path.Combine("Vj_S0le_0", "Core", "ModuleManager.cs"));

        Assert.Contains("_modules?.FaultSummary", draw);
        Assert.Contains("ManagerFaultedModules", manager);
        Assert.Contains("Falha em módulo:", manager);
    }

    [Fact]
    public void LayerFitMode_AndPreviewDrag_AreWired()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();
        var scenes = ReadSource(Path.Combine("Vj_S0le_0", "Scenes", "SceneModule.cs"));
        var render = ReadRenderModuleCode();
        var doc = ReadProjectDocumentCode();

        // fit_mode por layer (schema v23): combo + setter draftável + render.
        Assert.Contains("\"fit_mode\"", doc);
        Assert.Contains("LayerFitCombo", xaml);
        Assert.Contains("LayerFitCombo_SelectionChanged", xaml);
        Assert.Contains("SetLayerFitMode", scenes);
        Assert.Contains("EffectiveFitMode", render);

        // Composição direta no preview: bounds arrastáveis da layer
        // selecionada (mover + 8 handles) escrevem via SetLayerRect —
        // draft-aware durante a audição.
        Assert.Contains("LayerBoundsHit_Down", cs);
        Assert.Contains("PreviewLayerOverlay_MouseMove", xaml);
        Assert.Contains("PreviewLayerOverlay_MouseUp", xaml);
        Assert.Contains("_layerBoundsDragging", cs);
    }

    [Fact]
    public void OverlayBoundsTrackVisibleQuad_NotRawRect()
    {
        var cs = ReadMainWindowCode();

        // Bug real: em modo "fit" a mídia é letterboxed DENTRO do rect — os
        // handles desenhados no rect ficavam "fora do vídeo". O overlay deve
        // usar o quad visível (GetOverlayQuadPx) e o resize de layer
        // letterboxed é uniforme (aspecto travado na fonte; Shift = livre).
        Assert.Contains("GetOverlayQuadPx", cs);
        Assert.Contains("OverlayFitLocksAspect", cs);
        Assert.Contains("FitLocked", cs);
        Assert.Contains("ModifierKeys.Shift", cs);
    }

    [Fact]
    public void LayerChips_AndInspectorGenModes_AreWired()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        // Resolume-style layer deck: chips sobre o preview (select/×/+)
        // e card // GENERATIVE MODE no inspector com os mesmos botões de
        // modo do GenModePanel da strip (highlight compartilhado).
        Assert.Contains("LayerChipsPanel", xaml);
        Assert.Contains("LayerChipAddBtn", xaml);
        Assert.Contains("RefreshLayerChips", cs);
        Assert.Contains("InspectorGenPanel", xaml);
        Assert.Contains("InspectorGenPanel", cs);
        Assert.Contains("DeleteSelectedLayer", cs);
    }

    [Fact]
    public void LayerPads_UseRawIndex_AndToggleVisibility()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        // Fase B (pads MIDI): a grade // PADS endereça layers pelo índice
        // RAW — o mesmo target dos mappings MIDI layer.* — para que layers
        // ocultas continuem visíveis/apagadas e religáveis pelo pad.
        Assert.Contains("LayerPadsPanel", xaml);
        Assert.Contains("RefreshLayerPads", cs);
        Assert.Contains("ToggleLayerVisible", cs);
        Assert.Contains("SelectLayerByRawIndex", cs);
    }

    [Fact]
    public void MediaBank_IsWired()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();
        var scenes = ReadSource(Path.Combine("Vj_S0le_0", "Scenes", "SceneModule.cs"));

        // I9: o browser de mídia renderiza MediaBank do projeto; adicionar ao
        // banco e enviar à cena são caminhos separados e persistidos.
        Assert.Contains("MediaBankPanel", xaml);
        Assert.Contains("MediaBankAddBtn_Click", xaml);
        Assert.Contains("MediaBankRescanBtn_Click", xaml);
        Assert.Contains("RefreshMediaBank", cs);
        Assert.Contains("AddMediaBankEntries", scenes);
        Assert.Contains("AddVideoFilesToScene", cs);
    }

    [Fact]
    public void FloatingPanel_IsWired()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();

        // I6: botão ⧉ destaca a aba ativa do inspector em Window flutuante;
        // re-dock via fechar a janela ou clicar no placeholder.
        Assert.Contains("FloatPanelBtn", xaml);
        Assert.Contains("FloatPanelBtn_Click", xaml);
        Assert.Contains("ToggleFloatPanel", cs);
        Assert.Contains("RedockFloatPanel", cs);
        Assert.Contains("_floatElements", cs);
    }

    [Fact]
    public void EmptyScene_RendersBlack_NotPrimaryFallback()
    {
        var render = ReadRenderModuleCode();

        // Bug "tela branca": cena sem layers caía no fallback PrimarySource
        // (sample.png carregado no boot) e a tela mostrava a imagem de
        // exemplo em vez de preto. Todo call site com contexto de cena
        // (programa, preview de audição, wall, thumbnail, feed de remap)
        // deve passar allowPrimaryFallback:false — o fallback só sobrevive
        // no caminho legado sem SceneModule (DrawMedia com _scenes == null).
        Assert.Contains("DrawMediaFor(gl, _scenes?.Layers, _scenes == null)", render);
        Assert.Contains("DrawMediaFor(gl, scenes.LayersForScene(index), false)", render);
        Assert.Contains("DrawMediaFor(gl, layers, false)", render);
        Assert.Contains("DrawMediaFor(gl, scenes.EditingLayers, false)", render);
        Assert.Contains("DrawMediaFor(gl, sceneLayers, false)", render);
        Assert.Contains("DrawMediaFor(gl, null, false)", render);
    }
}
