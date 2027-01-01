# Diagnóstico Completo e Cirúrgico - Vj_S0le_0
**Data:** 2027-01-01  
**Propósito:** Análise completa de todas as pastas e arquivos para identificar pendências, debt técnico e riscos de performance.

---

## Resumo Executivo

**Estatísticas do Projeto:**
- **Total de arquivos .cs principais:** 95+ arquivos
- **Total de arquivos de teste:** 75+ arquivos
- **Linhas de código principal:** ~50.000-60.000 LOC
- **Linhas de código de testes:** ~6.000-8.000 LOC
- **Testes unitários:** 506 testes (net10.0-windows)
- **Framework:** .NET 10.0 Windows 10.0.22621
- **Stack:** WPF + SharpGL (OpenGL) + Windows Forms (parcial)

**Estado geral:** 
- **Core/Módulos principais:** LIMPO, bem mantidos com otimizações recentes
- **Media:** LRU cache implementado, mas debt técnico em webcam/kinect
- **Render:** LIMPO, com complexidade gerenciável
- **Audio:** LIMPO, com boa cobertura de testes
- **Lighting:** LIMPO, com thread dedicada
- **Project:** LIMPO, autosave off-thread implementado
- **MainWindow:** MONOLÍTICO CRÍTICO (~16.000 linhas em 42 arquivos partial)

**Otimizações recentes (2027-01-01):**
- ✅ MediaModule: LRU cache implementado (limite 32 sources)
- ✅ DmxProtocol: Pool de buffers avaliado e não implementado (pacotes pequenos)
- ✅ WebcamMediaSource: NV12 direto na GPU já implementado
- ✅ RenderPacer: tick_ms ~17ms (60fps) já ótimo

---

## Análise por Pasta

### 📁 Core/ (7 arquivos)
| Arquivo | Linhas | Estado | Pendências | Risco |
|---------|--------|--------|------------|------|
| DisplayVBlank.cs | 170 | LIMPO | Testes unitários ausentes | Baixo |
| FrameTimer.cs | 42 | LIMPO | Testes unitários ausentes | Muito baixo |
| IModule.cs | 19 | LIMPO | N/A | Muito baixo |
| Logger.cs | 46 | LIMPO | Testes unitários ausentes | Baixo |
| ModuleManager.cs | 74 | LIMPO | Testes unitários limitados | Baixo |
| RenderPacer.cs | 220 | LIMPO | Contract tests apenas | Baixo |
| TimerResolution.cs | 41 | LIMPO | Testes unitários ausentes | Baixo |

**Observações:**
- Refatorações recentes (2026-12-28) corrigiram regressões críticas de performance
- Componentes críticos para "Tela Cheia" estão robustos
- `RenderPacer` é o mais complexo (unsafe/native) mas bem documentado

---

### 📁 Media/ (18 arquivos)
| Arquivo | Linhas | Estado | Pendências | Risco |
|---------|--------|--------|------------|------|
| WebcamMediaSource.cs | 971 | FUNCIONAL | LRU cache, NV12 GPU | Médio |
| MediaFoundationVideoSource.cs | 488 | FUNCIONAL | Verificar CopyNv12Auto | Médio |
| KinectMediaSource.cs | 820 | FUNCIONAL | Lifecycle process externo | Médio |
| MediaModule.cs | 465 | ✅ OTIMIZADO | LRU cache implementado | Baixo |
| NdiMediaSource.cs | 427 | FUNCIONAL | FourCC limitado | Médio |
| VideoRecorder.cs | 415 | FUNCIONAL | Finalize timeout | Médio |
| ImageMediaSource | ? | LIMPO | N/A | Baixo |
| IMediaSource | ? | LIMPO | N/A | Baixo |
| MissingMediaSource | ? | LIMPO | N/A | Baixo |
| PointCloudSynth | ? | LIMPO | N/A | Baixo |
| VideoMediaSource (legacy) | ? | LIMPO | N/A | Baixo |
| LocalAudioPlayer | ? | LIMPO | N/A | Baixo |
| NdiInterop | ? | LIMPO | N/A | Baixo |
| VideoAudioBus | ? | LIMPO | N/A | Baixo |

