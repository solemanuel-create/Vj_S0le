# DECISIONS.md

Architecture Decision Records (ADRs) — Decisões técnicas que bloqueiam ou direcionam a arquitetura.

---

## ADR-001: Stack Linguagem, Framework e Renderização

**Data:** 2026-12-03  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

Projeto audiovisual para VJ, videoarte, instalações e performance requer:
- Rapidez de desenvolvimento
- Suporte profissional a Windows 11
- Renderização de baixa latência
- Integração com periféricos (MIDI, webcam, segunda tela)
- Comunidade ativa e documentação

### Alternativas Consideradas

| Alternativa | Vantagens | Riscos | Decisão |
|-------------|-----------|--------|---------|
| **C# / .NET 9 + WPF + OpenGL (SharpGL)** | UI nativa Windows, renderização customizável, integração periféricos, comunidade .NET forte | .NET 9 saiu de suporte em 2026-11-10; SharpGL é comunidade mantida | ✅ Atual (framework requer migração) |
| **C++ / Qt + OpenGL** | Performance bruta, multiplataforma | Curva aprendizado, build complex, CI mais pesado | ❌ Rejeitada |
| **Unity / Unreal** | Pronta, profissional | Black box, overhead runtime, licenças complexas | ❌ Rejeitada (projeto artístico próprio) |
| **Python + PyQt + OpenGL** | Prototipagem rápida | Performance insuficiente para live VJ; deployment complexo | ❌ Rejeitada |
| **JavaScript + Electron + WebGL** | Multiplataforma, dev rápido | Latência inadequada para live cinema; memory overhead | ❌ Rejeitada |

### Decisão

**Implementar com C# / .NET 9.0 + WPF + OpenGL (SharpGL 3.1.1)**

- **Linguagem:** C#
- **Framework:** .NET 9.0; suporte encerrado em 2026-11-10. Migrar para .NET 10 LTS antes do release. Fonte: [política de suporte .NET da Microsoft](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).
- **UI:** WPF (Windows Presentation Foundation)
- **Renderização padrão:** OpenGL via SharpGL 3.1.1 (MIT licensed)
- **SO Alvo:** Windows 11+
- **GPU Referência:** NVIDIA GTX 1650 4GB

O GLWpfControl/OpenTK 4.3.6 foi adicionado apenas como backend experimental opt-in (`--renderer=glwpf`); a decisão do renderer padrão não foi alterada e depende do Gate 1.

### Consequências

✅ **Positivas:**
- Desenvolvimento rápido em Visual Studio 2026
- Integração nativa com periféricos Windows
- Renderização customizável e determinística
- .NET é open-source, bem documentado, suporte Copilot excelente
- WPF permite UI sofisticada (presets, timelines, mapping editor)

⚠️ **Restrições:**
- Windows 11+ apenas (não multiplataforma)
- SharpGL é community-maintained; eventualmente considerar migração para Veldrid
- OpenGL 4.5+ obrigatório (descarta GPUs muito antigas)

🔄 **Reversão:**
Se desempenho for insuficiente (< 60 FPS estável em 1920x1080):
- Migrar para Direct3D 11/12 via SharpDX
- Ou escalar para compute shaders / geometry shaders em GLSL

---

## ADR-002: Formato de Arquivo de Projeto

**Data:** 2026-12-03  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

Precisa-se de formato:
- Versionado e durável
- Suporta save/load/autosave
- Detecta corrupção
- Permite migração entre versões
- Humano-legível para debug

### Decisão

**JSON com schema_version e validação**

```json
{
  "version": "0.1.0",
  "schema_version": 1,
  "metadata": {
	"name": "My VJ Set",
	"created_at": "2026-12-03T13:30:00Z",
	"modified_at": "2026-12-03T13:35:00Z",
	"artist": "Sole87"
  },
  "content": {
	"scenes": [],
	"presets": [],
	"mappings": []
  }
}
```

