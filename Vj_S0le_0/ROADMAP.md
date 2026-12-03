# ROADMAP.md

Plano de desenvolvimento por fases, com Gates de aprovação e Backlog.

## Bloco A — MVP (Fases 0–7)

### Fase 0 — Fundação ✅

**Status:** 🔨 Em progresso (Session: 2026-12-03)

**Tarefas:**
- ✅ Criar estrutura de repositório
- ✅ Definir stack (C# .NET 9 + WPF + OpenGL + Windows 11 + GPL v3)
- ✅ Documentos-base (README, ARCHITECTURE, DEPENDENCIES, DECISIONS)
- 🔄 Verificar VS2026 e workloads
- 🔄 Configurar build reproduzível
- 🔄 CI básico (GitHub Actions)
- 🔄 Riscos iniciais em RISKS.md

**Gate de Fase 0:**
- [ ] README.md lido e plausível
- [ ] DECISIONS.md aprovado (stack confirmada)
- [ ] dotnet build -c Release compila sem erro
- [ ] Máquina limpa pode clonar + build
- [ ] CI passa primeira vez

**Próxima:** Fase 1 (após aprovação Gate)

---

### Fase 1 — Motor Básico

**Status:** ⏳ Aguardando Gate 0

**Tarefas:**
- Criar janela WPF com OpenGL viewport
- Implementar Main Loop (target: 60 FPS)
- FPS counter e performance logging
- Ciclo de vida de módulos (IModule)
- Tratamento de falhas simuladas
- Encerramento limpo (sem vazamentos)

**Critério de Pronto:**
- Abrir/fechar 10x sem vazamento de threads/handles
- Falha simulada de módulo não derruba core
- FPS estável em 60±2 por 10 segundos
- Logs registrados em arquivo

**Gate de Fase 1:**
- [ ] Loop compila e roda em máquina ref (GTX 1650)
- [ ] FPS log válido por 1 minuto
- [ ] No crash ao simular erro de módulo
- [ ] AI_HANDOFF.md atualizado

**Próxima:** Fase 2

---

### Fase 2 — Projetos

**Status:** ⏳ Aguardando Gate 1

**Tarefas:**
- Save/Load JSON (schema_version 1)
- Autosave a cada 30s
- Backup rotativo (últimos 5)
- Detecção de corrupção
- Migrações entre versões

**Critério de Pronto:**
- Criar → Salvar → Fechar → Abrir = estado idêntico
- Autosave evita perda > 30s
- Corrupção detectada e recuperada via backup
- Versão 1 é durável sem futura migração

**Gate de Fase 2:**
- [ ] JSON parsing válido
- [ ] Autosave funcional
- [ ] Recovery de backup testado
- [ ] Schema versionado sem breaking change

**Próxima:** Fase 3

---

### Fase 3 — Sistema Visual

**Status:** ⏳ Aguardando Gate 2

**Tarefas:**
- Carregamento de PNG, JPG, MP4, WebM
- Integração webcam (DirectShow / MediaCapture)
- Fallback para mídia ausente (placeholder)
- Desconexão de webcam tratada
- Teste com 5 formatos + webcam

**Critério de Pronto:**
- Imagem renderiza > 60 FPS
- Vídeo reproduz sincronizado
- Webcam lag < 100ms
- Mídia ausente → placeholder visual (não crash)

**Gate de Fase 3:**
- [ ] Teste de mídia reference concluído
- [ ] Zero crash em desconexão webcam
- [ ] FPS drop < 10% com vídeo 1080p

**Próxima:** Fase 4

---

### Fase 4 — Saídas

**Status:** ⏳ Aguardando Gate 3

**Tarefas:**
- Preview (janela primária)
- Fullscreen (janela primária)
- Segunda tela (projetor)
- Hot-plug e desconexão tratados
- Mudanças de resolução sincronizadas

**Critério de Pronto:**
- Projetor conectado → conteúdo em P.O.V. correto em 500ms
- Desconectar projetor → voltar preview sem crash
- Trocar resolução → resize sem artifacts

**Gate de Fase 4:**
- [ ] Teste com projetor 1920x1080@60Hz
- [ ] No crash em hot-unplug
- [ ] Latência de exibição < 50ms

**Próxima:** Fase 5

---

### Fase 5 — Performance VJ

**Status:** ⏳ Aguardando Gate 4

**Tarefas:**
- Cenas (containers de layers)
- Presets (snapshots de estado)
- Transições (crossfade, fade-to-black)
- Troca de cena durante playback
- Organização de mídia em banco

**Critério de Pronto:**
- Trocar cena em < 100ms
- Transição suave sem frame drops
- 1h sessão sem intervenção, FPS estável

**Gate de Fase 5:**
- [ ] Teste de 1h de session reference
- [ ] FPS nunca < 55 durante transição
- [ ] Banco de mídia organiza 100+ assets

**Próxima:** Fase 6

---

### Fase 6 — Video Mapping (Projection Mapping)

**Status:** ⏳ Aguardando Gate 5

**Tarefas:**
- Editor visual de superfícies (wireframe)
- Quad warp / corner pin (4-point transform)
- Máscaras (escultura de projeção)
- Associar conteúdo à superfície
- Persistência no projeto JSON
- Validação com saída real

**Critério de Pronto:**
- Conteúdo alinhado à superfície física (tolerância ±10px)
- Configuração salva/reaberta = idêntica
- Render não bloqueado pelo editor
- Suporta até 8 superfícies simultâneas

**Gate de Fase 6:**
- [ ] Teste de mapping com projetor real
- [ ] 8 quads renderizam > 50 FPS
- [ ] Configuração persiste sem perda

**Próxima:** Fase 7

---

### Fase 7 — MIDI

**Status:** ⏳ Aguardando Gate 6

**Tarefas:**
- MIDI In (note, CC, program change)
- MIDI Out (CC, note)
- MIDI Learn (map controle → ação)
- Mapeamentos persistem no projeto
- Desconexão/reconexão do dispositivo tratada
- Teste com teclado MIDI

**Critério de Pronto:**
- Fader MIDI controla parâmetro em tempo real
- Latência MIDI < 20ms
- Dispositivo reconectado → funciona sem reinício

**Gate de Fase 7:**
- [ ] Teste com teclado MIDI real
- [ ] Mapeamentos salvos e restaurados
- [ ] No crash em desconexão dispositivo

**MVP Completo:** ✅ Gates 0–7 aprovados

---

## Bloco B — Expansão (Fases 8–19)

### Fase 8 — Áudio Reativo
Entrada de áudio, FFT, BPM, beat/onset, bandas low/mid/high.

### Fase 9 — Shaders
Suporte GLSL/ISF, biblioteca, importação, validação.

### Fase 10 — Arte Generativa
Noise, geometria procedural, feedback, partículas.

### Fase 11 — Live Cinema
Timeline, cues, controle temporal.

### Fase 12 — Videoarte
Loops complexos, composição, estruturas não lineares.

### Fase 13 — Videodança
Tracking de corpo, rosto, mãos.

### Fase 14 — Instalações Interativas
Sensores, estados persistentes, watchdog, boot automático.

### Fase 15 — Iluminação
DMX, Art-Net, sACN, pixel mapping, ESP32.

### Fase 16 — Profundidade
Estudo de viabilidade de RealSense, Kinect, etc.

### Fase 17 — Point Cloud
RGBD, volumetria, point clouds.

### Fase 18 — Interoperabilidade
NDI, Syphon, Spout, Ableton, TouchDesigner, Unreal, Blender.

### Fase 19 — Otimização Final
Profiling, benchmarks, stress tests.

---

## Backlog

### Ideias Fora de Escopo (MVP)

- [ ] Plugin system (considerar Fase 10+)
- [ ] Networking / multi-instance sync (Fase 18+)
- [ ] WebUI / remote control (Fase 15+)
- [ ] VR support (pesquisa necessária)
- [ ] Mobile companion app (Windows 11 only, não está no roadmap)

### Dependências de Gate

Nenhuma fase pode iniciar sem aprovação do Gate da fase anterior.

---

## Status Legenda

- ✅ Concluído
- 🔨 Em progresso
- 🔄 Pronto para revisar
- ⏳ Aguardando
- ⚠️ Bloqueado
- ❌ Cancelado

---

**Última atualização:** 2026-12-03  
**Maintainer:** @sole87
