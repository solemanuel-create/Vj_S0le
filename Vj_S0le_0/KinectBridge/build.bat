@echo off
REM Builds KinectBridge.exe. Requires MSVC + Kinect SDK v1.8.
set SDK=C:\Program Files\Microsoft SDKs\Kinect\v1.8
call "C:\Program Files\Microsoft Visual Studio\18\Insiders\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1
cl /nologo /EHsc /O2 /W4 /I"%SDK%\inc" main.cpp /link /LIBPATH:"%SDK%\lib\amd64" Kinect10.lib strmiids.lib dmoguids.lib uuid.lib ole32.lib oleaut32.lib /OUT:KinectBridge.exe
if errorlevel 1 exit /b 1
echo built KinectBridge.exe