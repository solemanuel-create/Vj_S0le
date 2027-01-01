# Protocolo KFB1 (KinectBridge → KinectMediaSource)

Protocolo binário pelo `stdout` do `KinectBridge.exe` para o
`Media/KinectMediaSource.cs`. O bridge roda em processo nativo (SDK Kinect v1
é .NET Framework e não carrega no .NET 10); o C# só lê pacotes KFB1 e publica
frames BGRA, PCM do microfone ou nuvem de pontos no pipeline de vídeo.

O bridge é iniciado como `KinectBridge.exe --stream <modo>` (com `--mic` quando
a URI pede o microfone). O `stderr` é texto de log/erro (linhas JSON
`{"error":...}`), lido em thread própria e nunca faz parte do stream binário.

## Cabeçalho (16 bytes, little-endian)

| Offset | Tamanho | Campo | Descrição |
|---|---|---|---|
| 0 | 4 | `magic` | bytes ASCII `K`, `F`, `B`, `1` |
| 4 | 1 | `mode` | id do modo (ver tabela abaixo) |
| 5 | 1 | `flags` | reservado para uso futuro (ignorado pelo leitor) |
| 6 | 2 | `reserved` | ignorado |
| 8 | 2 | `width` | `u16 LE` — largura do frame; em `mode=8` é a taxa de amostragem do mic |
| 10 | 2 | `height` | `u16 LE` — altura do frame; em `mode=8` é o número de canais |
| 12 | 4 | `payloadBytes` | `u32 LE` — tamanho do payload que segue o cabeçalho |
| 16 | `payloadBytes` | `payload` | conteúdo depende do `mode` |

Um pacote é sempre cabeçalho de 16 B + payload contíguo; não há alinhamento,
CRC nem tamanho máximo de cabeçalho além disso.

## Modos

| `mode` | Origem (`KinectBridge/main.cpp`) | Payload | Destino no C# |
|---|---|---|---|
| 1 | `color` | BGRA `width×height` | frame (`PixelsBgra`) |
| 2 | `depth` | BGRA colorizado | frame |
| 3 | `rawdepth` | BGRA | frame |
| 4 | `infrared` | BGRA | frame |
| 5 | `player` (player index) | BGRA | frame |
| 6 | `pointcloud-depth` | BGRA sintetizado 2D | frame |
| 7 | `pointcloud-color` | BGRA sintetizado 2D | frame |
| 8 | microfone (`--mic`) | PCM `s16le` mono/multi-canal | `PcmReady` + `MicLevel/MicOnset` (não vira frame) |
| 9 | `pointcloud3d` | `u32 count` + N registros de 16 B | `PointVerts/PointCount` (`IPointCloudSource`) |
| 10 | `pointcloud3d-depth` | idem 9 | idem |
| 11 | `pointcloud3d-ir` | idem 9 | idem |

Modo `0` não é emitido (modo desconhecido → bridge sai com erro no `stderr`).

### Frames BGRA (`mode` 1–7)

- `width`/`height` lidos como `u16 LE`; o leitor rejeita `<= 0` ou `> 4096` e
  `payloadBytes <= 0` ou `> 64 MB` (marca `Faulted` com `frame invalido`).
- O leitor força `A = 255` em todos os pixels (canal 3 de cada 4 bytes). Sem
  isso um alpha 0 desenharia transparente no blend `SRC_ALPHA` do renderer.

### Microfone (`mode` 8)

- `width` = sample rate (ex.: 16000), `height` = canais (>= 1), payload =
  amostras `s16le` entrelaçadas.
- Limites: `payloadBytes > 0` e `<= 4 MB`, `width > 0`. Fora disso o payload é
  descartado (lido e ignorado) sem derrubar o stream.
- `DeliverAudio` converte para `float` mono (`v / 32768f`, média dos canais),
  atualiza o envelope/base do `u_smoke` e dispara `PcmReady(samples, sampleRate)`
  na thread leitora. Exceções de assinantes são ignoradas.

### Point cloud GPU (`mode` 9/10/11)

- `payloadBytes` > 4 e <= 8 MB (senão é pulado e o stream continua).
- `payload[0..4]` = `u32 count`; em seguida `count` registros fixos de 16 B:
  `f32 x, f32 y, f32 z` (espaço da câmera, metros) + `u8 r, u8 g, u8 b, u8 a`
  (`a = 255` válido; `a = 0` slot inválido na grade emitida pelo bridge).
- `need = 4 + count * 16`; se `count <= 0` ou `need > payloadBytes`, o pacote é
  descartado. Payload exato é reutilizado sem cópia; payload maior é cortado
  para `need`.
- `KinectMediaSource.PointRecordOffset = 4`, `PointRecordSize = 16` — o
  renderer (`RenderModule.PointCloud.cs`) usa essas constantes.
- O frame lógico publicado é 640×480 (usado só para o fit/cover da camada).

## Sincronização e erro

- Se os 4 primeiros bytes do cabeçalho não forem `KFB1` (texto perdido,
  bridge antigo, stream corrompido), `Resync` desliza uma janela de 4 bytes até
  reencontrar o magic e então relê os 12 bytes restantes do cabeçalho.
- `ReadExact` lê até completar o bloco ou EOF; EOF encerra o loop.
- Falha de leitura/exceção com `_stop == false` → `Faulted` + `LastError`.
  O `Update` detecta processo morto mesmo em `Ready`, marca `Faulted` e
  re-tenta o `Open()` com backoff (`_retrySeconds`, 4 s após frames voltarem),
  serializado contra `Close()` por `_lifeGate`.
- `Close()` marca `_stop`, mata a árvore do processo, zera `_latest/_pointVerts`
  e a publicação dos três caminhos (BGRA, point cloud, test pattern) checa
  `_stop` sob `_frameGate` para não republicar depois do fechamento.

## Modos sintéticos (sem hardware)

- `kinect:test` (`mode` interno `test`): 640×480 BGRA animado a ~30 Hz +
  microfone sintético 220 Hz / 512 amostras @ 16 kHz via `PcmReady`.
- `kinect:pointcloud3d-test`: busto 3D animado em grade 320×240 (~poucos
  milhares de pontos, `PointRecordOffset + count*16` bytes), sem processo.

## Sufixo de microfone na URI

Qualquer URI visual pode terminar em `:mic`, `+mic` ou `-mic`
(`kinect:color:mic`, `kinect:pointcloud3d+mic`). O construtor remove o sufixo
antes de `ParseMode` e liga `--mic` no bridge; `WantsMic`/`HasMic` refletem isso.