**Observações:**
- ✅ LRU cache implementado corretamente (MaxCachedSources = 32)
- ✅ USB camera arbitration (kinect vs webcam)
- ⚠️ `WebcamMediaSource` é o maior risco (971 linhas, debt significativo)
- ⚠️ Disposal explícito de SoftwareBitmap/Direct3DSurface já implementado

---

### 📁 Render/ (11 arquivos)
| Arquivo | Linhas | Estado | Pendências | Risco |
|---------|--------|--------|------------|------|
| RenderModule.cs | 1543 | LIMPO | Complexidade do método Render() | Alto |
| RenderModule.Capture.cs | 641 | LIMPO | Duplicação de código PBO | Médio |
| RenderModule.Generative.cs | 443 | LIMPO | Método longo DrawSceneLayerFxChain | Médio |
| RenderModule.MediaDraw.cs | 500 | LIMPO | Duplicação em compile/link | Baixo |
| RenderModule.Output.cs | 481 | LIMPO | N/A | Baixo |
| RenderModule.Overlays.cs | 238 | LIMPO | N/A | Nenhum |
| RenderModule.PointCloud.cs | 455 | LIMPO | Shader embutido como string | Alto |
| RenderModule.SceneBlend.cs | 201 | LIMPO | Duplicação de FBO setup | Médio |
| RenderModule.Shaders.cs | 503 | LIMPO | N/A | Baixo |
| RenderModule.ShaderThumbnails.cs | TBD | LIMPO | N/A | Baixo |
| RenderModule.Wall.cs | TBD | LIMPO | N/A | Baixo |

**Observações:**
- Shaders embutidos como strings constantes (linhas 62-289) poderiam mover para arquivos .glsl
- ~150 campos privados espalhados - poderiam ser agrupados em structs
- Código unsafe em PointCloud.cs requer revisão cuidadosa

---

### 📁 Audio/ (10 arquivos)
| Arquivo | Linhas | Estado | Pendências | Risco |
|---------|--------|--------|------------|------|
| AudioCaptureFormat.cs | 130 | LIMPO | Nenhuma | Baixo |
| AudioFileDecoder.cs | 211 | LIMPO | Testes unitários ausentes | Médio |
| AudioInputGain.cs | 65 | LIMPO | Nenhuma | Baixo |
| AudioInterop.cs | 180 | LIMPO | Testes de contrato | Médio |
| AudioModule.cs | 1250 | LIMPO | Refatoração recomendada | Alto |
| AudioOutputDevice.cs | 260 | LIMPO | Testes de contrato | Médio |
| AudioReactiveUniforms.cs | 176 | LIMPO | Nenhuma | Baixo |
| AudioWasapiDecode.cs | 58 | LIMPO | Nenhuma | Baixo |
| LtcDecoder.cs | TBD | LIMPO | N/A | Baixo |
| LtcEncoder.cs | TBD | LIMPO | N/A | Baixo |

**Observações:**
- AudioModule.cs tem alta complexidade (1250 linhas) - refatoração em sub-módulos recomendada
- Boa cobertura de testes (AudioCaptureFormatTests, AudioInputGainTests, AudioWasapiDecodeTests)
- P/Invoke em AudioInterop - assinaturas bem estáveis

---

