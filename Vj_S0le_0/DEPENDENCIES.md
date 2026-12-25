# DEPENDENCIES.md

Inventário das dependências declaradas diretamente pelos projetos e da stack de execução.

## Aplicação — NuGet

| Pacote | Versão | Licença | Uso |
|---|---:|---|---|
| `NAudio` | 3.4.0 | MIT | Áudio, playback, WASAPI e WinMM |
| `NAudio.Asio` | 3.4.0 | MIT | Adapter ASIO opcional |
| `SharpGL` | 3.1.1 | MIT | API OpenGL |
| `SharpGL.WPF` | 3.1.1 | MIT | Contexto OpenGL no WPF |
| `System.IO.Ports` | 10.0.16 | MIT | Portas seriais para DMX/iluminação |

`System.Drawing.Common` não é uma referência explícita: o Windows Desktop fornece a assembly, e o código usa `System.Drawing.Point/Rectangle` de `System.Drawing.Primitives`. Remover o pin explícito eliminou o aviso NU1510; o scanner NuGet não reporta pacote vulnerável no grafo restaurado.

## Testes — NuGet

| Pacote | Versão | Licença | Uso |
|---|---:|---|---|
| `Microsoft.NET.Test.Sdk` | 18.13.0 | MIT | Integração com `dotnet test`/VSTest |
| `xunit` | 2.9.3 | Apache-2.0 | Framework dos 418 testes |
| `xunit.runner.visualstudio` | 4.0.2 | Apache-2.0 | Adapter VSTest para xUnit v2 |

## Runtime e ferramentas

| Componente | Requisito/versão | Notas |
|---|---|---|
| .NET | 10.0 LTS, patch 10.0.16 testado | Suporte ativo até novembro de 2028 |
| Windows | Windows 11, build 22621+ | WPF/WinForms e APIs multimídia nativas |
| .NET SDK | 10.0+ | SDK 11.0.101 também compila o TFM net10.0 |
| `winmm.dll` | API do Windows | MIDI e captura waveIn via P/Invoke |
| Kinect SDK | 1.8, opcional | Isolado no `KinectBridge.exe`; não referenciado pelo app .NET |

## Avaliação

- Nenhum pacote vulnerável foi reportado por `dotnet list package --vulnerable --include-transitive` nas fontes NuGet configuradas.
- SharpGL 3.1.1 segue como última versão publicada no NuGet (2020); está em observação por idade, mas mantido porque não há atualização compatível ou substituição validada no renderer ao vivo.
- NAudio foi atualizado de 3.3.0 para 3.4.0, que corrige sincronização de descarte no WASAPI e corrida de parada/limpeza em WaveOut.
- Todas as atualizações devem passar por build, testes Release e smoke de áudio/GL/MIDI antes da publicação.

**Última atualização:** 2026-12-25
