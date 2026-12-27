# PHYSICAL_GATES.md — checklist de validação em hardware real

 gates que só fecham com dispositivo físico na mesa. Software-side já foi
 verificado onde possível (ver "Verificado em 2026-12-04" no fim).

## Como rodar

Todos os comandos a partir de `Vj_S0le_0/bin/Debug/net10.0-windows10.0.22621/`
(ou `dotnet run --project ... -c Release -- --args`).

---

## Roteiro de fechamento 2026-12-27 (gates restantes)

Sem harness proprio: os comandos abaixo usam diretamente o executavel Release ja compilado
e os logs em `Vj_S0le_0/bin/Release/net10.0-windows10.0.22621/logs/`. Nao alteram driver,
HVCI nem projeto do artista. (O script temporario `tools/gate-live-2026-12-27.ps1` foi
removido apos falso positivo `IDP.Generic` do Avast em 27/12 — sem impacto no app.)

1. **Preflight (2026-12-27, fechado):** .NET Desktop `10.0.16` OK, OpenGL `4.6.0 NVIDIA 621.47` confirmado nos logs, Realtek(R) Audio + alto-falantes OK, HVCI `Enabled=0` (decisao do usuario: manter desligado por ora, reavaliar em janela controlada). Kinect 1473 e Studio 24c conectados e presentes (PnP `OK`).
2. **Point cloud 3D com pessoa em movimento (~20 s, 2026-12-27, medido):** `--kinect pointcloud3d --smoke-latency --smoke-seconds 20 --smoke-exit --no-dialog` (`session-20261227-065831.log`): `fps_avg=31,10 fps_min=19,89 fps_max=32,20 render_ms_avg=1,67 latency=p50_ms=0,92:p95_ms=5,15 samples=615 render_health=Healthy`. Kinect skeleton suspenso para claim USB e modo `pointcloud3d` adicionado com sucesso. **Pendente confirmacao visual humana:** silhueta/mascara, parallax/auto-orbita e cor RGB real com pessoa em movimento.
3. **A/B `pointcloud-color` (~20 s, 2026-12-27, medido):** `--kinect pointcloud-color ...` (`session-20261227-065906.log`): `fps_avg=31,45 fps_min=22,62 fps_max=32,25 render_ms_avg=1,56 latency=p50_ms=0,93:p95_ms=4,60 samples=623 render_health=Healthy`. Performance equivalente ao 3D neste host. **Pendente comparacao visual humana** (reprojecao 2D vs nuvem 3D estruturada).
4. **Studio 24c MME/WASAPI (2026-12-27, abertura/medicao):**
   - MME (`session-20261227-065943.log`): `[Audio] Input open 'Mic/Inst/Line In 1/2 (3- Studio' rate=48000 ch=2 buffers=4x256 device_rates=48k/44.1k` + `First capture buffer received`; `fps_avg=31,29 latency=p50_ms=0,91:p95_ms=5,52 samples=618`; nivel observado `rms~0,14-0,19 onsets/bpm ativos` (sinal presente na janela).
   - WASAPI (`session-20261227-070019.log`): `[Audio] Input open (wasapi) 'Mic/Inst/Line In 1/2 (3- Studio 24c)' rate=48000 ch=2 fmt=Extensible/32bit buffers=native` OK, mas `rms=0,000 onsets=0` na janela inteira ? **sem sinal roteado/injetado no momento do teste**. **Pendente:** repetir com sinal controlado em **Input 1** e depois **Input 2**, confirmar `rms`/bandas reagindo ao jack correto e ausencia de clipping; anotar p50/p95 por backend.
5. **Gates visuais/manuais (ainda pendentes):** legibilidade DPI/distancia no monitor de palco; confirmacao auditiva dos alto-falantes Realtek; instalacao limpa do .NET 10 no computador de palco; validacao estetica do artista (densidade/tamanho do point cloud e crossfade no projetor).

---

## Gate A — Projetor 1920x1080@60Hz + Video Mapping

