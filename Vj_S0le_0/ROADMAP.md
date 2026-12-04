# ROADMAP.md

Plano de desenvolvimento por fases, com Gates de aprovação e Backlog.

## Bloco A — MVP (Fases 0–7)

### Fase 0 - Fundacao

**Status:** Fase 0 concluida; Gate 0 aprovado (Windows CI passou no run [47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128))

**Tarefas:**
- [x] Criar estrutura de repositorio
- [x] Definir stack (C# .NET 9 + WPF + OpenGL/SharpGL + Windows 11 + GPL v3)
- [x] Documentos-base (README, ARCHITECTURE, DEPENDENCIES, DECISIONS)
- [x] Verificar build em SDK .NET 11.0.100 (target net9.0-windows10.0.22621)
- [x] Build reproduzivel local (dotnet build -c Release OK)
- [x] .gitignore e LICENSE (GPL-3.0)
- [x] Configurar CI basico (GitHub Actions, Windows, .NET 9)
- [ ] Primeira execucao do CI passa
- [x] Riscos iniciais consolidados e atualizados em RISKS.md

**Gate de Fase 0:**
- [x] README.md atualizado e plausivel
- [x] DECISIONS.md com stack confirmada
- [x] dotnet build -c Release compila sem erro
- [x] Clone limpo + build validado no workspace
- [x] CI passa primeira vez no GitHub Actions ([run 47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128))

**Proxima:** Continuar a Fase 1 e fechar o Gate 1 com validacao repetivel de 1920x1080 na Intel UHD e GTX 1650

---

### Fase 1 - Motor Basico

**Status:** Implementada; Gate 1 parcialmente validado (FBO padrao falha; GLWpfControl integrado passou numa rodada Intel e em uma de duas GTX em 2026-12-04, mas a outra GTX teve outliers e o padrao ainda nao foi aprovado)

**Tarefas:**
- [x] Criar janela WPF com OpenGL viewport (SharpGL.WPF, FBO)
- [x] Implementar loop de render (DispatcherTimer + acumulador de fase a 60 Hz + DoRender Manual)
- [x] FPS counter e logging de performance (logs/session-*.log, [SMOKE-SUMMARY])
- [x] Ciclo de vida de modulos (IModule, ModuleManager)
- [x] Tratamento de falha simulada (modulo isolado, core continua)
- [x] Encerramento limpo (shutdown + flush log)
- [x] Harness de teste periodico (	ools/smoke-phase1.ps1)

**Criterio de Pronto:**
- [x] 10 ciclos open/close com shutdown clean (smoke automatizado)
- [x] Falha simulada de modulo nao derruba core
- [x] Amostras de 1 s entre 58 e 62 FPS durante 60 s em 1280x720 (media 59,96; faixa 58,12–61,75)
- [ ] Atingir 60±2 FPS em 1920x1080 no caminho padrao (Intel UHD: 37,79; GTX 1650: medias 57,36–59,66, amostras 47,25–64,17). No GLWpfControl integrado, Intel passou em 2026-12-04 (59,12–60,67); na GTX uma de duas repeticoes passou (58,32–61,36) e a outra falhou (55,76–64,25). O FBO segue como padrao e falha o alvo.
- [x] Contagens de threads/handles estaveis apos inicializacao (amostragem externa por 90 s)
- [x] Logs registrados em arquivo

**Gate de Fase 1:**
- [x] Loop compila e roda (SDK 11.0.100, target net9.0-windows10.0.22621)
- [x] FPS log valido por 70s
- [x] Sem crash ao simular erro de modulo
- [ ] Validacao de vazamento de handles/threads em monitoramento externo (Process Explorer/PerfMon)
- [ ] Validacao visual/manual completa em maquina alvo/projetor (GTX 1650 foi verificada visualmente na tela secundaria; projetor ainda pendente)
- [x] AI_HANDOFF.md atualizado

**Proxima:** Repetir e diagnosticar a variacao GTX, decidir com evidencia se o caminho GLWpfControl pode substituir o FBO e manter Gate 1 aberto ate validar o renderer padrao.

---

### Fase 2 - Projetos

**Status:** Implementada parcialmente; Gate de Fase 2 aberto (roundtrip UI/manual pendente); progressao formal depende do Gate 1

**Tarefas:**
- [x] Save/Load JSON (schema_version 1)
- [x] Escrita atomica + validacao de JSON
- [x] Autosave a cada 30s (dirty + debounce)
- [x] Backup rotativo (ultimos 5)
- [x] Deteccao de corrupcao e recovery por backup
- [x] Smoke roundtrip de projeto no app (--smoke-project-roundtrip)
- [x] Script de teste Fase 2 (	ools/phase2-project-tests.ps1)
- [x] Smoke autosave dedicado (--smoke-autosave, janela < 45s verificada)
- [ ] Migracoes entre versoes (estrutura pronta, apenas v1 hoje)

**Gate de Fase 2:**
- [x] JSON parsing/serializacao valido
- [x] Recovery de corrupcao testado (smoke local)
- [x] Backup rotativo funcional
- [x] Schema versionado (schema_version)
- [x] Autosave evita perda > 30s (smoke dedicado utosave=ok)
- [ ] Criar -> Salvar -> Fechar -> Abrir = estado identico (teste UI/manual guiado)

**Proxima:** Fase 3, apos fechar Gate 1 e Gate 2

---

### Fase 3 - Midia/Codecs

**Status:** Em andamento (smokes de camera integrada e EOS passaram; latencia ponta-a-ponta, desconexao/reconexao e desempenho de midia ainda precisam de validacao)

**Tarefas:**
- [x] Estrutura base MediaModule + contratos (IMediaSource, registry)
- [ ] Carregamento de PNG, JPG, MP4, WebM
- [x] Integracao webcam (Windows MediaCapture FrameReader, BGRA)
- [x] Camera integrada `HD User Facing` testada em 2026-12-04: captura 1280x720, textura enviada ao renderer, shutdown limpo; primeiro frame em 722 ms (nao equivale a latencia ponta-a-ponta)
- [x] `EOS Webcam Utility` testada em 2026-12-04: captura 1280x720, textura enviada ao renderer, shutdown limpo; primeiro frame em 488 ms (nao equivale a latencia ponta-a-ponta)
- [x] Fallback para midia ausente (placeholder)
- [x] Desconexao/reconexao de webcam tratada (retry 5s com backoff simples)
- [x] Smoke formatos: PNG/JPG/MP4/ausente ok; WebM depende de codec (n/a neste host); webcam ok (dispositivo real)

**Criterio de Pronto:**
- [ ] Imagem renderiza > 60 FPS
- [ ] Video reproduz sincronizado
- [ ] Webcam lag < 100ms
- [ ] Midia ausente -> placeholder visual (nao crash)

**Gate de Fase 3:**
- [ ] Teste de midia reference concluido
- [ ] Zero crash em desconexao/reconexao webcam
- [ ] FPS drop < 10% com video 1080p

**Proxima:** Fase 4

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
