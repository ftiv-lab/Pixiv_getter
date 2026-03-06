@echo off
setlocal

echo === Pixiv Getter GUI - Publish ===
echo.

set "SCRIPT_DIR=%~dp0"
set "ROOT_DIR=%SCRIPT_DIR%.."
set "PROJECT=%SCRIPT_DIR%PixivGetterGui\PixivGetterGui.csproj"
set "TEST_PROJECT=%SCRIPT_DIR%PixivGetterGui.Tests\PixivGetterGui.Tests.csproj"
set "OUTPUT=%ROOT_DIR%\dist\PixivGetterGui"

pushd "%ROOT_DIR%"

echo [1/3] Running tests...
dotnet test "%TEST_PROJECT%" -c Release --verbosity minimal

if errorlevel 1 (
    echo.
    echo TESTS FAILED - publish aborted
    popd
    exit /b 1
)

echo.
echo [2/3] Building self-contained release...
dotnet publish "%PROJECT%" ^
    -c Release ^
    -r win-x64 ^
    --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:EnableCompressionInSingleFile=true ^
    -o "%OUTPUT%"

if errorlevel 1 (
    echo.
    echo BUILD FAILED
    popd
    exit /b 1
)

echo.
echo [3/3] Done!
echo   Output: %OUTPUT%
echo.
echo NOTE: Python venv is NOT included. Users need:
echo   1. Python 3.13 recommended (3.10+ supported)
echo   2. Run: python -m venv .venv
echo   3. Run: .venv\Scripts\pip install -e .
echo.

popd
endlocal
