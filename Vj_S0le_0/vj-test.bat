@echo off
REM ============================================================
REM  Vj_S0le_0 - Test launcher
REM  Uso: duplo clique e escolha o cenario, ou rode direto:
REM    vj-test.bat audio     -> valida entrada de audio real
REM    vj-test.bat camera    -> valida webcam + piano (notas MIDI)
REM    vj-test.bat gen       -> generativo pre-colombiano audio-reativo
REM    vj-test.bat wall      -> console na tela 1 + saida tela 2
REM    vj-test.bat smoke     -> bateria de smokes automatizados
REM ============================================================
setlocal
set "EXE=%~dp0Vj_S0le_0\bin\Debug\net10.0-windows10.0.22621\Vj_S0le_0.exe"
if not exist "%EXE%" (
  echo ERRO: exe nao encontrado. Rode "dotnet build" antes.
  pause & exit /b 1
)

if /i "%~1"=="audio"   goto audio
if /i "%~1"=="camera"  goto camera
if /i "%~1"=="vital"   goto vital
if /i "%~1"=="ableton" goto ableton
if /i "%~1"=="gen"     goto gen
if /i "%~1"=="wall"    goto wall
if /i "%~1"=="smoke"   goto smoke
if /i "%~1"=="4k"      goto render4k
if /i "%~1"=="normal"  goto normal

:menu
echo.
echo   ============================================
echo    Vj_S0le_0 - cenarios de teste
echo   ============================================
echo    1) Normal            console windowed
echo    2) Audio real        entrada Studio 24c
echo    3) Camera + Piano    webcam + notas MIDI
echo    4) VITAL synth       notas -> LoopBe -> VITAL
echo    5) Ableton Live      notas -> LoopBe -> faixa MIDI do Live
echo    6) Generativo        pre-colombiano audio-reativo
echo    7) Wall 1x2          console tela1 + saida tela2
echo    8) Smokes            bateria automatica
echo    9) Simular 4K        render interno 2x (proxy p/ projetor)
echo    0) Sair
echo   ============================================
set /p C="Escolha: "
if "%C%"=="1" goto normal
if "%C%"=="2" goto audio
if "%C%"=="3" goto camera
if "%C%"=="4" goto vital
if "%C%"=="5" goto ableton
if "%C%"=="6" goto gen
if "%C%"=="7" goto wall
if "%C%"=="8" goto smoke
if "%C%"=="9" goto render4k
if "%C%"=="0" exit /b 0
goto menu

:normal
"%EXE%" --no-dialog
goto end

:audio
REM Ajuste o nome se seu dispositivo for outro: --list-audio lista todos
"%EXE%" --no-dialog --audio --audio-in "Studio 24c"
goto end

:camera
"%EXE%" --no-dialog --piano --midi-out "LoopBe Internal MIDI"
goto end

:vital
REM VITAL standalone ouvindo "LoopBe Internal MIDI" recebe as notas do piano.
REM Bônus: pads acendem | mova a mão na frente da EOS Webcam.
"%EXE%" --no-dialog --piano --midi-out "LoopBe Internal MIDI" --midi-in "LoopBe Internal MIDI"
goto end

:ableton
REM No Ableton: Preferences > Link, Tempo & MIDI > MIDI Ports,
REM habilite "LoopBe Internal MIDI" como INPUT TRACK e/ou CONTROLS.
REM Numa faixa MIDI, arme o monitor e o piano da EOS dispara as notas.
"%EXE%" --no-dialog --piano --midi-out "LoopBe Internal MIDI"
goto end

:gen
"%EXE%" --no-dialog --generative --audio --audio-in "Studio 24c"
REM troque o modo com a tecla G ou --generative=precolombian no arg acima
goto end

:wall
"%EXE%" --no-dialog --wall --wall-screens=0,1 --wall-console=0
goto end

:render4k
REM Render interno em 2x a resolucao da janela, apresentado downscaleado.
REM Simula saida 4K num monitor 1080p — use p/ medir FPS/carga da GPU
REM antes do projetor. Wall cells nao sao afetadas (nativas por tela).
"%EXE%" --no-dialog --render-scale=2
goto end

:smoke
echo Rodando smokes (pode levar ~1 min)...
"%EXE%" --smoke-seconds 8 --smoke-exit --no-dialog --smoke-media --smoke-webcam --smoke-audio --smoke-generative --smoke-wall --smoke-piano
echo.
echo Resultado no log: %~dp0Vj_S0le_0\bin\Debug\net10.0-windows10.0.22621\logs\
pause
goto end

:end
endlocal
