# Vj_S0le_0

**Plataforma audiovisual modular profissional para VJ, videoarte, videodança, performance, instalações interativas, iluminação cênica, Video Mapping e cinema ao vivo.**

Linguagem artística própria. Instrumento estável e confiável para apresentações profissionais.

## Visão Geral

Vj_S0le_0 é uma plataforma audiovisual construída em C# / .NET 9.0, WPF e OpenGL (SharpGL), destinada a artistas, performers, técnicos de iluminação e estúdios de criação de conteúdo audiovisual.

**Prioridades:**
1. Estabilidade e preservação de dados
2. Controle artístico do usuário
3. Modularidade e isolamento de falhas
4. Extensibilidade
5. Longevidade, portabilidade e dependências auditáveis
6. Inovação

## Especificações

| Aspecto | Valor |
|--------|-------|
| **Linguagem** | C# |
| **Framework** | .NET 9.0 LTS |
| **UI** | WPF (Windows Presentation Foundation) |
| **Renderização** | OpenGL via SharpGL |
| **SO** | Windows 11+ (10.0.22621+) |
| **GPU Referência** | NVIDIA GTX 1650 4GB |
| **Licença** | GPL v3 |
| **Formato Projeto** | JSON + versionamento semântico |

## Instalação & Compilação

### Pré-requisitos

- **Windows 11+**
- **Visual Studio 2026** (Community, Professional ou Enterprise)
- **.NET 9.0 SDK** (ou superior)
- **GPU NVIDIA com suporte a OpenGL 4.5+** (testado em GTX 1650)

### Clone & Build

```bash
git clone https://github.com/sole87/Vj_S0le_0.git
cd Vj_S0le_0
dotnet restore
dotnet build -c Release
```

### Executar

```bash
dotnet run --project Vj_S0le_0/Vj_S0le_0.csproj -c Release
```

### Testes

```bash
dotnet test Vj_S0le_0.Tests/Vj_S0le_0.Tests.csproj -c Release
```

## Documentação

- **[ARCHITECTURE.md](./ARCHITECTURE.md)** — Componentes, módulos e contratos
- **[DECISIONS.md](./DECISIONS.md)** — Arquitetura Decision Records (ADRs)
- **[DEPENDENCIES.md](./DEPENDENCIES.md)** — Bibliotecas, versões e licenças
- **[ROADMAP.md](./ROADMAP.md)** — Fases, estado e backlog
- **[KNOWN_ISSUES.md](./KNOWN_ISSUES.md)** — Problemas conhecidos e alternativas
- **[COMPATIBILITY_MATRIX.md](./COMPATIBILITY_MATRIX.md)** — SO, GPU, drivers
- **[AI_HANDOFF.md](./AI_HANDOFF.md)** — Continuidade entre sessões de desenvolvimento

## Status do Projeto

**Fase Atual:** 0 — Fundação  
**MVP Target:** Fases 0–7  
**Estado:** 🔨 Em desenvolvimento

Veja [ROADMAP.md](./ROADMAP.md) para o plano completo.

## Contribuindo

Este projeto segue o manifesto [PROMPT_MESTRE_AUDIOVISUAL_V4.txt](./PROMPT_MESTRE_AUDIOVISUAL_V4.txt) para qualidade, verificabilidade e estabilidade.

Antes de contribuir, leia:
- [DECISIONS.md](./DECISIONS.md) para decisões arquiteturais aprovadas
- [KNOWN_ISSUES.md](./KNOWN_ISSUES.md) para problemas e limitações conhecidas
- [AI_HANDOFF.md](./AI_HANDOFF.md) para estado atual

## Licença

**GPL v3** — Veja [LICENSE](./LICENSE) para detalhes.

## Contato & Suporte

Para dúvidas, issues ou sugestões, abra uma issue no repositório.

---

**Última atualização:** 2026-12-03  
**Mantido por:** @sole87
