# RISKS.md

Registro de riscos, probabilidade, impacto, mitigação, responsável e revisão.

## Riscos de Phase 0 — Fundação

### R-001: SharpGL Comunidade-Mantida

**Descrição:**  
SharpGL é mantida pela comunidade, não por empresa. Pode haver abandono ou falta de suporte futuro.

**Probabilidade:** 🟡 MÉDIA (20%)  
**Impacto:** 🔴 ALTO (Phase 1+ bloqueada)  
**Criticidade:** 🔴 CRÍTICA (20% × 100% = 20)

**Mitigação:**
1. A versão usada e comprovada é SharpGL/SharpGL.WPF 3.1.1; o NuGet não publica versão mais nova (última atualização observada em 2020).
2. Manter dependência explícita e versionada
3. Se SharpGL for abandonada:
   - Fallback: Veldrid (ativa, bem mantida)
   - Ou: Direct3D 11 via SharpDX (Windows native)
4. Documentar alternativas em DECISIONS.md

**Responsável:** @sole87  
**Revisão:** contínua; manter teste de integração WPF/OpenGL e avaliar substituição isolada se surgir versão incompatível ou falha reproduzível.

---

### R-002: Incompatibilidade de Driver OpenGL

**Descrição:**  
GPU com OpenGL < 4.5 não consegue inicializar a aplicação.

**Probabilidade:** 🟡 BAIXA-MÉDIA (10%)  
**Impacto:** 🟡 MÉDIO (Usuário não consegue usar)  
**Criticidade:** 🟡 MÉDIA (10% × 50% = 5)

**Mitigação:**
1. Verificar versão OpenGL no startup
2. Exibir mensagem clara se < 4.5
3. Documentar requisitos em COMPATIBILITY_MATRIX.md
4. Testar com drivers antigos (< 2020)

**Responsável:** @sole87  
**Revisão:** Phase 1 (ao implementar RenderModule)

---

### R-003: Dependências GPL v3 Incompatíveis

**Descrição:**  
Adicionar dependência com licença proprietária ou GPL incompatível pode violar termos.

**Probabilidade:** 🟡 BAIXA (15%)  
**Impacto:** 🟡 MÉDIO (Precisa refatorar)  
**Criticidade:** 🟡 MÉDIA (15% × 50% = 7.5)

**Mitigação:**
1. Verificar licença antes de adicionar dependência
2. Registrar em DEPENDENCIES.md com licença explícita
3. Usar ferramentas como FOSSA.io ou License Finder
4. ADR obrigatória para licenças não-MIT/Apache 2.0

**Responsável:** @sole87  
**Revisão:** Contínuo (cada nova dependência)

---

### R-004: Estabilidade de WPF RenderControl

**Descrição:**  
SharpGL.WPF RenderControl pode ter issues de threading, eventos ou cleanup.

**Probabilidade:** 🟡 MÉDIA (25%)  
**Impacto:** 🟠 ALTO (Crashes aleatórios)  
**Criticidade:** 🟠 ALTA (25% × 80% = 20)

**Mitigação:**
1. Implementar ModuleManager com try-catch
2. Testar teardown/shutdown 10x (vazamento de threads?)
3. Monitorar handles e threads com Process Explorer
4. Se instável: considerar SDL2/GLFW + OpenGL nativo

**Responsável:** @sole87  
**Revisão:** Phase 1 (após implementar Main Loop)

---

## Riscos de Phase 1+ (Futuro)

### R-005: Performance Insufficient for 60 FPS

**Descrição:**  
Renderização não consegue manter 60 FPS em máquina de referência (GTX 1650).

**Mitigação:**  
Testar com 1920x1080, múltiplos quads, vídeo 1080p.  
Se < 60 FPS: profile + otimizar render loop, shaders ou batch rendering.

---

### R-006: Autosave Corrompe Projeto

**Descrição:**  
Se autosave falhar (disco cheio, permissões), projeto pode ficar corrompido.

**Mitigação:**  
Implementar gravação atômica (atomic write) + backup antes de salvar.

---

## Como Adicionar um Risco

Quando surgir um novo risco:

```markdown
### R-NNN: [Título Breve]

**Descrição:**  
O que é o risco? Qual cenário?

**Probabilidade:** 🟢 BAIXA | 🟡 MÉDIA | 🔴 ALTA  
**Impacto:** 🟢 BAIXO | 🟡 MÉDIO | 🔴 ALTO  
**Criticidade:** 🟢 (P×I) | 🟡 | 🔴

**Mitigação:**  
1. Ação 1
2. Ação 2
3. Fallback

**Responsável:** @role  
**Revisão:** Phase X (data)
```

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87