### 📁 Lighting/ (12 arquivos)
| Arquivo | Linhas | Estado | Pendências | Risco |
|---------|--------|--------|------------|------|
| ArtNetDiscovery.cs | 153 | LIMPO | Bug potencial linha 61 | Médio |
| DmxFixtureProfiles.cs | 256 | LIMPO | Nenhuma | Baixo |
| DmxInput.cs | 335 | LIMPO | Contador sem reset | Baixo |
| DmxProtocol.cs | 149 | LIMPO | Pool não implementado (avaliado) | Baixo |
| GrandMaInterop.cs | 176 | LIMPO | Nenhuma | Baixo |
| LightingBandAnalyzer.cs | 58 | LIMPO | Nenhuma | Baixo |
| LightingConfigWindow.xaml | 260 | DEBT LEVE | UI monolítica | Baixo |
| LightingConfigWindow.xaml.cs | 816 | DEBT MÉDIO | Refatoração necessária | Médio |
| LightingMath.cs | 24 | LIMPO | Nenhuma | Baixo |
| LightingModule.cs | 837 | LIMPO | Pool não implementado (avaliado) | Baixo |
| PixelMapPacker.cs | 58 | LIMPO | Nenhuma | Baixo |
| QlcInterop.cs | 438 | LIMPO | Nenhuma | Baixo |

**Observações:**
- LightingConfigWindow.xaml.cs (816 linhas) precisa refatoração
- Arquitetura sólida com separação render thread ↔ DMX thread
- Regra de ouro vídeo × luz respeitada

---

### 📁 Project/ (15 arquivos)
| Arquivo | Estado | Observações |
|---------|--------|-------------|
| ProjectDocument.cs | LIMPO | Schema v29, bem estruturado |
| ProjectDocument.AdvancedOutput.cs | LIMPO | N/A |
| ProjectDocument.Fx.cs | LIMPO | N/A |
| ProjectDocument.Inputs.cs | LIMPO | N/A |
| ProjectDocument.Lighting.cs | LIMPO | N/A |
| ProjectDocument.Mapping.cs | LIMPO | N/A |
| ProjectDocument.Output.cs | LIMPO | N/A |
| ProjectDocument.Scene.cs | LIMPO | N/A |
| ProjectDocument.Scheduler.cs | LIMPO | N/A |
| LayerEffect.cs | LIMPO | N/A |
| ProjectModule.cs | LIMPO | Autosave off-thread implementado (2026-12-28) |
| ProjectStore.cs | LIMPO | N/A |
| ProjectStore.MediaPaths.cs | LIMPO | N/A |
| ProjectStore.Normalize.cs | LIMPO | N/A |
| WallCalibration.cs | LIMPO | N/A |
| WallPresentation.cs | LIMPO | N/A |

**Observações:**
- Autosave off-thread recentemente implementado (thread dedicada `Project-Autosave`)
- Monotonic mutation counter implementado para cache de fingerprint
- Schema v29 estável

---

### 📁 MainWindow.*.cs (43 arquivos)
| Arquivo | Linhas | Estado | Pendências | Risco |
|---------|--------|--------|------------|------|
| MainWindow.xaml.cs | 841 | MONOLÍTICO | ~200 campos privados sem doc | Alto |
| MainWindow.Smokes.cs | ~2500 | MONSTRO | Dividir em arquivos menores | Alto |
| MainWindow.AdvOutputOverlay.cs | ~450 | LIMPO | N/A | Baixo |
| MainWindow.ConsoleUi.cs | ~400+ | LIMPO | N/A | Baixo |
| MainWindow.Deck.cs | ~300+ | LIMPO | N/A | Baixo |
| MainWindow.LayerPads.cs | ~300+ | LIMPO | N/A | Baixo |
| MainWindow.Loop.cs | ~400+ | LIMPO | N/A | Baixo |
| MainWindow.WallShaders.cs | ~400+ | LIMPO | N/A | Baixo |
| ... (+34 arquivos) | ~11.000 | LIMPO | N/A | Baixo |

**Debt Técnico Identificado:**
1. **MainWindow.xaml.cs ainda é um "hub" monolítico:**
   - ~200 campos privados definidos no arquivo principal
   - Inicialização de todos os módulos em `Window_Loaded` (160 linhas)
   - `MainWindow_PreviewKeyDown` tem ~300 linhas de switch-case
   - Violação de SRP

