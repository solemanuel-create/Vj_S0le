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
