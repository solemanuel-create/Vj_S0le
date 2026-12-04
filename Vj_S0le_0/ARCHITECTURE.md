# ARCHITECTURE.md

Visão geral da arquitetura, componentes, módulos e contratos.

## Hierarquia

```
┌─────────────────────────────────────────────┐
│          Application (WPF Main)             │
│  - MainWindow.xaml                          │
│  - App.xaml.cs                              │
└────────────────┬────────────────────────────┘
				 │
		┌────────▼─────────┐
		│ ModuleManager    │ (Orquestra módulos)
		└────────┬─────────┘
				 │
	┌────────────┼────────────┬──────────────┬─────────────┐
	│            │            │              │             │
┌───▼───┐  ┌────▼────┐  ┌────▼────┐  ┌──────▼─────┐  ┌────▼─────┐
│ Core  │  │ Project │  │  Media  │  │   Render   │  │   MIDI   │
│Module │  │ Module  │  │ Module  │  │  Module    │  │  Module  │
└───────┘  └─────────┘  └─────────┘  └────────────┘  └──────────┘

[Fase 1]   [Fase 2]    [Fase 3]      [Fase 1]       [Fase 7]
```

## Componentes Principais

### 1. **Core Module** (Fase 1)
- Loop principal (Main Loop)
- FPS counter e performance logging
- Event dispatcher
- Lifecycle management

**Responsabilidades:**
- Inicializar todos os módulos
- Tick de update (deltaTime)
- Coordenar shutdown limpo

**Interface:**
```csharp
public interface ICoreModule : IModule
{
	event EventHandler<FrameEventArgs> OnFrameStart;
	event EventHandler<FrameEventArgs> OnFrameEnd;
	double DeltaTime { get; }
	int FPS { get; }
}
```

### 2. **Project Module** (Fase 2)
- Save/Load projetos (JSON)
- Autosave
- Backup rotativo
- Detecção de corrupção

**Responsabilidades:**
- Serialização de estado
- Versionamento de schema
- Migrações entre versões

**Interface:**
```csharp
public interface IProjectModule : IModule
{
	void CreateProject(string name);
	void OpenProject(string path);
	void SaveProject();
	void AutoSave();
	bool ValidateProject(string path);
}
```

### 3. **Media Module** (Fase 3)
- Carregamento de imagens, vídeos
- Webcam integration
- Media library
- Fallback para mídia ausente

**Responsabilidades:**
- Cache de mídia
- Detecção de erro (arquivo, webcam)
- Transformações (resize, crop, format)

**Interface:**
```csharp
public interface IMediaModule : IModule
{
	ITexture LoadImage(string path);
	IVideoTexture LoadVideo(string path);
	IWebcamTexture GetWebcam(int deviceId);
	void UnloadMedia(string resourceId);
}
```

### 4. **Render Module** (Fase 1)
- OpenGL viewport
- Quad renderer
- Shader management (futuro Fase 10)
- Compositing

**Responsabilidades:**
- Renderização de geometria
- State management (matrizes, blending)
- Swap buffers

**Interface:**
```csharp
public interface IRenderModule : IModule
{
	void SetViewport(int width, int height);
	void Clear();
	void DrawQuad(ITexture texture, Matrix4 transform);
	void Present();
}
```

### 5. **MIDI Module** (Fase 7)
- MIDI In/Out
- MIDI Learn
- Mapeamento de controles

**Responsabilidades:**
- Enumeração de dispositivos
- Recepção de events
- Envio de CC/Note

**Interface:**
```csharp
public interface IMIDIModule : IModule
{
	void ConnectInput(string deviceName);
	void ConnectOutput(string deviceName);
	event EventHandler<MIDIEventArgs> OnMIDIMessage;
}
```

### 6. **Audio Module** (Fase 9)
- Captura winmm waveIn (PCM 16-bit mono 48 kHz)
- FFT radix-2 + janela Hann (2048)
- Bandas low/mid/high, RMS, onsets e BPM

