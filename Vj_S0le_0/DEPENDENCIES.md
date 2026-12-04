# DEPENDENCIES.md

Registro de todas as dependências diretas e suas licenças.

## NuGet Packages

| Pacote | Versão | Licença | Propósito | Status |
|--------|--------|---------|----------|--------|
| **SharpGL** | 2.6.1 | MIT | Renderização OpenGL em .NET | ✅ Incorporada |
| **SharpGL.WPF** | 2.6.1 | MIT | Integração SharpGL + WPF | ✅ Incorporada |

## Sistema Operacional & Runtime

| Componente | Versão | Licença | Notas |
|-----------|--------|---------|-------|
| **.NET** | 9.0 LTS | MIT | Runtime e SDKs |
| **Windows** | 11+ | Proprietária | SO alvo |
| **winmm.dll** | API do SO | Proprietária (Windows) | MIDI in/out (Fase 7) e captura waveIn (Fase 9), via P/Invoke |
| **Visual Studio** | 2026 | Proprietária | IDE desenvolvimento |

## Dependências de Desenvolvimento

| Tool | Versão | Propósito |
|------|--------|----------|
| **dotnet CLI** | 9.0+ | Build e test runner |
| **xUnit** | *pending* | Testes unitários (Phase 1) |

## Verificabilidade

[✅ EXECUTADO] Stack confirmado em Visual Studio 2026.  
[⚪ NAO VERIFICADO] Compatibilidade com drivers NVIDIA antigos (< 2020).

## Gerenciamento de Dependências

1. **Novas dependências** exigem:
   - Verificação de licença (compatível com GPL v3)
   - Teste em máquina de referência (GTX 1650)
   - Registro em DEPENDENCIES.md
   - ADR se impacto > arquitetura

2. **Atualizações de versão**:
   - Testar em CI
   - Validar compatibilidade com .NET 9.0
   - Documentar breaking changes

3. **Deprecações**:
   - Comunicar com 2 fases de antecedência
   - Manter branch de compatibilidade se necessário

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87
