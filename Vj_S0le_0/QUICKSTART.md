# QUICKSTART.md

Comece em 5 minutos.

## 1️⃣ Verificar Pré-requisitos

```bash
# Windows 11+
Verify-OSVersion

# .NET 9.0 SDK
dotnet --version        # Output: 9.0.100 ou superior

# Visual Studio 2026 com workload WindowsDesktop
# File > New Project > .NET C# > WPF App > criar teste simples

# NVIDIA GPU (testar mais tarde)
# Settings > Display > Advanced > OpenGL version (esperado: 4.5+)
```

## 2️⃣ Clone & Build

```bash
cd /d C:\Users\seu-usuario\source\repos
git clone https://github.com/seu-usuario/Vj_S0le_0.git
cd Vj_S0le_0

dotnet restore
dotnet build -c Release
```

**Esperado:**
```
✅ Build succeeded. 0 warnings.
```

## 3️⃣ Primeira Execução

```bash
dotnet run --project Vj_S0le_0/Vj_S0le_0.csproj -c Release
```

**Phase 0:** Projeto compila (UI placeholder até Phase 1)

## 4️⃣ Entender o Projeto

**Leia nesta ordem:**

1. [README.md](./README.md) — Visão geral, stack, especificações (5 min)
2. [ARCHITECTURE.md](./ARCHITECTURE.md) — Componentes e contratos (10 min)
3. [ROADMAP.md](./ROADMAP.md) — Fases, cronograma, MVP (5 min)
4. [AI_HANDOFF.md](./AI_HANDOFF.md) — Estado atual e próximos passos (5 min)
5. [DECISIONS.md](./DECISIONS.md) — Arquitetura decision records (10 min)

**Total:** ~35 minutos para overview completo.

## 5️⃣ Próximo Passo

**Phase 1 — Motor Básico:**
- Criar janela WPF com OpenGL viewport
- Implementar Main Loop a 60 FPS
- FPS counter e logging
- Isolamento de falhas de módulo

Ver [ROADMAP.md > Phase 1](./ROADMAP.md#fase-1--motor-básico) para detalhes.

---

## 📞 Dúvidas?

| Pergunta | Resposta |
|----------|----------|
| **Como compilo?** | `dotnet build -c Release` |
| **Como executo?** | `dotnet run --project Vj_S0le_0/Vj_S0le_0.csproj -c Release` |
| **Qual versão .NET?** | Target atual .NET 9; suporte encerrado em 2026-11-10. Migrar para .NET 10 LTS antes do release. |
| **Qual GPU?** | NVIDIA com OpenGL 4.5+ (referência: GTX 1650) |
| **Qual SO?** | Windows 11+ |
| **Qual licença?** | GPL v3 |
| **Qual é a fase atual?** | Fase 1 — Motor Básico; Gate 1 aberto. Veja o estado no README e ROADMAP. |
| **Como reporto um bug?** | Adicione em [KNOWN_ISSUES.md](./KNOWN_ISSUES.md) com severidade |

---

**Pronto para começar?** Leia [AI_HANDOFF.md](./AI_HANDOFF.md) e inicie Phase 1! 🚀
