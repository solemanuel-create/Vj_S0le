# DEPENDENCIES.md

Registro de todas as dependências diretas e suas licenças.

## NuGet Packages

| Pacote | Versão | Licença | Propósito | Status |
|--------|--------|---------|----------|--------|
| **OpenTK.GLWpfControl** | 4.3.6 | MIT | Renderer OpenGL/WPF experimental | ✅ Incorporada |
| **SharpGL** | 3.1.1 | MIT | Renderização OpenGL em .NET | ✅ Incorporada |
| **SharpGL.WPF** | 3.1.1 | MIT | Integração SharpGL + WPF | ✅ Incorporada |

## Sistema Operacional & Runtime

| Componente | Versão | Licença | Notas |
|-----------|--------|---------|-------|
| **.NET** | 9.0 target | MIT | Fora de suporte desde 2026-11-10; migrar para .NET 10 LTS antes do release |
| **Windows** | 11+ | Proprietária | SO alvo |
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
   - Validar compatibilidade com o target atual `net9.0-windows10.0.22621`; planejar migração para .NET 10 LTS
   - Documentar breaking changes

3. **Deprecações**:
   - Comunicar com 2 fases de antecedência
   - Manter branch de compatibilidade se necessário

---

**Última atualização:** 2026-12-04
**Responsável:** @sole87
