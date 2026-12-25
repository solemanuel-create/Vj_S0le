# Vj_S0le_0 — O que aprendi construindo um VJ do zero (e o que isso muda pra você)

> Um texto pra compartilhar em fóruns de VJ, comunidades de creative coding e Patreon.
> Escrito em linguagem direta, sem juridiquês — conta o que é, o que a gente descobriu e o que ainda falta.

---

## O que é isso?

O **Vj_S0le_0** é um software de VJ (visual jockey) que eu mesmo venho construindo aos poucos. Não é um projeto com prazo, time ou investidor — é uma jornada de aprendizado aplicada: cada fase do software nasceu de uma pergunta tipo *"como o Resolume faz isso?"* ou *"será que eu consigo fazer um piano tocar sozinho pela webcam?"*.

A proposta é simples: uma plataforma modular em C#/.NET/WPF/OpenGL onde cada "bloco" — cenas, MIDI, áudio reativo, shaders, mapeamento de projeção, piano pela câmera — é independente e pode ser ligado ou desligado. Tudo persiste num projeto JSON versionado.

## O que já funciona (e foi testado de verdade)

- **Cenas e transições**: camadas de mídia com crossfade suave entre cenas.
- **MIDI**: controladores reais (testei com um Akai APC40) controlam troca de cena e opacidade de camada, com "learn" — você mexe no controle e o app aprende o que ele faz.
- **Piano pela webcam**: um algoritmo de *frame differencing* transforma o movimento das suas mãos em notas MIDI. Roda a 15 Hz, com escalas configuráveis.
- **Áudio reativo**: análise de FFT em tempo real gera bandas (grave/médio/agudo), detecção de batidas (*onsets*) e BPM estimado.
- **Shaders GLSL/ISF**: biblioteca de fragment shaders com hot reload — você salva o arquivo e a imagem muda na hora, sem reiniciar.
- **Arte generativa**: quatro modos próprios (ruído, geometria procedural, partículas, feedback) que rodam direto na GPU e respondem ao áudio.
- **Video mapping**: você desenha quatro cantos na tela e a imagem se "cola" na superfície, com homografia de verdade.

Tudo isso passa por **smokes automatizados**: comandos que abrem o app, exercitam cada módulo e medem FPS. Não é teste unitário de fachada — é o app inteiro rodando.

## O que aprendi no caminho (as descobertas honestas)

### 1. O gargalo quase nunca é onde você acha

A gente passou semanas achando que "vídeo 1080p não roda liso" era problema de decode. Medindo de verdade: o decode já era rápido (~2-3ms). O vilão era a **conversão de cor YUV→RGB em CPU**. Quando movemos essa conversão pra uma shader GLSL, o mesmo vídeo saltou de ~38 FPS pra ~91 FPS. Lição: **meça antes de otimizar**.

### 2. "Feedback" é o segredo dos visuais que prendem o olhar

Os visuais generativos mais hipnóticos (tipo os do festival) quase sempre usam um truque: a frame atual é desenhada **em cima da frame anterior**, com um pouco de "esquecimento". É por isso que o modo `feedback` do projeto usa duas texturas (ping-pong) na GPU — cada frame guarda uma memória do anterior. Barato de implementar, efeito enorme.

### 3. Referências certas valem mais que frameworks prontos

Em vez de copiar TouchDesigner ou Resolume, estudamos projetos open source menores e mais didáticos — pipelines de rotoscopia com multi-pass, engines VJ em Rust, sketches em openFrameworks. A regra foi: **pegar a ideia, não a dependência**. O projeto continua 100% .NET, sem precisar de runtime externo.

### 4. O piano pela webcam é um truque de visão computacional clássico

Não tem IA, não tem modelo treinado. É: reduzir a imagem pra 160×120, converter pra cinza, comparar com o frame anterior (*frame differencing*) e acumular movimento por célula de uma grade. O que se moveu vira nota MIDI. O nome disso é *computer vision clássica* — e funciona surpreendentemente bem.

### 5. Documentar decisões > documentar código

O projeto tem arquivos tipo `DECISIONS.md` (ADRs), `ROADMAP.md`, `AI_HANDOFF.md` e `CHANGELOG.md`. Quando algo deu errado — ou deu muito certo — a gente escreveu o porquê. Isso permitiu retomar o trabalho depois de semanas sem contexto, e é o que torna o projeto compartilhável.

## O que falta (sendo honesto)

- **Validação física**: projetor, segunda tela real, sintetizador/DAW e entrada de áudio de verdade ainda são "gates" pendentes. Os smokes são locais.
- **Empacotamento**: ainda não existe instalador; hoje roda via `dotnet run`/`dotnet <dll>`.
- **Testes unitários**: os smokes são de integração; falta uma suíte `dotnet test` para a lógica pura (JSON, homografia, parsing de shader).
- **Dívida técnica conhecida**: a janela principal concentra muita lógica (smokes, atalhos, HUD); vale um refactor gradual.

## Por que compartilhar?

Porque VJ software aberto é raro — a maioria dos projetos bons está fechada ou abandonada. Este repositório documenta não só o código, mas **o processo**: o que foi medido, o que foi descartado, o que ainda falta. Se você faz live visual, toca instrumento com câmera, ou só tem curiosidade sobre como um "software de VJ" nasce do zero, os docs (`README.md`, `ROADMAP.md`, `ARCHITECTURE.md`, `REFERENCES.md`) foram escritos pra ser lidos por humanos.

---

**Links**
- Repositório: https://github.com/solemanuel-create/Vj_S0le_0
- Roadmap e decisões: `ROADMAP.md`, `DECISIONS.md`, `AI_HANDOFF.md`
- Referências de comunidades e projetos similares: `REFERENCES.md`

*Feito com C#, .NET 10 LTS, WPF, OpenGL e muita paciência.*