### Consequências

✅ **Positivas:**
- Legível, debugável
- Versionável com git diff
- Suporta backward compatibility via schema_version
- Serialização simples com System.Text.Json

⚠️ **Restrições:**
- Sem compressão nativa (larger file size)
- Formato plano não é ideal para dados binários (texturas, vídeos)

🔄 **Reversão:**
Se arquivo crescer > 500 MB: considerar híbrido JSON + ZIP com assets externos.

---

## ADR-003: Arquitetura de Módulos

**Data:** 2026-12-03  
**Status:** 🔄 Proposto (aprovação Phase 1)  
**Responsável:** @sole87

### Contexto

Sistema precisa de:
- Modularidade (render, project, media, midi, etc desacoplados)
- Isolamento de falhas (crash de módulo ≠ crash do core)
- Inicialização ordenada
- Ciclo de vida controlado

### Decisão

Arquitetura de **módulos plug-in com interface IModule**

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
	private List<IModule> modules;

	public void LoadModule(IModule module) { /* ... */ }
	public void UnloadModule(IModule module) { /* ... */ }
	public void UpdateAll(double dt) { /* ... */ }
}
```

### Consequências

✅ **Positivas:**
- Desacoplamento entre componentes
- Falha isolada não afeta render
- Fácil adicionar/remover features

⚠️ **Restrições:**
- Precisa de sincronização entre módulos (locks, eventos)
- Ordem de inicialização crítica

---

## ADR-004: Licença GPL v3

**Data:** 2026-12-03  
**Status:** ✅ Aceito  
**Responsável:** @sole87

### Contexto

Projeto é código aberto; precisa escolher licença compatível com:
- Comunidade artística (liberdade de modificação)
- Dependências (SharpGL é MIT)
- Futuras integrações

### Decisão

**GPL v3**

Derivações devem permanecer GPL v3 (copyleft). SharpGL (MIT) é compatível.

### Consequências

✅ **Positivas:**
- Comunidade responde bem a GPL
- Protege contra proprietarização

⚠️ **Restrições:**
- Plugins/extensões precisam ser GPL v3 também
- Incompatível com Apache 2.0

---

## ADR-005: Backend WPF/OpenGL Experimental

**Data:** 2026-12-03

**Status:** 🧪 Proposto (não adotado como padrão)

**Responsável:** @sole87

### Contexto

O caminho FBO do SharpGL apresenta readback para DIB/WPF e não atingiu 60±2 FPS em 1920x1080 na Intel UHD. A pesquisa de upstream identificou o [OpenTK.GLWpfControl](https://github.com/opentk/GLWpfControl) como alternativa de composição WPF/OpenGL; issues e resultados locais indicam riscos que ainda exigem validação.

### Decisão experimental

Adicionar OpenTK.GLWpfControl 4.3.6 e um backend selecionável apenas por `--renderer=glwpf`. SharpGL continua sendo o padrão. O protótipo não deve ser promovido até haver runs repetíveis de 60 s nas GPUs alvo, amostras 58–62, viewport 1920x1080 confirmado, apresentação visual verificada e carga concorrente controlada. Ver evidências e limitações em `PHASE1_PLAN.md`.

### Consequências

- Permite testar o fluxo real da `MainWindow`, mantendo o caminho SharpGL disponível.
- Acrescenta uma dependência e um perfil OpenGL de compatibilidade para o renderer experimental.
- O modo experimental ainda não valida frames efetivamente apresentados nem aprova o Gate 1.

### Reversão

Omitir `--renderer=glwpf`; o caminho SharpGL permanece como padrão.

---

## Como Adicionar um ADR

Quando uma decisão arquitetural importante surge:

1. **Documentar aqui** com template acima
2. **Marcar como Proposto**
3. **Anexar issue ou PR**
4. **Obter aprovação** de responsável
5. **Marcar como Aceito** com data
6. **Registrar em CHANGELOG.md**

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87
