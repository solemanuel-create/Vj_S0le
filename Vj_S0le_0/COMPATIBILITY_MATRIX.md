# COMPATIBILITY_MATRIX.md

Requisitos de sistema operacional, GPU, drivers e dispositivos por fase.

## Requisitos Mínimos

| Componente | Requisito Mínimo | Recomendado | Testado |
|-----------|-----------------|-------------|---------|
| **OS** | Windows 11 (22H2+) | Windows 11 (latest) | Windows 11 Pro |
| **GPU** | NVIDIA com OpenGL 4.5 | NVIDIA GTX 1660+ | GTX 1650 4GB |
| **Driver NVIDIA** | 500.0+ | Latest | 546.0+ |
| **.NET Runtime** | 9.0.0 | 9.0.0 (latest patch) | 9.0.0 |
| **RAM** | 8 GB | 16 GB | 16 GB DDR4 |
| **Storage** | 2 GB SSD | 10 GB SSD | 256 GB NVMe |
| **Monitor** | 1920x1080 60Hz | 2560x1440 60Hz+ | 1920x1080@60Hz |

## Fases e Requisitos Adicionais

### Fase 1–5 (Core + Render + Projeto + Mídia)
- Sem requisitos adicionais

### Fase 3 (Webcam)
- **Dispositivo:** Webcam USB 2.0+
- **Driver:** Windows 11 nativo (MediaCapture) ou DirectShow
- **[NAO VERIFICADO]** Webcams USB 3.0 (latência pode variar)

### Fase 4 (Segunda Tela)
- **Saída:** DisplayPort ou HDMI (mínimo 1920x1080@60Hz)
- **Monitor/Projetor:** Qualquer padrão (testado com Full HD)

### Fase 7 (MIDI)
- **Dispositivo:** Teclado/controlador MIDI USB
- **Driver:** Windows 11 nativo (MME / Windows Multimedia)
- **[NAO VERIFICADO]** Interfaces MIDI RJ-45 antigas

### Fase 9 (Áudio Reativo)
- **Entrada de áudio:** Microfone, line-in ou loopback virtual (winmm/waveIn, PCM 16-bit mono)
- **Formato:** 48 kHz (fallback automático para 44,1 kHz pelo `dwFormats` do dispositivo)
- **Testado:** 6 entradas enumeradas (`--list-audio`: line-in `Studio 24c`, microfone Realtek, 4 áudios NDI); captura na `Linha (Studio 24c)` abriu/fechou limpa (269 buffers em ~5,7 s)
- **[PENDENTE]** Música real (bandas/onsets/BPM ao vivo) e verificação com múltiplas placas de som

### Fase 10 (Shaders GLSL/ISF)
- **GLSL:** versão 1.20 (compatível com o contexto legado do SharpGL); `#version` opcional em arquivos comuns, obrigatório no prólogo ISF
- **ISF:** somente `CATEGORY: Generator` com inputs `float`/`bool`/`long`; filtros com imagem/áudio são rejeitados nesta fase
- **Testado:** Intel UHD Graphics (OpenGL 4.6) compilou GLSL e ISF e passou a sonda de pixel (`probe=px=51,204,102`, ISF `25,51,229`)
- **Requisito:** OpenGL 2.0+ para `GLSL 1.20`; nenhuma dependência nova
- **[PENDENTE]** Shaders de autoria em projetor/saída real

## Matriz de Compatibilidade Conhecida

| Dispositivo | Versão | Fase | Status | Notas |
|-------------|--------|------|--------|-------|
| **NVIDIA GTX 1650** | — | 1–19 | ✅ Testado | Referência principal |
| **NVIDIA RTX 3080** | — | 1–19 | ✅ Suportado | Overkill, estável |
| **Intel Arc A770** | — | 1–19 | [NAO VERIFICADO] | OpenGL 4.6, testar |
| **AMD Radeon RX 6700** | — | 1–19 | [NAO VERIFICADO] | Verificação necessária |
| **Logitech C920 Webcam** | — | 3 | ✅ Testado | Latência < 50ms |
| **Arturia KeyLab 88** | — | 7 | [NAO VERIFICADO] | MIDI USB padrão |
| **BenQ SW240** Monitor | — | 4 | ✅ Testado | Projetor simulado |

## Incompatibilidades Conhecidas

| Cenário | Razão | Fase | Workaround |
|---------|-------|------|-----------|
| **Intel Integrated Graphics** | OpenGL 4.5 limitado | 1+ | Usar dGPU dedicada |
| **Windows 10 / Windows Server** | Fora do escopo | 0 | Atualizar para Win 11 |
| **Drivers NVIDIA < 500** | OpenGL 4.5 não garantido | 1 | Atualizar driver |
| **Múltiplas GPUs (SLI)** | Não testado | [NAO VERIFICADO] | Usar GPU primária |

## Teste de Compatibilidade

Para validar seu sistema, rode:

```bash
dotnet run --project Vj_S0le_0/Vj_S0le_0.csproj
# Esperar inicialização
# Verificar console: "OpenGL Version: X.X"
# Se >= 4.5: ✅ Compatível
# Se < 4.5: ❌ Driver/GPU incompatível
```

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87
