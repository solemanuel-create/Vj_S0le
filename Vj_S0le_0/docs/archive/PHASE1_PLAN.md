# PHASE 1 — MOTOR BÁSICO — PLAN

**Data Início:** 2026-12-04 (planejado)  
**Status:** 🔄 Pronto para iniciar (Gate 0 ✅ aprovado)

---

## 📋 Objetivo

Implementar **janela WPF com OpenGL viewport e Main Loop estável a 60 FPS**, estabelecendo a base para todas as próximas fases.

**Gate de Fase 1:**
- [ ] RenderControl abre sem erro
- [ ] Loop roda a 60±2 FPS por 1 minuto
- [ ] FPS log válido
- [ ] Falha simulada não derruba core
- [ ] Sem vazamento de threads/handles
- [ ] AI_HANDOFF.md atualizado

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
- Integração com `CompositionTarget.Rendering`

**Pseudocódigo:**

```csharp
public class MainLoop
{
	private Stopwatch frameTimer;
	private double targetFps = 60.0;
	private double actualFps = 0.0;

	public void Start()
	{
		CompositionTarget.Rendering += CompositionTarget_Rendering;
	}

	private void CompositionTarget_Rendering(object sender, RenderingEventArgs e)
	{
		var deltaTime = (e.Time - frameTimer.Elapsed).TotalSeconds;

		// Update all modules
		UpdateModules(deltaTime);

		// Render all modules
		RenderModules();

		actualFps = 1.0 / deltaTime;
		Logger.Debug($"Frame: {actualFps:F1} FPS, dt={deltaTime*1000:F2}ms");
	}
}
```

**Critério:**
- FPS >= 55, <= 65 durante 60 segundos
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
| **Janela abre** | [ ] | `dotnet run` → janela 1920x1080 |
| **OpenGL inicia** | [ ] | Console: "OpenGL Version: X.X.X" |
| **Loop roda** | [ ] | FPS display: 60±2 por 60s |
| **FPS log válido** | [ ] | `logs/performance.log` com 60+ linhas |
| **Falha simulada** | [ ] | Throw exception, core continua |
| **No vazamento** | [ ] | Process Explorer: threads/handles OK |
| **Build Release** | [ ] | `dotnet build -c Release` sem erro |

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
- CompositionTarget.Rendering integration
- 60 FPS target
[EXECUTADO] 60±2 FPS, 60+ segundos"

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