**Software pronto (2026-12-10, revalidado):** `--smoke-latency --smoke-seconds 8 --smoke-exit --no-dialog` => `latency=p50_ms=7,51:p95_ms=13,73:samples=232` (submit->glFinish, exclui present/scanout) e `--smoke-output` cobre fallback de tela indisponivel. **Harness pronto (2026-12-10):** `tools\gate-a-latency.ps1` roda o app com `--program-out --out-screen N` + `--smoke-latency` e extrai SMOKE-SUMMARY do log; `-PresentMon` tenta captura ETW (`MsBetweenPresents`/`InputToPhotonLatency`) se `presentmon` estiver no PATH; `-FullscreenPrimary` alterna para fullscreen na tela principal. **Validado na TV (DISPLAY5, 2026-12-10, 10s):** program-out 1920x1080, `p50_ms=7,21:p95_ms=18,50:samples=289`, fps_avg=29,7, shutdown limpo. **Pendente fisico (opcional, nao bloqueia saida):** mapping de quads sobre superficie real + medicao objetiva PresentMon (`MsBetweenPresents`/InputToPhotonLatency) ou fotodiodo no projetor.

**Revalidacao 2026-12-20 (`[IA-opencode]`, Release, projeto isolado):** `EnumDisplaySettings` confirmou `\\.\DISPLAY1 = 1920x1080@144Hz` (console) e `\\.\DISPLAY5 = 1920x1080@60Hz` (saida). Comando: `Vj_S0le_0.exe --data-dir=C:\Users\sole8\AppData\Local\Temp\opencode\vj-fat2 --project=...\isolado.json --program-out --out-screen=1 --out-res=1080p --smoke-latency --smoke-seconds=30 --smoke-exit --no-dialog`. Log: `program-out on \\.\DISPLAY5 1920x1080 res=1920x1080`, `p50_ms=12,62:p95_ms=24,50:samples=940` (submit->glFinish), `fps_avg=30,91`, `render_ms_avg=14,41`, `render_ms_max=61,02`, `app_exit=0`, `shutdown clean`, sem `ERROR`/Fatal. O PresentMon local (`C:\Program Files\NVIDIA Corporation\FrameViewSDK\bin\PresentMon_x64.exe`) rejeitou `--v2_metrics`/`--write_display_metadata` e, com as flags suportadas, terminou `exit=1` sem CSV (provavelmente permissao ETW); nao houve elevacao UAC sem autorizacao. Portanto a estimativa conservadora do checklist (`render_ms_max + 2x(1000/fps_min) ~= 153ms`) nao e usada para aprovar o gate: a medicao objetiva de scanout/input-to-photon e a inspecao visual de crossfade/tearing no projetor seguem pendentes com o artista.

Hardware necessário: projetor/TV 1080p ligada como 3ª saída (ou 2ª tela).

**PARCIALMENTE VALIDADO 2026-12-09 — TV como 2ª tela (DISPLAY5)**:

- [x] Saída limpa dedicada no display 2: `ProgramOutWindow` borderless
  fullscreen/topmost/sem cursor/taskbar (`--program-out --out-screen=1
  --out-res=1080p`), só a composição final — confirmado visualmente
  pelo artista. UI permanece intacta na tela 1 (arquitetura Resolume/
  MadMapper: console screen + program out dedicado).
- [x] Composição renderiza em resolução de programa fixa (native/HD/
  QHD/UHD), independente do tamanho da janela de UI — corrige o
  "não encaixa" reportado.
- [ ] Falta: projetor físico real (TV ≠ superfície de projeção — mapping
  de quads não se aplica a TV 1:1), flicker/tearing em 60Hz, medição
  de latência PresentMon/fotodiodo.

Checklist original (quando houver projetor):

1. `Vj_S0le_0.exe --screen 1 --fullscreen --no-dialog`
   - [x] Imagem limpa no display 2, sem HUD/bordas — *via program-out
     dedicado (mais correto que fullscreen de janela única)*
   - [ ] Trocar de cena com `1`-`9`: crossfade suave, sem tearing —
     *validar no projetor*
2. Mapping físico: `M` abre editor → posicionar 4 cantos do quad sobre a
   área de projeção real → salvar projeto → reabrir e conferir cantos.
   - [ ] Tolerância visual ±10px entre preview e projeção