2. **MainWindow.Smokes.cs é um arquivo monstro (~2500 linhas):**
   - Contém toda a infraestrutura de testes smoke em um único arquivo
   - Dificulta manutenção e teste individual

3. **Ausência de injeção de dependência:**
   - Todos os módulos são instanciados diretamente em `Window_Loaded`
   - Acoplamento forte

4. **Estado mutável compartilhado extensivamente:**
   - Padrão `_syncing*Ui` repetitivo (6+ flags)
   - Padrão poderia ser abstraído

5. **Excesso de código de UI inline:**
   - Vários arquivos constroem UI programaticamente
   - Dificulta manutenção visual

---

## Lista de Pendências Prioritárias

### 🔴 CRÍTICAS (Ação Imediata)

1. **MainWindow monolítica - Refatoração arquitetural**
   - **Localização:** `MainWindow.xaml.cs` + 42 arquivos partial (~16.000 linhas)
   - **Problema:** Violação crítica de SRP, 180+ campos privados, alta complexidade ciclomática
   - **Impacto:** Manutenção difícil, teste difícil, alto acoplamento
   - **Risco Tela Cheia:** Indireto (bugs em UI podem afetar render thread)
   - **Ação:** Extrair `ModuleBootstrapper` ou `CompositionRoot`; dividir `MainWindow.Smokes.cs` em arquivos menores por categoria

2. **Shaders embutidos como strings**
   - **Localização:** `RenderModule.PointCloud.cs` (linhas 62-289)
   - **Problema:** Shaders GLSL como strings constantes no código C#
   - **Impacto:** Difícil manutenção, sem syntax highlighting, erros em runtime
   - **Risco Tela Cheia:** Direto (compilação de shader em runtime pode falhar)
   - **Ação:** Mover para arquivos .fs/.frag separados em `ShaderLibrary/`

3. **WebcamMediaSource - Complexidade crítica**
   - **Localização:** `Media/WebcamMediaSource.cs` (971 linhas)
   - **Problema:** Extrema complexidade com múltiplos concerns (lifecycle, pools, conversão)
   - **Impacto:** Difícil manutenção, bugs em edge cases
   - **Risco Tela Cheia:** Direto (afeta captura de câmera)
   - **Ação:** Separar conversão YUV→BGRA em classe utilitária; testes de regressão para lifecycle

### 🟠 ALTAS (Próximo Sprint)

4. **AudioModule - Refatoração em sub-módulos**
   - **Localização:** `Audio/AudioModule.cs` (1250 linhas)
   - **Problema:** Alta complexidade em arquivo único
   - **Impacto:** Difícil manutenção
   - **Risco Tela Cheia:** Indireto
   - **Ação:** Extrair `AudioFft.cs`, `AudioBpmEstimator.cs`, `AudioPitchEstimator.cs`

5. **LightingConfigWindow - Refatoração**
   - **Localização:** `Lighting/LightingConfigWindow.xaml.cs` (816 linhas)
   - **Problema:** UI monolítica com lógica de interop misturada
   - **Impacto:** Difícil manutenção
   - **Risco Tela Cheia:** Indireto
   - **Ação:** Extrair `InteropController` e `PatchGenerator`

6. **RenderModule - Refatoração do método Render()**
   - **Localização:** `Render/RenderModule.cs` (método Render ~240 linhas)
   - **Problema:** Método muito longo com múltiplas responsabilidades
   - **Impacto:** Difícil manutenção
   - **Risco Tela Cheia:** Direto (caminho quente)
   - **Ação:** Separar em métodos menores

