# KNOWN_ISSUES.md

Problemas conhecidos, limitações e alternativas por fase.

## Fase 0 — Fundação

### Nenhum issue reportado ainda

---

## Fase 1 — Motor Básico

*(Sem issues até implementação)*

---

## Geral

### [NAO VERIFICADO] Compatibilidade com drivers NVIDIA antigos (< 2020)

**Problema:**  
OpenGL 4.5+ pode não estar disponível em GPUs muito antigas.

**Workaround:**  
Testar em máquina com driver atualizado; documentar versão mínima.

**Próximos passos:**  
- Detectar versão OpenGL em startup
- Avisar usuário se < 4.5
- Considerar fallback para OpenGL 3.3

**Status:** ⏳ Aguardando Fase 1

---

## Fase 13 — Videoarte

### [RESOLVIDO] NV12 crashava com access violation por GL_UNPACK_ALIGNMENT

**Problema:**  
`MediaFoundationVideoSource` em modo NV12 crashava com `0xC0000005` dentro de
`RenderModule.UploadNv12` no `TexImage2D` do plano UV (`GL_LUMINANCE_ALPHA`)
quando o vídeo era layer de cena. A causa raiz era o
`GL_UNPACK_ALIGNMENT` default (4): o plano UV tem linhas byte-packed de
`width` bytes (ex.: 557 texels × 2 = 1114 bytes, não múltiplo de 4), então o
driver lia além do fim do array durante o upload.

**Correção:**  
`gl.PixelStore(GL_UNPACK_ALIGNMENT, 1)` antes dos uploads NV12 em
`UploadNv12`, e `TryConsumeNv12` passou a devolver clones dos planos para a
thread GL (a thread de decode continua dona de `_yPlane`/`_uvPlane`).

**Validação:**  
`--smoke-videoart` passou em 2026-12-04:
`videoart=ok:pos=0,8..2,0s:reverse=True:persist=ok` com vídeo NV12
1114x598 como layer de cena em ping-pong A-B.

**Status:** ✅ RESOLVIDO

---

## Hardware — Kinect v1 / áudio do sistema

### [CONHECIDO] MME não expõe a taxa nativa do device — resample do driver derruba a sincronia

**Problema:**
O MME (`waveIn`) publica em `WAVEINCAPS.dwFormats` **quais** formatos o
device suporta, mas **não** em qual taxa ele está *agora*. O Studio 24c
(`Linha (Studio 24c)`) anuncia `48k/44.1k` e `caps_channels=2`, e a taxa
segue a DAW/Universal Control.

**Impacto:**
Se a DAW estiver a 48 kHz e o app abre a 48 kHz → nativo, sem resample.
Se a DAW estiver a 44,1 kHz e o app abre a 48 kHz → o **driver do Windows
resampleia**: aparece um atraso extra e os onsets ficam borrados — o visual
"atrasa" em relação ao som. Como a capability bits agora é negociada
(2026-12-16), o app abre na taxa que o device anuncia, mas **não consegue
saber qual é a taxa nativa**.

**Solução disponível (2026-12-18, schema v28 — opt-in):**
captura **WASAPI shared** via `audio.input_driver="wasapi"` (combo
AUDIO INPUT no painel de dispositivos ou `--audio-driver wasapi`):
NAudio `WasapiRecorder` abre o **formato nativo do endpoint** (medido no
Studio 24c: `rate=44100 ch=2 Extensible/32bit`) — sem o resample forçado
do MME e com o nome amigável do endpoint. O funil `_pending`/FFT/LTC é o
mesmo; decode PCM/float→mono coberto por `AudioWasapiDecodeTests`.
MME segue default ("caminho validado"); trocar o default exige avaliação
em show real.

**Workaround MME (continua valendo):**
alinhar a **DAW e a interface em 48 kHz** e rodar o app com o log conferindo
`Input open '...' rate=48000`. O log em `Debug` avisa quando o device
anuncia mais de uma taxa.

**Status:** MITIGADO via opt-in WASAPI — pendente só a decisão de virar
default após avaliação em show real.

**Checklist de validação em show (para decidir o default):**

1. **Preparar:** projeto de show real + `--audio-driver wasapi` na linha
   de comando (ou combo AUDIO INPUT → WASAPI). Anotar o `input_device`
   salvo no projeto — nomes WASAPI ("Linha (Studio 24c)") diferem dos MME.
2. **Abrir:** conferir no log `[Audio] Input open (wasapi) '...' rate=…
   ch=… fmt=…` — a taxa deve ser a **nativa do endpoint** (ex.: 44100),
   não 48000 forçado. `First capture buffer received (wasapi)` deve
   aparecer em <1 s.
3. **Reatividade:** shaders que usam `u_audio_*`/bandas/onsets devem
   reagir junto com o som (sem atraso perceptível vs. MME). Comparar
   lado a lado na mesma música: anotar se os onsets ficam mais "colados"
   (esperado: sem resample do driver).
