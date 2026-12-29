@echo off
setlocal
rem Captures the LocumTenens platform-tour screenshots. Requires the API on
rem :6244 (dotnet run --project Nullref.LocumTenens.WebsiteApi) and the front
rem end on :5684 (npm run dev, or npm run dev:mock for the mock API instead).
set "SCRIPTDIR=%~dp0"
set "WORK=%TEMP%\lt-shots"
set "LT_OUT=%~dp0..\shots"

echo === LocumTenens - screenshot capture ===
echo.

if not exist "%WORK%\node_modules\playwright-core" (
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
copy /y "%SCRIPTDIR%capture.mjs" "%WORK%\capture.mjs" >nul
pushd "%WORK%"
node capture.mjs
set RC=%ERRORLEVEL%
popd

echo.
if %RC%==0 (echo CAPTURE OK) else (echo CAPTURE EXITED WITH %RC%)
echo Screenshots: %SCRIPTDIR%..\shots
goto :end

:installfailed
popd
echo npm install failed - check network/proxy.

:end
echo.
echo ===== FINISHED =====