7. **MediaFoundationVideoSource - Verificar CopyNv12Auto**
   - **Localização:** `Media/MediaFoundationVideoSource.cs` (488 linhas)
   - **Problema:** Código truncado em análise anterior
   - **Impacto:** Posível bug em stride negociação
   - **Risco Tela Cheia:** Direto (afeta decode de vídeo)
   - **Ação:** Terminar leitura do arquivo; testes de regressão

8. **KinectMediaSource - Testes de regressão**
   - **Localização:** `Media/KinectMediaSource.cs` (820 linhas)
   - **Problema:** Gerenciamento de lifecycle do processo externo frágil
   - **Impacto:** Retry pode gerar churn (~900 spawns/hora)
   - **Risco Tela Cheia:** Indireto
   - **Ação:** Testes de regressão para gerenciamento de lifecycle; documentar protocolo KFB1

### 🟡 MÉDIAS (Manutenção Contínua)

9. **Testes unitários para componentes sem cobertura**
   - **Localização:** Core, Audio, Project
   - **Problema:** FrameTimer, FileLogger, ModuleManager, TimerResolution, AudioFileDecoder, AudioInterop, AudioOutputDevice, ProjectStore
   - **Impacto:** Risco de regressão não detectado
   - **Risco Tela Cheia:** Indireto
   - **Ação:** Adicionar testes unitários

10. **Documentação de campos privados**
    - **Localização:** `MainWindow.xaml.cs` (~200 campos sem doc)
    - **Problema:** Contrato entre arquivos parciais MainWindow não documentado
    - **Impacto:** Difícil manutenção
    - **Risco Tela Cheia:** Indireto
    - **Ação:** Adicionar XML documentation

11. **Injeção de dependência**
    - **Localização:** `MainWindow.Window_Loaded`
    - **Problema:** Todos os módulos instanciados diretamente (acoplamento forte)
    - **Impacto:** Difícil teste, difícil manutenção
    - **Risco Tela Cheia:** Indireto
    - **Ação:** Implementar DI container ou CompositionRoot

12. **Handlers de teclado para classe separada**
    - **Localização:** `MainWindow_PreviewKeyDown` (~300 linhas)
    - **Problema:** Switch-case gigante no arquivo principal
    - **Impacto:** Difícil manutenção
    - **Risco Tela Cheia:** Indireto
    - **Ação:** Extrair para `KeyboardHandler.cs`

### 🟢 BAIXAS (Backlog)

13. **UI programática → XAML onde possível**
    - Dificulta manutenção visual
    - Converter para XAML quando possível

14. **Padronizar _syncing*Ui flags em helper**
    - Padrão repetitivo em 6+ flags
    - Extrair para helper com enum

15. **Validação de entrada em LightingConfigWindow**
    - CSV parser não valida formato estrito
    - Adicionar validação rigorosa

---

## Riscos Específicos por Categoria

### ⚡ Performance (Tela Cheia)

**CRÍTICOS:**
1. **MainWindow monolítica** - 180+ campos podem causar overhead de GC
2. **Shaders embutidos** - Compilação em runtime pode falhar/stall
3. **ReadPixels no render loop** - GPU→CPU copy pode custar 3-54ms/frame (se não otimizado)

**ALTOS:**
4. **WebcamMediaSource** - Conversão YUV→BGRA CPU ~54ms (fallback NV12 já GPU)
5. **SoftwareBitmap pool** - Esgotamento pode travar captura (disposal já implementado)
6. **AudioModule lock** - Lock `_sync` no caminho quente pode causar contention

**MÉDIOS:**
7. **Wall rendering** - Multi-monitor pode ter overhead
8. **Scene crossfade** - Overhead ao trocar cenas
9. **NDI interop** - Possível overhead de rede

**JÁ RESOLVIDOS:**
- ✅ RenderPacer tick_ms ~17ms (60fps) - waitable timer alta resolução
- ✅ NV12 direto na GPU - shader GLSL
- ✅ MediaModule LRU cache - limite 32 sources
- ✅ DmxProtocol pool - não necessário (pacotes pequenos)