3. `--smoke-latency --smoke-seconds 15` com `--screen 1 --fullscreen`
   - [ ] Anotar `p95` do SMOKE-SUMMARY + `render_ms_avg`/`render_ms_max`
     (tempo CPU do RenderAll); medir lag perceptível projétil→tela
     (budget 50ms = GPU ~2ms + render ~1ms + DWM compose + scanout
     ~1-2 frames + cabo+projetor)
   - [ ] Medição objetiva do scanout (escolher uma):
     a) **PresentMon** (Intel, open-source): `PresentMon.exe --process_name Vj_S0le_0.exe --stop_existing_session`
        → coluna `MsBetweenPresents`/`InputToPhotonLatency` se disponível;
        compose+scanout real medido via ETW.
     b) **Fotodiodo/fotogate**: apontar para o projetor, tocar frame de
        cor única via test card + medir com osciloscópio/lógica — overkill
        para a maioria dos casos.
     c) **Estimativa conservadora**: `render_ms_max` + 2×(1000/fps_min)
        já cobre DWM compose + 1 frame de scanout; se ficar < 50ms o gate
        passa por margem.
4. Hot-unplug físico: com `--screen 1 --fullscreen` (ou program-out na TV),
   puxar o cabo por ~5s e reconectar.
   - [x] **VALIDADO NA TV (2026-12-10, cabo real):** sem crash; ciclo
     completo no log — `topology changed` -> `feed suspended` (t=32s) ->
     `program-out on \.\DISPLAY5` (t=46s) -> `screens=2`; feed voltou
     sozinho, smoke 120s completou (3611 frames, fps_avg=30,4,
     shutdown limpo). Fix em 3 camadas: settle 750ms + re-target por
     DeviceName + hook Win32 WM_DISPLAYCHANGE que tira a janela do display
     moribundo antes do deadlock do media layer WPF.

## Gate B — Controlador MIDI físico ✅ APROVADO 2026-12-08 (APC40)

Hardware: APC40 / APC Key 25 / APC MINI / qualquer controlador.

1. Conectar e abrir: `Vj_S0le_0.exe --no-dialog`
   - [x] HUD `MIDI:` mostra o dispositivo certo — `Akai APC40` auto-selecionado como input no hot-plug (log `device change: inputs=4`)
   - [x] Learn → fader 1 controla `layer.opacity` ao vivo (Ctrl+M → ↓ → Enter → move controle; `L` e `Ctrl+1..8` são atalhos diretos)
   - [x] Pads disparam notas do piano (som via Live TD → Vital)
   - [x] Desconectar/reconectar cabo USB no meio do uso → sem crash, fader voltou a responder
   - Nota: pad mapeado pra scene.switch dispara nota+piano junto — usar knob/botão pra cenas
2. `Vj_S0le_0.exe --smoke-midi --smoke-seconds 12 --smoke-exit --no-dialog`
   - [x] `midi=ok:in=4:out=5:maps=2:persist=ok:scene=ok:fader=ok:learn=ok:map=ok:name=ok:send=ok:lat_ms=22,7`

## Gate C — Entrada de áudio real (bandas/BPM)

Hardware:interface com sinal (Studio 24c já detectada).

**VALIDADO 2026-12-09 — guitarra ao vivo no canal 1 do Studio 24c**
(`--generative --gen-mode precolombian`, log `gatec-guitar.log`):

- [x] Barras LOW/MID/HIGH reagem à guitarra (`lo=0,37 mid=0,29` em ataques,
      `hi≈0` — espectro correto para instrumento sem agudo)
- [x] BPM estimado **travou em 100 por ~25 s** de andamento constante e
      seguiu variações de tempo depois (100→50→88→66) — o estimador
      responde a mudanças reais de andamento
- [x] Onsets disparam nos ataques (0→23 acumulados durante a performance)
- [x] Auto-gain + envelope attack/release ativos sem saturar a UI
- Nota: o critério "±3 do BPM da faixa" foi substituído por validação com
  instrumento (decisão do artista — sem faixa de referência). O caminho
  faixa→mic acústico foi testado e descartado: o Windows não tinha saída
  audível configurada para os alto-falantes.

1. Tocar música na entrada e abrir:
   `Vj_S0le_0.exe --audio --audio-in "Studio 24c" --no-dialog`
   - [x] Barras LOW/MID/HIGH no inspector reagem à música
   - [x] BPM estimado fica perto do BPM real da faixa (±3) — *via andamento
     constante de guitarra (lock em 100)*
   - [x] Onsets disparam nos kicks — *análogo: ataques de palhetada*
2. `Vj_S0le_0.exe --audio --audio-in "Studio 24c" --smoke-seconds 15 --smoke-exit --no-dialog`
   - [x] `blocks>0` no log de shutdown; RMS/bandas com sinal real medidos
     (`rms≈0,19–0,33`, `lo≈0,28–0,37` durante a performance)

