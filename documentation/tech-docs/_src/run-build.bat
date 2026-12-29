@echo off
REM =====================================================================
REM  Rebuild the LocumTenens platform technical documentation.
REM
REM  Edit a page body in _src\parts\<slug>.html, then run this. Output is
REM  written to the parent folder (documentation\tech-docs\*.html).
REM
REM  Assets are NOT generated: assets\styles.css, assets\docs.js and the
REM  SVG diagrams under assets\diagrams\ are hand-authored source and are
REM  edited in place.
REM
REM    run-build.bat            rebuild + verify
REM    run-build.bat --check    verify only
REM    run-build.bat --stale    pages whose source files changed since BASELINE
REM    run-build.bat --notes    list the MAINT notes left in the parts
REM
REM  Exits non-zero if any page, link, anchor, image, diagram or line
REM  ending is wrong. See ..\AGENTS.md.
REM =====================================================================
setlocal

pushd "%~dp0"
python build.py %*
set RESULT=%ERRORLEVEL%
popd

if %RESULT% neq 0 (
  echo.
  echo *** DOCS BUILD FAILED - see the problems listed above ***
  exit /b %RESULT%
)

echo.
echo Open documentation\tech-docs\index.html
exit /b 0