4. **Baterias longas:** sessão de ≥30 min — WASAPI shared não pode dar
   crackle/glitches nem crescer memória (o `_pending` ring é o mesmo do
   MME, mas validar Underflow do endpoint).
5. **Troca a quente:** durante o show, trocar de device no combo AUDIO
   INPUT (reabre na hora) e conferir que volta a capturar sem restart.
6. **Fallback:** se qualquer item falhar, voltar para MME
   (`--audio-driver mme` ou combo) e registrar o sintoma aqui — o default
   continua `"mme"` até o checklist passar limpo.
7. **Decisão:** checklist limpo → registrar em `DECISIONS.md` (ADR) e
   virar o default de `audio.input_driver` para `"wasapi"` no schema
   (atenção: projetos antigos com `input_device` em nome MME precisam de
   remapeamento ou fallback de nome no `OpenWasapi`).

---

### [ABERTO] Audiosrv (Windows Audio) em crash-loop — mata toda captura de áudio

**Problema:**  
Nesta máquina (Win11 26100), o serviço `Audiosrv` cai repetidamente:
`svchost.exe_Audiosrv` → `audiosrv.dll` exception `0xc0000005` no mesmo
offset (`0x4f59b`), ~40–50 crashes registrados no Application log
(eventos 1000/7031). O serviço fica `Stopped` na maior parte do tempo.

**Impacto:**  
- `waveInGetNumDevs() = 0` → **nenhum** dispositivo de captura MME existe
  para o `// AUDIO` (mics Realtek, NDI audio, **Kinect USB Audio**).
- O DMO de áudio do Kinect SDK (`INuiAudioBeam` → `IMediaObject`) retorna
  `ERROR_NOT_FOUND (0x80070490)` em `AllocateStreamingResources` e
  `ProcessOutput` — o array de 4 mics do 1473 fica inacessível via SDK.
- NDI áudio recebido continua funcionando (PCM injetado direto no
  AudioModule, não passa pelo Windows Audio).

**Diagnóstico implementado:**  
`AudioInterop.WindowsAudioServiceState()` (advapi32, sem dependências)
consulta o estado do serviço; quando a captura falha por falta de
dispositivos e o Audiosrv não está `Running`, o `LastError` do AudioModule
diz explicitamente "Windows Audio service stopped" em vez do genérico
"no audio input device".

**Workaround:**  
1. `services.msc` → "Windows Audio" → verificar causa das quedas
   (Event Viewer → Application → "Application Error" / fonte
   `audiosrv.dll`).
2. Isolar o driver culpado: desabilitar endpoints de áudio um a um no
   Gerenciador de Dispositivos (suspeitos: "NDI Webcam Audio" ×4 +
   driver `ROOT\MEDIA\0000`, "Kinect USB Audio", interface
   "Studio 24c" ausente, HDMI NVIDIA) e ver se o serviço estabiliza.
3. Atualizar/reinstalar drivers de áudio; checar Windows Update
   (audiosrv.dll 10.0.26100.9974).
4. Quando o serviço estiver estável: o endpoint **"Kinect USB Audio"**
   aparece como dispositivo waveIn — selecionar no picker `// AUDIO`
   (substring "kinect" já funciona via `FindDeviceIndex`). É o fallback
   que dispensa o DMO do SDK.

**Status:** 🟠 ALTO — bloqueia áudio reativo por hardware até o serviço
estabilizar; o pipeline interno (NDI/PCM injetado) não é afetado.

---

### [ABERTO] KinectBridge `--mic`: DMO pronto, bloqueado pelo Audiosrv

**Problema:**  
Implementado `--mic` no `KinectBridge.exe` (SDK 1.8: `NuiGetAudioSource`
via `INuiSensor` → QI `IMediaObject`+`IPropertyStore` → PCM 16kHz mono
s16 → pacotes KFB1 mode=8 intercalados aos frames, `CoInitializeEx` MTA,
`OPTIBEAM`→`SINGLE_CHANNEL_NSAGC` mode=5). `KinectMediaSource` aceita o
sufixo `:mic` na URI, emite `PcmReady` → `MediaModule.PcmSink` →
`AudioModule.InjectExternalPcm`. Tudo correto conforme KinectCommonBridge
(`DataStreamAudio.cpp`/`KinectAudioStream.cpp`), mas `ProcessOutput`
retorna `ERROR_NOT_FOUND` enquanto o Audiosrv estiver em crash-loop
(ver issue acima).

**Impacto:**  
Feature "Kinect mic reativo" (botão MIC no painel KINECT) fica
inoperante até o Windows Audio estabilizar. Sem o sufixo `:mic` o
comportamento visual é idêntico ao anterior.

**Status:** 🟡 MÉDIO — código pronto e testado até o limite do SO;
depende da resolução do issue do Audiosrv.

---

### [ABERTO] Modo `kinect:player` — fix aplicado, falta validar com pessoa no campo

