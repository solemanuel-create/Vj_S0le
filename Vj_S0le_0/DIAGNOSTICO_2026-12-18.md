# Diagnóstico cirúrgico — Vj_S0le_0 (2026-12-18)

Objetivo: fechar fases, processos, itens e estruturas incompletas; organizar o projeto para manutenção, atualização e otimização sem quebrar o roteiro nem o isolamento vídeo ↔ iluminação.

## 0. Regras aplicadas e estado do repositório

### Regras de ouro lidas e aplicadas (`AGENTS.md`)
1. **Pesquisa de referentes antes de decisão não trivial / bug:** consultei Resolume Support (Effects, Composition, Layers, Vocabulary) e VJ Academy (effect stacks). Registro em `REFERENCES.md`.
2. **Multi-IA:** `README.md` + `ROADMAP.md` + `CHANGELOG.md` lidos; `git log`/`git status` checados; nada de outra IA foi sobrescrito.
3. **Vídeo ↔ iluminação isolados:** nenhuma proposta deste documento cruza DOMínios além de áudio/tracking somente-leitura.
4. **GLSL estrito:** qualquer shader novo/alterado continua com contrato de uniforms e sem função aninhada.
5. **Verificação:** build Debug limpo (0 avisos/0 erros) e suíte Release **244/244** aprovados nesta sessão.

### Estado atual
- `HEAD = origin/main = 99e1595` (`[IA-devin] README: contrato da fusao camera<->shader documentado p/ outras IAs`), `0` commits à frente.
- **WIP do usuário, NÃO tocado:** `M Vj_S0le_0/projects/exemplo-shader-trio-reativo.vjs0le.json` e `?? Vj_S0le_0/projects/backups/` (resultado do teste ao vivo com `S`/`G`).
- Docs desatualizados **no momento do diagnóstico (já saneados na Fatia 0)**: `AGENTS.md` dizia “133 testes”; `README.md` citava 228/228; `AI_HANDOFF.md` abria com 117/117 e mantinha WIP antigo como “não commitado”; `ROADMAP.md` dizia “Estado canônico em 2026-12-07”.

### Referências consultadas (o que foi observado e como afeta este diagnóstico)
- Resolume Support — Effects: efeitos podem ser aplicados em **clip, layer, group ou composition**; cada efeito tem **opacity + blend mode**; stacks têm **ordem** e presets. Isso valida o modelo de FX por camada como alvo de organização, não uma reescrita do render.
- Resolume Support — Composition/Layers: a composição mistura layers e aplica efeitos finais; a primeira camada é sobre **preto**; blend `Add` com várias camadas vira “sopa branca”. Isso explica a exigência de `cena vazia = preto` e de blend/darken controlado.
- Resolume Support — Vocabulary: clip/layer/composition/effect/parâmetro/shortcut — vocabulário usado para nomear as fatias abaixo.
- VJ Academy — Effect Stacks: padrão **Generator → Foundation → Aesthetics**, “bypass > delete”, copiar stack antes de mudar hierarquia, FFT externo guiado pelo ouvido. Aplicado como critério de priorização: estabilidade e bypass antes de novos efeitos.

---

## 1. Mapa real das fases