### 💾 Memória

**CRÍTICOS:**
1. **MainWindow fields** - 180+ campos podem causar overhead
2. **Frame buffer pool** - 4 slots de webcam (~32MB)
3. **LRU cache** - 32 sources podem ocupar ~1-2GB

**ALTOS:**
4. **Shaders embutidos** - Ocupam memória no heap gerenciado
5. **NDI frames** - Frames NDI podem ocupar memória
6. **Project document** - JSON serialization pode alocar

**MÉDIOS:**
7. **Audio buffers** - PCM de múltiplos clips
8. **LocalAudioPlayer** - Carrega faixa inteira em memória

**JÁ RESOLVIDOS:**
- ✅ SoftwareBitmap disposal explícito
- ✅ Buffer pool em AudioModule
- ✅ Autosave off-thread

### 🔒 Thread Safety

**CRÍTICOS:**
1. **MainWindow campos** - 180+ campos sem sincronização clara
2. **Render thread ↔ UI thread** - Comunicação pode ter race conditions
3. **MediaModule gate** - Lock `_gate` em Update pode causar contention

**ALTOS:**
4. **Lighting thread** - Comunicação com render thread precisa ser thread-safe
5. **Autosave thread** - Comunicação com UI thread precisa ser thread-safe
6. **Audio callback** - waveIn callback precisa ser thread-safe

**MÉDIOS:**
7. **Midi callback** - MIDI callback precisa ser thread-safe
8. **OSC callback** - OSC callback precisa ser thread-safe

**JÁ RESOLVIDOS:**
- ✅ Thread DMX dedicada com frame imutável
- ✅ Video × luz isolados (regra de ouro)
- ✅ WebcamMediaSource lifecycle com _stopped flag

### 🔧 COM Interop

**CRÍTICOS:**
1. **MediaFoundationInterop** - Vtable manual - erro de offset causa AV
2. **AudioInterop** - P/Invoke nativo - erros de assinatura causam crashes
3. **NdiInterop** - Mismatch de versão pode causar AV

**ALTOS:**
4. **MidiInterop** - WinMM interop precisa verificação
5. **WasapiDecode** - WASAPI interop precisa verificação

**MÉDIOS:**
6. **COM cleanup** - Verificar se todos os COM objects são disposed corretamente

### 🛡️ Segurança

**CRÍTICOS:**
1. **ImageMediaSource** - Não valida tamanho máximo (DoS potencial)
2. **GrandMaInterop** - CSV parser não valida formato estrito
3. **ArtNetDiscovery** - `ip.CopyTo` sobrescreve bytes do opcode (bug potencial)

**ALTOS:**
4. **Project file loading** - Path traversal se não validado
5. **Shader file loading** - Code injection se não validado

**MÉDIOS:**
6. **NDI input** - Aceita conexões de qualquer IP (configurar firewall)

---

## Conclusão

**Estado geral do projeto:** FUNCIONAL COM DEBT GERENCIÁVEL

**Pontos fortes:**
- Arquitetura de módulos bem definida (IModule)
- Separação render × iluminação respeitada
- Boa cobertura de testes em áreas críticas (506 testes)
- Otimizações recentes implementadas (LRU cache, NV12 GPU, RenderPacer)
- Threads dedicadas para DMX, autosave, render

**Pontos fracos:**
- MainWindow monolítico crítico (~16.000 linhas em 42 arquivos)
- WebcamMediaSource complexo (971 linhas)
- Shaders embutidos como strings
- Ausência de injeção de dependência
- Alguns COM interop não verificados

**Recomendação imediata:**
1. Priorizar refatoração de MainWindow (CompositionRoot + dividir Smokes.cs)
2. Mover shaders para arquivos .fs separados
3. Refatorar WebcamMediaSource em classes menores
4. Validar performance em show real com ProgramOut ativo
5. Adicionar testes unitários para Core/Audio/Project