## Gate D — Webcam + síntese (piano)

Hardware: câmera real (EOS já detectada) + synth/DAW ou GS Wavetable.

1. `Vj_S0le_0.exe --piano --piano-webcam EOS --no-dialog`
   - [ ] Mão na frente da câmera acende pads na grade 8x6
   - [ ] Notas saem no sintetizador (ouve o som)
   - [ ] `P` desliga → all-notes-off (nenhuma nota fica pendurada)
   - [ ] `[`/`]` ciclam escala, `-`/`+` mudam oitava
2. Latência percebida mão→som: anotar (alvo <100ms; análise a 15Hz = ~66ms/tick)

## Gate E — Video wall 3ª/4ª tela (2x2)

**Software pronto (2026-12-10, revalidado):** `--smoke-wall --smoke-exit --no-dialog` => `wall=ok:cells=4:mirror=on:health=Healthy` (composicao 4 celulas, shader/generativo por celula, shutdown clean). 1x2 real ja validado antes. **Pendente fisico:** conectar 4 telas e rodar o checklist 2x2 abaixo.

Splitter 2×2 validado em 2026-12-18 com duas telas e um projetor. O cartão numerado foi enviado à DISPLAY5 e o operador confirmou a distribuição. O Windows enumerou DISPLAY1 e DISPLAY5. A validação com quatro saídas independentes continua pendente.

1. Com 4 telas: `Vj_S0le_0.exe --wall --wall-screens=0,1,2,3 --no-dialog`
   - [ ] Janela cobre as 4 telas em grid, uma cena por célula
   - [ ] `W` desliga o wall sem crash
2. Sem 4 telas, validar o que existe:
   `Vj_S0le_0.exe --wall --wall-screens=0,1 --no-dialog`
   - [ ] 1x2 real: cada monitor mostra sua cena (verificado em log:
     `union={X=-1920,Y=0,Width=3840,Height=1080} cells=2`)
   - [ ] `--wall-quads` divide a tela atual em 4 células (preview/teste)

---

## Verificado em 2026-12-09 (software-side, revalidação pós transform v2)

| Item | Resultado |
|---|---|
| Fullscreen + latência | `--screen 1 --fullscreen --smoke-latency` 15s em DISPLAY5: GPU pipeline **p50=0,97ms / p95=14,02ms** (submit→glFinish, exclui present/scanout); `render_ms_avg=3,00` / `render_ms_max=40,19`; fps_avg=29,0 / fps_min=17,6 |
| Saída/fallback smoke | `--smoke-output --screen 5` (inexistente): `[Output] Screen 5 unavailable; falling back to primary` → DISPLAY1; `output=ok:screens=2:...;fallback=\\.\DISPLAY1` no SMOKE-SUMMARY |
| Program-out + transform v2 | `--program-out --out-screen=1` na DISPLAY5 com rotação+mirror+crop ativos no projeto: feed transformado confirmado por captura de tela (commit `07d156f`) |

## Verificado em 2026-12-08 (software-side, sem projetor)

| Item | Resultado |
|---|---|
| Fullscreen + latência | `--screen 1 --fullscreen --smoke-latency` 15s: GPU pipeline p50=4,69ms / **p95=23,84ms** (submit→glFinish, exclui present/scanout); `render_ms_avg=7,90` / `render_ms_max=58,12`; fps_avg=26,4 (rodando em paralelo com a instância live — máquina sob contenção) |
| Saída/fullscreen smoke | `--smoke-output` em `--screen 5` (inexistente): `[Output] Screen 5 unavailable; falling back to primary` → DISPLAY1; `output=ok` no SMOKE-SUMMARY; fullscreen em DISPLAY5 (2ª tela) confirmado |
| Hot-unplug (código) | `OutputModule.OnDisplaySettingsChanged` re-aplica `RequestedScreen`/wall em qualquer mudança de display; `Apply()` cai pra primária se a tela pedida sumiu — mesmo caminho do smoke de fallback acima |
| NDI OUT | fonte `Vj_S0le_0` transmitindo program output limpo (composition FBO sem overlays) — testável com NDI Studio Monitor/OBS |

## Verificado em 2026-12-04 (software-side, sem ação física)