| Fase | Status real | O que falta para fechar |
|---|---|---|
| 0 Fundação | Concluída | — |
| 1 Motor básico | Concluída | — |
| 2 Projetos | Concluída | — |
| 3 Mídia/Codecs | Concluída com ressalva | fallback WPF do vídeo local roda ~15 FPS; PAR/DAR do clipe do artista não validado |
| 4 Saídas | Concluída em software | Gate E (2x2 real) e medição física de latência/quads pendentes |
| 5 Performance VJ | Concluída | — |
| 6 Video Mapping | Concluída em software | conteúdo de mapping ≤10 px e validação em projetor pendentes |
| 7 MIDI | Concluída (APC40 validado) | multi-destino MIDI OUT (Ableton + TD simultâneos) é sugestão |
| 8 Webcam Piano | Concluída | Zona→nota no PianoModule é candidato |
| 9 Áudio Reativo | Concluída (Studio 24c sondado) | decidir migração MME → WASAPI; confirmar taxa nativa da DAW; ASIO real |
| 10 Shaders | Concluído em software | curadoria ISF de terceiros; validação visual com projetor |
| 11 Arte Generativa | Concluída (9 modos) | Kinect real com pessoa para `precolombian`/`rotoscope`/`signals` |
| 12 Live Cinema | Concluída (LTC incluso) | validar LTC com equipamento externo real |
| 13 Videoarte | Software ok | ping-pong com vídeo real em hardware; UI de in/out points; atalho de transporte |
| 14 Videodança | Base concluída | `kinect:player` com pessoa a 1,5–2 m; conflito de drivers Kinect/HD UserFacing/áudio |
| 15 Instalações Interativas | Parcial | WebUI/remote control; sinais de piano/mapping/wall na saída; bundles com timetag real |
| 16 Iluminação | Software aprovado (v16/P4) | mapa RGBW do P4 (49–64, nunca zerar); RDM real; fixture editor; MIDI learn; DDP; validação node/WLED |
| 16 FX/Shaders como camadas | **Planejada / numerção duplicada** | Corrigir número (sugestão: Fase 23); picker de FX, migração de schema, performance e fallback de erro |
| 17 Profundidade | Software base | `kinect:player`/`rawdepth` com pessoa; RealSense/D435 real; textura `u_depth` |
| 18 Point Cloud | Software base | `kinect:rgbd` no bridge; point cloud com depth real; raymarch volumétrico se necessário |
| 19 Interoperabilidade | OSC pronto em software | validar com TouchDesigner/Ableton/Resolume; Spout/Syphon; saída de signals |
| 20 Video Wall | Implementado local | 3–4 telas reais + controller; overlays globais por célula; edge blending |
| 21 Instrumento Audiovisual | Software + HD User Facing validados | Kinect/EOS Webcam Utility; ASIO/síntese interna; zona→nota |
| 22 Vídeo local com áudio | Software pronto | validação ao vivo; toggle `audio_enabled` por layer; `syncoffset`; deck/playlist de pasta |

**Inconsistência estrutural:** existem duas “Fase 16” no `ROADMAP.md` (Iluminação e FX/Shaders como camadas). Precisa de ADR e renumeração antes de virar plano de trabalho.

---

## 2. Inventário por tipo e prioridade

### P0 — Bloqueios físicos / precisam do artista na máquina

| ID | Item | Tipo | Propósito | Critério de fechamento |
|---|---|---|---|---|
| P0-1 | `Audiosrv` em crash-loop (`audiosrv.dll 0xc0000005`) | Ambiente | Restaurar captura MME estável | `waveInGetNumDevs() > 0`, Studio 24c aparece e captura 15 s sem queda |
| P0-2 | Kinect 1473 × HD UserFacing × áudio | Hardware | Liberar sensor e câmera ao mesmo tempo | USB separado, mic do Kinect desabilitado, entrada fixa manual, `kinect:player` com pessoa acendendo players 1–6 |
| P0-3 | Gate E — wall 2x2 | Hardware | Validar saída multi-tela real | `--wall --wall-screens=0,1,2,3`, 4 telas, `wall=ok:cells=4` |
| P0-4 | P4 RGBW (canais 49–64) | DMX | Descobrir mapa Dim/G/B sem disparar macro | sonda física; **nunca zerar canais**; manter v16 até la |
| P0-5 | Projetor BenQ — quads e latência | Hardware | Fechar Gate A opcional | mapping na superfície real + PresentMon/fotodiodo |

### P1 — Código / produto (próximas fatias)