**Problema:**  
O modo Player Index renderizava **100% preto** (77–485 frames, luma=0).
Causa: a segmentação de player index do SDK v1 só atribui índices quando
`skeleton tracking` está habilitado — o `runStream` do bridge não chamava
`NuiSkeletonTrackingEnable`. Fix aplicado: `NUI_INITIALIZE_FLAG_USES_SKELETON`
+ `NuiSkeletonTrackingEnable(nullptr, 0)` quando `mid==5` (player), sem custo
para os outros modos. `rawdepth`/`depth` verificados ao vivo (luma ~104).

**Impacto:**  
Sem o fix o modo era inutilizável (tela preta). Com o fix, **o comportamento
correto é preto quando ninguém está na frente do sensor** — player 0 mapeia
para preto na paleta por design. Piano (motion-diff) só dispara com pessoa
rastreada — semanticamente correto.

**Workaround / validação pendente:**  
Pendente: confirmar com **pessoa a 1,5–2 m de frente pro Kinect** que os
pixels de players 1–6 acendem (probe `kprobe.py player` → luma > 0) e que o
piano dispara notas. Skeleton legacy reportou `seen:0` nos testes (ninguém
no campo de visão ou tracking não adquirindo — verificar `trackingState` se
persistir com pessoa presente).

**Aditivo (2026-12-10):** o `NuiSkeletonTrackingEnable` usava flag `0`, que no
sensor v1 só reporta esqueleto de pessoa **em pé**. Um performer sentado ou
muito perto era descartado silenciosamente — o app via `waiting-body` com
ninguém no palco. Agora o bridge passa
`NUI_SKELETON_TRACKING_FLAG_ENABLE_SEATED_SUPPORT | NUI_SKELETON_TRACKING_FLAG_ENABLE_IN_NEAR_RANGE`
(constantes confirmadas em `NuiSkeleton.h:195-196` do SDK v1.8). **A validação
física acima continua pendente** — o flag corrige a causa, não a prova.

**Status:** 🟡 MÉDIO — fix commitado, validação física pendente.

---

### [CONHECIDO] Conflitos de driver Kinect v1 no Windows 11

**Problema:**  
- Driver de câmera `kinectcamera.sys` (KMDF 2013) falha com **Code 39 /
  "Bad Image"** quando **Memory Integrity (HVCI)** está ativa.
- **libfreenect/ofxKinect exigem Zadig (WinUSB/libusbK)** — instalar
  remove o driver "Kinect for Windows" e quebra o SDK 1.8 (DMO de áudio,
  skeleton). Escolher UM ecossistema.
- Segundo `NuiInitialize` no mesmo processo derruba os image streams —
  APIs legada (global) e por-sensor (`INuiSensor`) não se misturam para
  init; usar a global para streams de imagem e `NuiGetAudioSource` por
  sensor para o DMO (ambos no mesmo bridge, sem re-init).

**Referências de contorno:**  
`i4M1k0SU/kinect-winusb` (kinect10.dll drop-in que funciona com HVCI),
`ovrsr/kinect-senses` (libfreenect+libusb completo, sem runtime MS,
mic array via interface 3 do composite `045E:02BB`).

**Status:** ⚪ BAIXO — documentado; só relevante se HVCI for exigido.

---

## Como Reportar

Encontrou um issue? Adicione aqui com:

```markdown
### [DESCRITOR] Título breve

**Problema:**  
Descrição técnica.

**Impacto:**  
Qual funcionalidade é afetada?

**Workaround:**  
Solução temporária (se houver).

**Próximos passos:**  
O que precisa ser investigado/fixado.

**Status:** 🔴 CRÍTICO | 🟠 ALTO | 🟡 MÉDIO | ⚪ BAIXO
```

---

**Última atualização:** 2026-12-10  
**Mantido por:** @sole87


## Kinect 1473 — E_NUI_NOTPOWERED com webcam integrada (2026-12-10)

Sintoma: Kinect enumerado (LED aceso) mas `NuiInitialize` falha com
0x8301027F e o sensor desliga (some do PnP). Causa: a webcam integrada
HD UserFacing tambem e' USB interna — webcam+kinect simultaneos excedem
banda/energia. Nao e' defeito do hardware: `KinectBridge.exe --stream`
standalone funciona. Workaround: 1 fonte de camera por vez — resolvido e VALIDADO fisicamente (2026-12-10, smoke 45s):
arbitragem no MediaModule (ultimo pedido vence) + skeleton cedendo USB +
botao REC/tools\kinect-recover.ps1 para drivers travados. Se o Kinect
plugado nao for reconhecido: REC (UAC) ou rodar tools\kinect-recover.ps1
como admin; depois replug na porta USB 2.0.

## Verificação de áudio em 2026-12-18

Na execução gráfica de validação, a entrada Studio 24c abriu em 48 kHz e recebeu o primeiro buffer. A estabilidade em uma apresentação longa e a captura simultânea com Kinect seguem pendentes. Os relatos anteriores de falha do serviço de áudio permanecem no histórico.
