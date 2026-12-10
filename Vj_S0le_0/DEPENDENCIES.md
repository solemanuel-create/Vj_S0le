# DEPENDENCIES.md

Registro de todas as dependências diretas e suas licenças.

## NuGet Packages

| Pacote | Versão | Licença | Propósito | Status |
|--------|--------|---------|----------|--------|
| **SharpGL** | 3.1.1 | MIT | Renderização OpenGL em .NET | ✅ Incorporada |
| **SharpGL.WPF** | 3.1.1 | MIT | Integração SharpGL + WPF | ✅ Incorporada |
| **System.Drawing.Common** | 9.0.23 | MIT | Transitiva (via SharpGL.SceneGraph) — pinada para limpar o CVE-2021-24112 | ✅ Incorporada |

> **Nota sobre System.Drawing.Common:** `SharpGL.SceneGraph` exige exatamente
> 4.7.0, que carrega [CVE-2021-24112](https://github.com/advisories/GHSA-rxg9-xrhp-64gj)
> (Critical, RCE ao parsear arquivos gráficos). O pin em 9.0.23 é
> *higiene de dependência*: o DLL que realmente vai para o artefato vem do
> runtime pack WindowsDesktop (9.0.2326.52207, versão corrigida) — o 4.7.0 do
> NuGet nunca foi embarcado, e o CVE só se manifesta em macOS/Linux
> (`libgdiplus`). O app não usa GDI+ e nem referencia `SharpGL.SceneGraph`
> (só `SharpGL` + `SharpGL.WPF`); usa apenas `System.Drawing.Point/Rectangle`,
> que vivem em `System.Drawing.Primitives` (in-box). Ver o ADR em
> `DECISIONS.md` e a pesquisa em `REFERENCES.md` (Adendo 7).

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
| **xUnit** | 2.9.2 | Testes unitários (44 testes) |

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

**Última atualização:** 2026-12-10  
**Responsável:** @sole87