| Item | Resultado |
|---|---|
| Câmeras | 6 detectadas; `EOS Webcam Utility` abriu 1280x720 real (`webcam=ok`) |
| Áudio | `Linha (Studio 24c)` abriu 48kHz/FFT2048; 369 buffers em 8s, clean |
| MIDI | 3 entradas / 4 saídas enumeradas; piano smoke enviou notas reais (`send=ok`) |
| Wall 1x2 | `screens=[0,1]` → união 3840x1080, `cells=2`, fps ~24 |
| Wall quads | `--smoke-wall` → `wall=ok:cells=4:health=Healthy` |
| Ícone | `Assets/VjS0le.ico` no exe e na janela |

## Pendências que NÃO fechei (precisam de você)

- ~~Soak de 1h no hardware de referência~~ **VALIDADO 2026-12-10** (re-run após fix do decode): `session-20261210-161632.log` — 3600,4s, 112.446 frames, `fps_avg=31,26` (`min=5,67`/`max=32,47` — picos pontuais, provável GC/janela do decode inicial), `render_ms_avg=2,10`, handles +44 e threads 38→39 estáveis em 1h, `Healthy`/`Healthy` o tempo todo, shutdown limpo. Ressalva: o MP3 de fundo parou no fim da faixa (playlist de 1 música não dá loop — `LocalAudioPlayer` só repete com ≥2 faixas); pipeline de áudio reativo exercitado nos primeiros minutos. Primeira tentativa do dia (`session-20261210-154923`) travou aos ~22min — decode MF do MP3 na UI thread, corrigido em `e23bf28`.

- Luz real no projetor + mapping físico (Gate A)
- Controle físico do MIDI (faders/knobs com a mão — Gate B)
- Câmera real apontada + som do synth audível (Gate D)
- 2 monitores/projetores extras para o 2x2 (Gate E)

## Gate Kinect/USB (2026-12-10)

- [x] Arbitragem webcam×kinect validada: smoke 45s com `webcam:HD` +
  `kinect:player` na mesma cena — convergiu para kinect:player, skeleton
  suspenso antes do Open, 45s de stream 640x480 sem `E_NUI_NOTPOWERED`,
  fps~32, shutdown limpo.
- [x] `kinect_skeleton` tracking com pessoa real: smoke 40s, `frames=1133` (~27fps de joints rastreados), sensor estavel, shutdown limpo. Obs: skeleton so' roda sem layers webcam:/kinect: na cena (arbitragem USB).
- [ ] Botão REC / `tools/kinect-recover.ps1`: testar quando um driver
  realmente travar (hoje só testado o fluxo de elevação).


## 2026-12-18 — Kinect rawdepth

- [x] Windows reconheceu câmera e áudio do Kinect com status OK.
- [x] A ponte nativa compilada leu 30 quadros rawdepth 640×480 reais.
- [x] Sessão isolada de 15 s carregou o shader depth-fog, enviou a textura 80×60 à GPU e processou 136 frames de tracking. Render e projeto terminaram saudáveis.
- [x] Presença, centroide e zonas com pessoa movendo os braços: validação visual confirmada pelo operador em 2026-12-18. Sem medição quantitativa de precisão.

## 2026-12-18 — Kinect Player Index

- [x] Player Index exibiu silhueta colorida ao vivo na saída do aplicativo. A captura visual e o log confirmaram a textura 640×480.
- A verificação foi visual. Não foi feita medição de precisão de segmentação.

## 2026-12-18 — Nuvens de pontos Kinect

- [x] Depth Point Cloud exibiu a cena por distância. O log confirmou upload de 640×480.
- [x] Color Point Cloud exibiu a cena colorida reprojetada. O log confirmou upload de 640×480.
- A validação foi visual. A ponte produz uma imagem 2D reprojetada.

## 2026-12-18 — Vídeo local e ping-pong

- [x] Um MP4 local foi decodificado em NV12 e enviado ao renderizador.
- [x] O smoke `--smoke-videoart` observou inversão de direção na região 0–2 s, com posições de 0,2 a 1,8 s. A configuração persistiu após recarregar.
- O teste usou a GPU e o decoder desta máquina. A validação em projetor físico permanece separada.

## 2026-12-18 — Splitter 2×2

- [x] Cartão 1920×1080 com quatro quadrantes enviado à DISPLAY5.
- [x] Operador confirmou a distribuição nas duas telas e no projetor.
- [ ] Quatro saídas independentes e quarta superfície física ainda não foram verificadas.