| ID | Item | Tipo | Propósito | Risco |
|---|---|---|---|---|
| P1-1 | S vs G / “tela branca” | Vídeo/Shader | Fechar bug relatado | **Já corrigido em HEAD**: `cfe4f5f` (cena vazia = preto) + `07dce4b` (re-emitir `UseProgram` após bind de `u_video`). Falta validar com build Release atual; se reaparecer, é build antigo ou nova regressão |
| P1-2 | FX/Shaders como camadas (modelo Resolume) | Arquitetura | picker, categoria, opacidade/blend/ordem por camada, migração de projeto | Alto — precisa ADR; não confundir com `LayerData.GenMode` já existente |
| P1-3 | Fallback de vídeo local ~15 FPS | Performance | Investigar `IMF2DBuffer::Lock2D` ou decode por software | Médio — meça antes de trocar decoder |
| P1-4 | PAR/DAR do clipe 732×854 | Mídia | Confirmar se distorção restante é pixel-aspect | Baixo — somente leitura do stream + teste visual |
| P1-5 | Fase 13 — in/out points + atalhos | Videoarte | Fechar transporte de clip | Baixo |
| P1-6 | OSC: signals de piano/mapping/wall + timetag | Interop | Completar `/vj/*` | Baixo |
| P1-7 | `u_depth` e RGBD real | Profundidade | Habilitar fog/oclusão/volumetria reais | Médio — depende de hardware |
| P1-8 | WASAPI shared para captura | Áudio | Ler taxa nativa do endpoint | Médio — risco de regressão no caminho validado |
| P1-9 | Expor interop DMX na `LightingConfigWindow` | DMX/UI | Botões export/import, `DMX IN`, nodes Art-Net | Médio — tocar em WIP alheio exige coordenação |
| P1-10 | Toggle `audio_enabled` por layer + `syncoffset` + playlist | Vídeo/Áudio | Fechar Fase 22 | Baixo |

### P1/P2 — Estrutura e manutenção

| ID | Item | Tipo | Propósito | Ação recomendada |
|---|---|---|---|---|
| P1-11 | `RenderModule.cs` (~223 KB) | Estrutura | Reduzir risco de mudança | Split em `partial class` por responsabilidade: composição, uniforms de shader, generativo, mapping, wall, probes. **Somente com testes de contrato** |
| P1-12 | `MainWindow.xaml.cs` (~130 KB / ~2,9k linhas) | Estrutura | Facilitar manutenção | I7 mecânico terminou; subdividir o núcleo restante por mapa de métodos, não por região contígua |
| P1-13 | `MainWindow.Smokes.cs` (~91 KB) | Testes | Facilitar adições de smoke | Separar por domínio (project/audio/shader/media/output) |
| P1-14 | `ProjectDocument.cs` / `ProjectStore.cs` (~97 KB somados) | Dados | Reduzir acoplamento de schema | Extrair migradores por faixa de versão + tabela de schema |
| P2-1 | Docs divergentes | Documentação | Fonte única de verdade | Atualizar `AGENTS.md` (244 testes), `README.md`, `AI_HANDOFF.md`, `ROADMAP.md` (data + Fase 16 duplicada) |
| P2-2 | `KNOWN_ISSUES.md` parcial | Documentação | Consolidar | Transferir itens de `AI_HANDOFF` para issues com status/código/gate |
| P2-3 | Smoke OSC headless | Testes | Cobrir P1-6 | Só com flag de enable automático do projeto |
| P2-4 | Testes de contrato S/G | Testes | Evitar regressão da tela branca | Fixar ciclo `off → shader1..N → off`, G separado, e `cena vazia = preto` |

### P2 — Polish / curadoria

| ID | Item | Tipo | Propósito |
|---|---|---|---|
| P2-5 | Clip Grid em 768p/125% DPI, >8 cenas | UI | Validar legibilidade sob pressão |
| P2-6 | Thumbnails de vídeo no Media Bank | UI | Avaliar custo de decode antes de implementar |
| P2-7 | Inspector: scroll 768p, colapsar `// CAMERA`, unificar header | UI | Reduzir ruído visual |
| P2-8 | Curadoria ISF de terceiros + conteúdo de mapping ≤10 px | Conteúdo | Qualidade visual |
| P2-9 | Spout/Syphon | Interop | Somente se parceiro de estúdio exigir |
| P2-10 | Branches legadas | Repo | Já arquivadas sem merge; manter como histórico |