**Responsabilidades:**
- Abrir/fechar a entrada em `A`/`--audio`, com fechamento seguro (`_closing` + callback em voo)
- Copiar amostras no callback e analisar na thread de UI
- Expor nível/espectro para o overlay GL e o HUD

**Implementado em** `Audio/AudioInterop.cs` + `Audio/AudioModule.cs` (settings no schema v6, bloco `audio`).

### 7. **Shader Module** (Fase 10)
- Biblioteca de fragment shaders GLSL (`.fs/.frag/.glsl`) e ISF Generator (`.isf`)
- Compilação/link sob demanda no contexto GL do `RenderModule`
- Uniformes de tempo, resolução, alpha e bandas de áudio

**Responsabilidades:**
- Enumerar a biblioteca em `BaseDirectory/shaders`, importar por `--shader` e persistir o arquivo ativo
- Parsear o header ISF (DESCRIPTION/CATEGORY/INPUTS) e montar o prólogo com `TIME`/`RENDERSIZE`/inputs
- Reportar erros de compilação sem derrubar o render
- Desenhar um quad fullscreen com blend sobre a cena

**Implementado em** `Shaders/ShaderModule.cs` (estado/parse) + `RenderModule` (GL), settings no schema v7, bloco `shader`.

## Fluxo de Inicialização

```
1. App starts
   ↓
2. ModuleManager created
   ↓
3. CoreModule.Initialize()
   ↓
4. ProjectModule.Initialize()
   ↓
5. MediaModule.Initialize()
   ↓
6. RenderModule.Initialize()
   ↓
7. MainLoop starts
   ├─→ CoreModule.Update(dt)
   ├─→ ProjectModule.Update(dt)
   ├─→ MediaModule.Update(dt)
   ├─→ RenderModule.Render()
   └─→ Repeat
```

## Fluxo de Shutdown

```
1. User closes app / Ctrl+C
   ↓
2. MainLoop.Stop()
   ↓
3. RenderModule.Shutdown()
   ↓
4. MediaModule.Shutdown()
   ↓
5. ProjectModule.Shutdown() [Autosave]
   ↓
6. CoreModule.Shutdown()
   ↓
7. Exit
```

## Isolamento de Falhas

Cada módulo deve ser resistente a:
- Inicialização falha → módulo desabilitado, core continua
- Exception durante Update → logada, módulo marcado unhealthy
- Exception durante Render → skip frame, não afeta ciclo seguinte
- Shutdown → cleanup robusto (not null-checking)

```csharp
try
{
	module.Update(dt);
}
catch (Exception ex)
{
	Logger.Error($"Module {module.Name} update failed", ex);
	module.MarkUnhealthy();
	// Core continua
}
```

## Contrato de IModule

Toda classe que implementa `IModule` deve garantir:

```csharp
public interface IModule
{
	string Name { get; }

	// Chamado uma vez na startup
	void Initialize();

	// Chamado a cada frame (~60 FPS)
	void Update(double deltaTime);

	// Chamado a cada frame após Update (render thread safe)
	void Render();

	// Chamado uma vez no shutdown
	void Shutdown();

	// Readonly health status
	bool IsHealthy { get; }
}
```

**Garantias:**
- `Initialize()` completa ou lança com mensagem clara
- `Update()` não bloqueia (< 1ms alvo)
- `Render()` não usa dados de outro módulo sem lock
- `Shutdown()` sempre completa (mesmo com erro)
- `IsHealthy` reflete estado real

## Fases de Implementação

| Fase | Componentes | Novo |
|------|------------|------|
| **0** | Fundação, stack, docs | — |
| **1** | Core, Render | Loop, FPS, janela |
| **2** | Project | Save/load JSON |
| **3** | Media | Imagem, vídeo, webcam |
| **4** | — | Preview, segunda tela |
| **5** | — | Cenas, presets, transições |
| **6** | — | Video Mapping |
| **7** | MIDI | MIDI Learn, mapeamento |
| **8+** | Audio, Shaders, etc | Extensões |

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87
