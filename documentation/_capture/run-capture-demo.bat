@echo off
setlocal
rem Captures the demo-video frames (1920x1080 @2x) into documentation\video\shots.
rem Requires the API on :6244 and the site on :5684, on a FRESHLY SEEDED database - the run
rem creates a posting, an application, an interview and an offer. Set LT_READONLY=1 first
rem to skip every step that writes.
set "SCRIPTDIR=%~dp0"
set "WORK=%TEMP%\lt-shots"
set "LT_OUT=%~dp0..\video\shots"

echo === LocumTenens - demo video capture ===
echo.

if not exist "%WORK%\node_modules\playwright-core\index.js" (
  if exist "%WORK%\node_modules\playwright-core" rmdir /s /q "%WORK%\node_modules\playwright-core"
  echo Installing playwright-core into %WORK% ...
  if not exist "%WORK%" mkdir "%WORK%"
  pushd "%WORK%"
  call npm init -y >nul 2>&1
  call npm install playwright-core@1.49.1 --no-audit --no-fund
  if errorlevel 1 goto :installfailed
  popd
) else (
  echo playwright-core already installed in %WORK%
)

echo.
echo Capturing...
copy /y "%SCRIPTDIR%capture-demo.mjs" "%WORK%\capture-demo.mjs" >nul
pushd "%WORK%"
node capture-demo.mjs
set RC=%ERRORLEVEL%
popd

echo.
if %RC%==0 (echo CAPTURE OK) else (echo CAPTURE EXITED WITH %RC% - read the FAILED and SKIPPED lines above)
echo Frames: %SCRIPTDIR%..\video\shots
goto :end

:installfailed
popd
echo npm install failed - check network/proxy.

:end
echo.
echo ===== FINISHED =====
