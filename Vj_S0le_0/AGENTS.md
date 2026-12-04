# Regras do projeto

## Pesquisa obrigatória ao encontrar problemas

Sempre que surgir um bug, crash, comportamento inesperado ou decisão de design
não trivial, pesquisar referências ANTES de implementar:

1. Web geral e documentação oficial (Microsoft Learn, docs de drivers/APIs).
2. GitHub — issues e código de projetos similares (VJ software, OpenGL/GLSL,
   Media Foundation, WPF).
3. Comunidades VJ (Resolume forum, VDJS, MIT/AV communities).
4. Comunidades de desenvolvedores visuais (ShaderToy, ISF, TouchDesigner,
   openFrameworks, Cinder).

Aplicar somente o que for coerente com a arquitetura existente; registrar as
referências usadas em `REFERENCES.md` e decisões em `DECISIONS.md`/`ROADMAP.md`.

## Verificação

- Build: `dotnet build Vj_S0le_0/Vj_S0le_0.csproj -c Debug`
- Smokes: `Vj_S0le_0.exe --smoke-<nome> --smoke-seconds N --smoke-exit`
  (ver `MainWindow.xaml.cs` ParseArgs para a lista completa)
- Nunca commitar com `TEMP-DEBUG` ou flags de debug temporárias no código.

## Princípio de produto

Sempre priorizar o propósito do software antes da aparência: a interface deve servir a função (performance ao vivo, legibilidade sob pressão, coerência com os módulos) e ser adaptável — evolução visual nunca pode bloquear o roteiro funcional.
