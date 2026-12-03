# CHANGELOG.md

Histórico de mudanças no formato Keep a Changelog.

## [0.0.1] — 2026-12-03

### Added (Fase 0 — Fundação)

- **Estrutura inicial do repositório**
  - README.md com visão geral e instruções de build
  - ARCHITECTURE.md com componentes e contratos de módulos
  - DECISIONS.md com ADRs 001–004 (stack, formato, arquitetura, licença)
  - DEPENDENCIES.md com registro de pacotes NuGet
  - ROADMAP.md com fases MVP (0–7) e Expansão (8–19)
  - KNOWN_ISSUES.md com problemas conhecidos e workarounds
  - COMPATIBILITY_MATRIX.md com requisitos de SO, GPU, drivers
  - CHANGELOG.md (este arquivo)
  - AI_HANDOFF.md para continuidade entre sessões

- **Stack técnico aprovado**
  - Linguagem: C#
  - Framework: .NET 9.0 LTS
  - UI: WPF (Windows Presentation Foundation)
  - Renderização: OpenGL via SharpGL v2.6.1
  - SO: Windows 11+
  - GPU Referência: NVIDIA GTX 1650 4GB
  - Licença: GPL v3

- **Configuração do projeto**
  - .csproj atualizado: net9.0-windows11.0, WPF habilitado
  - SharpGL + SharpGL.WPF adicionados como dependências
  - Removido Docker suporte (revisitar em Fase 14+)

### Changed

- .csproj: OutputType de Exe para WinExe (GUI)
- .csproj: TargetFramework de net11.0 (inválido) para net9.0-windows11.0
- .csproj: Adicionado UseWPF=true e WindowsDesktop SDK

### Removed

- Dockerfile (prematura; revisitar em Fase 14+ para instalações)
- Microsoft.VisualStudio.Azure.Containers.Tools.Targets

### Notes

**[ESCRITO]** Documentação completa criada, estrutura aprovada.  
**[NAO EXECUTADO]** Build ainda não testado em VS2026 (próxima: Fase 1).

---

## Versionamento

Semântico: **MAJOR.MINOR.PATCH**

- **MAJOR:** MVP completo ou breaking change (após Phase 7)
- **MINOR:** Fase completada (Phase 1 → 0.1.0, Phase 2 → 0.2.0, etc)
- **PATCH:** Bugfix, refactor, documentação sem nova feature

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87
