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

**Última atualização:** 2026-12-03  
**Mantido por:** @sole87
