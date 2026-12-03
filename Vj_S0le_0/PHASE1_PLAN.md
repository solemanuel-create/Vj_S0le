# PHASE 1 — MOTOR BÁSICO — PLAN

**Data Início:** 2026-12-04 (planejado)  
**Status:** Implementada; Gate 1 parcialmente validado. O smoke de 60 s passou 60±2 FPS em 1280×720. Em 1920×1080, o FBO acelerado ficou em 37,79 FPS na Intel UHD e 57,36–59,66 FPS em tres execucoes na GTX 1650, mas a faixa de amostras nao atende 60±2.

---

## 📋 Objetivo

Implementar **janela WPF com OpenGL viewport e Main Loop estável a 60 FPS**, estabelecendo a base para todas as próximas fases.

**Gate de Fase 1:**
- [x] RenderControl abre sem erro (smoke local)
- [ ] Loop roda a 60±2 FPS por 1 minuto em 1920×1080 (Intel UHD: 37,79 FPS; GTX 1650: medias 57,36–59,66, mas amostras 47,25–64,17)
- [x] FPS log válido (smokes de 60 s e 90 s)
- [x] Falha simulada não derruba core
- [x] Threads/handles observados por 90 s; contagens estaveis apos inicializacao
- [x] AI_HANDOFF.md atualizado

**Evidencia local (2026-12-03):** Build Release sem avisos/erros. A implementacao usa `DispatcherTimer` (prioridade Render, intervalo de 1 ms) e acumulador de fase para limitar `DoRender()` a 60 Hz. Em 1280×720, smoke de 60 s em Intel UHD / OpenGL 4.6.0: media 59,96 FPS, 59 amostras entre 58,12 e 61,75. No FBO acelerado, smoke de 60,7 s com viewport confirmado em 1920×1080: media 37,79 FPS, faixa 33,97–43,10 em 59 amostras; `DoRender()` levou em media 12,39 ms (maximo 53,92 ms). O processo encerrou com `shutdown clean`; o renderer foi Intel UHD / OpenGL 4.6.0. O alvo nao foi atingido.

**Benchmark GTX 1650 (2026-12-03):** Preferencia de GPU do Windows configurada temporariamente para alto desempenho no executavel de teste e restaurada ao final. Tres smokes de ~60 s com viewport confirmado em 1920×1080 usaram OpenGL 4.6.0 / NVIDIA 621.14 / GTX 1650: medias de 59,66, 59,66 e 57,36 FPS; faixa combinada de amostras 47,25–64,17, portanto o gate continua falhando. No smoke instrumentado, o callback `OpenGLDraw` levou em media 0,04 ms (maximo 9,74 ms), contra `DoRender()` em 9,26 ms de media (maximo 56,64 ms), indicando que a maior parte do custo/variacao ocorre fora do callback da aplicacao, no provider/apresentacao. Todas as execucoes terminaram com `shutdown clean`. O uso da GTX variou entre 17–25% durante as leituras e havia atividade de desktop; nao foi uma medicao de GPU completamente ociosa.

**Experimento de pacing (revertido):** Descartar a fase acumulada com `% 1.0` apos atrasos reduziu o smoke GTX de 60,9 s para 52,03 FPS (42,92–56,30), com `DoRender()` medio de 8,17 ms e maximo de 61,89 ms. O comportamento foi revertido; o codigo atual preserva o acumulador anterior.

