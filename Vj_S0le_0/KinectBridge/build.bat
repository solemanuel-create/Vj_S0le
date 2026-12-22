@echo off
REM Builds KinectBridge.exe. Requires MSVC + Kinect SDK v1.8.
set SDK=C:\Program Files\Microsoft SDKs\Kinect\v1.8
set VCVARS=
if exist "C:\Program Files\Microsoft Visual Studio\18\Insiders\VC\Auxiliary\Build\vcvars64.bat" set VCVARS=C:\Program Files\Microsoft Visual Studio\18\Insiders\VC\Auxiliary\Build\vcvars64.bat
if not defined VCVARS if exist "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat" set VCVARS=C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat
if not defined VCVARS if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" set VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat
if not defined VCVARS if exist "C:\Program Files\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" set VCVARS=C:\Program Files\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat
if not defined VCVARS (echo vcvars64.bat nao encontrado & exit /b 1)
call "%VCVARS%" >nul 2>&1
REM /utf-8 tells MSVC that the source is UTF-8, instead of letting it fall
REM back to the system code page (CP1252 here). Without it the em dashes in
REM the comments are decoded as three separate CP1252 characters instead of
REM U+2014, and any non-ASCII character outside CP1252 would raise C4819.
cl /nologo /EHsc /O2 /W4 /utf-8 /I"%SDK%\inc" main.cpp /link /LIBPATH:"%SDK%\lib\amd64" Kinect10.lib strmiids.lib dmoguids.lib uuid.lib ole32.lib oleaut32.lib /OUT:KinectBridge.exe
if errorlevel 1 exit /b 1
echo built KinectBridge.exe