---

## 3. Explicação cirúrgica do caso S/G (pedido anterior)

- `S` chama `ShaderModule.Cycle()` (`MainWindow.xaml.cs:487-490`). O ciclo é `off → shader 1..N → off`, persistindo `shader.enabled/file` (`ShaderModule.cs:387-426`). Por isso aparecem `fractal-warp`, `plasma`, `video-pointcloud`, `isf-gradient`, etc. — é a **biblioteca global de shaders**.
- `G` chama `GenerativeModule.Cycle()` (`MainWindow.xaml.cs:494-496`) e percorre **outros** modos (`noise`, `geometry`, `particles`, `feedback`, `precolombian`, `rotoscope`, `signals`, `acid`, `pointcloud`). `G` é um gerador separado, desenhado **abaixo** do shader global (`RenderModule.cs:1841-1843`).
- Portanto, “shaders diferentes com S e com G” é comportamento por design, não bug. O bug era a **tela branca**, com duas causas já corrigidas em `main`:
  1. `cfe4f5f`: cena sem layers caía no `sample.png`; agora cena vazia = preto.
  2. `07dce4b`: `DrawShader` fazia `UseProgram` no início, mas `EnsureGenVideoFrame` → `DrawLayer` trocava o programa bound; o `gl.UseProgram(_shaderProgram)` passou a ser re-emitido após o bind de `u_video`.
- **Validação pendente:** reiniciar o app com o Release atual (não a instância antiga), abrir o projeto isolado e alternar S/G com câmera e sem câmera; conferir `compile ok` e pixel central != branco. O WIP atual do projeto de teste (`video-pointcloud` + generativo/lighting reativados) é do usuário e não foi alterado.

---

## 4. Plano de fechamento em fatias reversíveis

1. **Fatia 0 — saneamento de estado/docs (baixo risco):** atualizar contagem de testes, data do roadmap, duplicidade da Fase 16, WIP obsoleto no handoff. Build + testes.
2. **Fatia 1 — validar S/G no Release atual (baixo risco):** smoke `--smoke-shader`, `--smoke-generative`, teste visual com HD User Facing e cena vazia. Se passar, fechar P1-1.
3. **Fatia 2 — contrato de FX por camada (médio/alto):** ADR primeiro; depois picker/categoria/ordem + migração de schema. Sem tocar em DMX.
4. **Fatia 3 — split estrutural (médio):** `RenderModule`/`Smokes`/`ProjectStore` em `partial` por responsabilidade, um arquivo por vez, com suíte entre fatias.
5. **Fatia 4 — gates físicos (depende do artista):** P0-1..P0-5, um por sessão, com checklist em `PHYSICAL_GATES.md`.

Cada fatia: build Debug → testes Release → smoke específico → validação visual → CHANGELOG + commit `[IA-opencode]`.

## 5. Decisões que precisam de você

1. priorizar **P1-1 (S/G)**, **P1-2 (FX por camada)** ou **P1-11/12 (estrutura)**?
2. autorizar mexer em `RenderModule.cs` e `MainWindow.xaml.cs` (risco médio) ou limitar a dados/testes/docs por enquanto?
3. confirmar se o P4 já tem mapa RGBW sondado; enquanto não houver, manter v16 e nunca zerar 49–64.
4. quer que eu converta cada item P1/P2 em issue/checklist com tags `tipo/prioridade/responsável` dentro de `ROADMAP.md`?

---

## 6. Andamento

- **Fatia 0 executada em 2026-12-18:** docs saneados — testes unificados em 244/244, data do roadmap atualizada, FX/Shaders como camadas renumerado para Fase 23 (com ADR em `DECISIONS.md`) e WIP antigo do handoff rotulado como histórico. Nenhum código, shader, DMX/Lighting ou projeto do usuário tocado.
- **Próxima:** Fatia 1 — validar S/G no Release atual (smokes + teste visual com câmera e cena vazia) antes de abrir FX por camada.