**Perfil do caminho de apresentacao:** O codigo SharpGL 3.1.1 do provider FBO chama `gl.ReadPixels` para copiar o framebuffer a um DIBSection; `OpenGLControl.DoRender()` converte/apresenta essa imagem no WPF. A alternativa `DIBSection` foi testada duas vezes em 1920×1057 (57,12 FPS e 59,97 FPS), mas reporta `GDI Generic` / OpenGL 1.1.0, ou seja, renderer por software; foi descartada como substituto para o caminho acelerado. Tambem foi tentado configurar `UseWriteableBitmapForRendering` no XAML, mas a DLL instalada nao expoe essa propriedade ao XAML (erro MC3072), e a tentativa foi revertida. O XAML final continua em `RenderContextType=FBO`. Referencias: [FBORenderContextProvider](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL/RenderContextProviders/FBORenderContextProvider.cs) e [OpenGLControl](https://github.com/dwmkerr/sharpgl/blob/v3.1.1/source/SharpGL/Core/SharpGL.WPF/OpenGLControl.xaml.cs).

Uma tentativa anterior de remover clear de depth/stencil nao melhorou (37,58 FPS, 33,63–60,76) e foi revertida. Dois processos preexistentes permaneceram sem janelas e sem CPU/working set relevantes; nao foram encerrados. Em soak de 90 s a 1280×720, threads/handles/working set estabilizaram apos inicializacao (16–21 threads, 693–697 handles, 212,3–218,9 MB). Smokes curtos terminaram limpos, e a falha simulada foi isolada.

**Validacao visual local:** OpenGL, overlay de FPS/status e controles aparecem corretamente em janela 1280×720 e maximizados em area de conteudo 1920×1057. Para medir a resolucao pedida, a janela foi executada sem moldura e o `GetClientRect` confirmou viewport de 1920×1080. A inicializacao padrao continua 1280×720; em resolucao nativa o caminho acelerado FBO nao atende 60 FPS.

---

## 🛠️ Tarefas Detalhadas

### Tarefa 1.1: Projeto WPF + App Shell

**Deliverable:**
- `App.xaml` — Recursos, estilos, tema escuro
- `App.xaml.cs` — Inicialização, error handling
- `MainWindow.xaml` — Layout com SharpGL.WPF RenderControl
- `MainWindow.xaml.cs` — Code-behind, eventos

**Código esperado:**

```xaml
<!-- MainWindow.xaml -->
<Window>
	<Grid Background="#1E1E1E">
		<glWpf:OpenGLControl x:Name="OpenGLControl"
							Background="#000000"
							MouseDown="OpenGLControl_MouseDown"
							Render="OpenGLControl_Render"/>
		<TextBlock x:Name="FpsText" 
				  Foreground="Lime" 
				  FontSize="12"
				  Margin="10,10,0,0"/>
	</Grid>
</Window>
```

**Critério:**
- Janela abre 1920x1080
- RenderControl renderiza sem erro
- Fundo preto (OpenGL clear)
- FPS text visível no canto

**Tempo estimado:** 2–3 horas

---

### Tarefa 1.2: Main Loop & Frame Timing

**Deliverable:**
- `MainLoop.cs` — Orchestrador de updates
- `FrameTimer.cs` — Cálculo de deltaTime e FPS
- `DispatcherTimer` com prioridade Render, `Stopwatch` e acumulador de fase para limitar o render manual a 60 Hz

**Pseudocódigo:**

```csharp
private void OnRenderTimerTick(object? sender, EventArgs e)
{
	var now = Stopwatch.GetTimestamp();
	if (_previousRenderingTimestamp == 0)
	{
		_previousRenderingTimestamp = now;
		return;
	}

	var elapsed = (now - _previousRenderingTimestamp) / (double)Stopwatch.Frequency;
	_previousRenderingTimestamp = now;
	_renderPhase += elapsed * 60.0;
	if (_renderPhase < 1.0) return;
	_renderPhase -= 1.0;
	GlControl.DoRender();
}
```

**Critério:**
- Amostras de FPS entre 58 e 62 durante 60 segundos
- deltaTime consistente (±5% variance)
- Logging preciso

**Tempo estimado:** 3–4 horas

---

### Tarefa 1.3: IModule Interface & ModuleManager

**Deliverable:**
- `IModule.cs` — Contrato de módulo
- `ModuleManager.cs` — Orquestração de lifecycle
- `CoreModule.cs` — Implementação base

**Interface:**

```csharp
public interface IModule
{
	string Name { get; }
	void Initialize();
	void Update(double deltaTime);
	void Render();
	void Shutdown();
	bool IsHealthy { get; }
}

public class ModuleManager
{
	private List<IModule> modules = new();

	public void AddModule(IModule module) { modules.Add(module); }
	public void RemoveModule(IModule module) { modules.Remove(module); }

	public void InitializeAll()
	{
		foreach (var m in modules)
		{
			try { m.Initialize(); }
			catch (Exception ex) 
			{ 
				Logger.Error($"Module {m.Name} init failed", ex);
				// Module desabilitado, core continua
			}
		}
	}

	public void UpdateAll(double dt)
	{
		foreach (var m in modules)
		{
			if (!m.IsHealthy) continue;
			try { m.Update(dt); }
			catch (Exception ex) 
			{ 
				Logger.Error($"Module {m.Name} update failed", ex);
				// Log, não crash
			}
		}
	}

	public void RenderAll()
	{
		foreach (var m in modules)
		{
			if (!m.IsHealthy) continue;
			try { m.Render(); }
			catch (Exception ex) 
			{ 
				Logger.Error($"Module {m.Name} render failed", ex);
				// Skip frame, continue
			}
		}
	}
}
```

**Critério:**
- Módulo criado e registrado
- Lifecycle chamado corretamente
- Exception em módulo não afeta core

**Tempo estimado:** 2–3 horas

---

### Tarefa 1.4: OpenGL Viewport & Clear

**Deliverable:**
- `RenderModule.cs` — Inicializa OpenGL, gerencia contexto
- Viewport setup (1920x1080)
- Clear buffer a cada frame

**Pseudocódigo:**

```csharp
public class RenderModule : IModule
{
	public string Name => "RenderModule";

	public void Initialize()
	{
		GL.ClearColor(0f, 0f, 0f, 1f);
		GL.Enable(OpenGL.GL_DEPTH_TEST);
		Logger.Info($"OpenGL {GL.GetString(OpenGL.GL_VERSION)}");
	}

	public void Render()
	{
		GL.Clear(OpenGL.GL_COLOR_BUFFER_BIT | OpenGL.GL_DEPTH_BUFFER_BIT);
		// Render commands
	}
}
```

**Critério:**
- OpenGL version >= 4.5
- Viewport renderiza sem erro
- Fundo preto claro

**Tempo estimado:** 1–2 horas

---

### Tarefa 1.5: FPS Counter & Logging

**Deliverable:**
- `Logger.cs` — Sistema de logging (console + arquivo)
- FPS display no canto da janela
- Performance log em `logs/performance.log`

**Formato log:**

```
2026-12-04T13:30:00.123Z [INFO] [RenderModule] OpenGL Version: 4.6
2026-12-04T13:30:00.145Z [DEBUG] Frame: 60.1 FPS, dt=16.65ms
2026-12-04T13:30:00.161Z [DEBUG] Frame: 59.9 FPS, dt=16.68ms
```

**Critério:**
- Log válido por 60 segundos
- FPS visualizado na tela
- Sem erros em loggings

**Tempo estimado:** 2–3 horas

---

### Tarefa 1.6: Isolamento de Falhas & Encerramento Limpo

**Deliverable:**
- `ErrorHandler.cs` — Tratamento global de exceptions
- Teste de falha simulada
- Verificação de vazamento de threads/handles

**Teste Simulado:**

```csharp
// Em Update(), simular erro
if (simulateModuleFailure)
{
	throw new Exception("Simulated module failure");
}
// Core deve continuar, não crash
```

**Verificação de Vazamento:**

```bash
# Process Explorer (SysInternals)
# Abrir app, notar threads/handles
# Fechar 10x
# Verificar se volta para baseline
```

**Critério:**
- 10 open/close cycles
- Threads/handles retornam para baseline
- No dangling resources
- Error tratado gracefully

**Tempo estimado:** 3–4 horas

---

## 📊 Arquitetura esperada

```
Vj_S0le_0/
├─ App.xaml
├─ App.xaml.cs
├─ MainWindow.xaml
├─ MainWindow.xaml.cs
├─ Core/
│  ├─ IModule.cs
│  ├─ ModuleManager.cs
│  ├─ CoreModule.cs
│  ├─ Logger.cs
│  ├─ ErrorHandler.cs
│  └─ FrameTimer.cs
├─ Render/
│  └─ RenderModule.cs
├─ logs/
│  └─ (logs gerados em runtime)
└─ obj/, bin/ (build artifacts)
```

---

## ✅ Critério de Pronto Phase 1

| Item | Status | Verificação |
|------|--------|-------------|
| **Janela abre** | [ ] | XAML inicia 1280x720; viewport/HUD verificados maximizados em 1920x1057; FPS em tamanho nativo falha |
| **OpenGL inicia** | [x] | Log: OpenGL 4.6.0, Intel UHD |
| **Loop roda** | [ ] | 1280x720 passou (59,96); em 1920x1080, Intel UHD ficou em 37,79 FPS e GTX 1650 em 57,36–59,66 de media, com amostras fora de 58–62 |
| **FPS log válido** | [x] | Smoke adicional de 90 s: media 59,99; faixa 57,98–62,40 |
| **Falha simulada** | [x] | Erro do modulo registrado; render recupera e core continua |
| **No vazamento** | [x] | Amostragem externa por 90 s: contagens estaveis apos inicializacao |
| **Build Release** | [x] | `dotnet build -c Release` sem erros/avisos |

---

## 🚀 Próximos Passos Após Phase 1

- **Phase 2 — Projetos:** Save/Load JSON
- **Phase 3 — Sistema Visual:** Mídia, webcam
- **Phase 4 — Saídas:** Segunda tela
- Continuação até **Phase 7 — MIDI** (MVP completo)

---

## 📚 Referências Técnicas

| Referência | Link |
|-----------|------|
| **WPF Rendering** | https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/ |
| **SharpGL** | https://github.com/dwmkerr/sharpgl |
| **OpenGL 4.5 Spec** | https://www.khronos.org/opengl/specs/gl/glspec45.core.pdf |
| **Learn OpenGL** | https://learnopengl.com |

---

## ⏱️ Estimativa Total

| Tarefa | Horas | Acumulado |
|--------|-------|-----------|
| 1.1 WPF Shell | 3 | 3 |
| 1.2 Main Loop | 3 | 6 |
| 1.3 IModule | 2 | 8 |
| 1.4 OpenGL | 1 | 9 |
| 1.5 Logging | 2 | 11 |
| 1.6 Error Handling | 3 | 14 |
| **Total** | | **14 horas** |

**Realista:** 15–18 horas (com debugging, testes, ajustes)

---

## 🔄 Fluxo Git Phase 1

```bash
# 1. Criar branch de feature
git checkout -b feature/phase-1-motor-basico

# 2. Implementar tarefas 1.1 — 1.6
# (commit a cada tarefa completa)

git commit -m "🚀 Phase 1.1: WPF Shell + MainWindow
- App.xaml, App.xaml.cs
- MainWindow.xaml, MainWindow.xaml.cs
- SharpGL.WPF RenderControl
[ESCRITO] Build, não testado em runtime"

git commit -m "🚀 Phase 1.2: Main Loop + Frame Timing
- MainLoop.cs, FrameTimer.cs
- DispatcherTimer + 60 Hz phase accumulator
- 60 FPS target
[PENDENTE] Amostras de 1 s dentro de 60±2 FPS por 60+ segundos"

# ... (commits por tarefa)

# 3. Push branch
git push -u origin feature/phase-1-motor-basico

# 4. Criar PR no GitHub
# (PR description com checklist de Gate 1)

# 5. Review + Merge
git checkout main
git pull
```

---

**Próximo:** Iniciar Tarefa 1.1 — WPF Shell & MainWindow

---

*Plano criado: 2026-12-03*  
*Status: 🔄 Pronto para iniciar após push GitHub*
