@echo off
SETLOCAL ENABLEDELAYEDEXPANSION

REM =========================================
REM DesktopBoard Build & Run Helper (Windows)
REM 더블클릭으로 빌드 → 실행 자동 진행
REM =========================================

SET SCRIPT_DIR=%~dp0
cd /d "%SCRIPT_DIR%"

SET CONFIG=Debug
SET SLN=DesktopBoard.sln
SET PROJECT=DesktopBoard.csproj
SET EXE_PATH=bin\%CONFIG%\net10.0-windows\DesktopBoard.exe

ECHO -----------------------------------------
ECHO [1] 기존 실행 프로세스 종료 (있다면)
ECHO -----------------------------------------
tasklist /FI "IMAGENAME eq DesktopBoard.exe" | find /I "DesktopBoard.exe" >nul
IF %ERRORLEVEL%==0 (
  ECHO 기존 DesktopBoard.exe 프로세스 종료 중...
  taskkill /F /IM DesktopBoard.exe >nul 2>&1
  timeout /t 1 >nul
) ELSE (
  ECHO 실행 중인 프로세스 없음
)

ECHO.
ECHO -----------------------------------------
ECHO [2] 빌드 시작 (%CONFIG%)
ECHO -----------------------------------------
dotnet build "%SLN%" -c %CONFIG%
IF %ERRORLEVEL% NEQ 0 (
  ECHO.
  ECHO !!! 빌드 실패 !!! 수정 후 다시 시도하세요.
  PAUSE
  EXIT /B 1
)

IF NOT EXIST "%EXE_PATH%" (
  ECHO 실행 파일을 찾을 수 없어 dotnet run 으로 실행합니다.
  GOTO RUN_WITH_DOTNET
)

ECHO.
ECHO -----------------------------------------
ECHO [3] 애플리케이션 실행 (직접 exe)
ECHO -----------------------------------------
START "DesktopBoard" "%EXE_PATH%"
GOTO END

:RUN_WITH_DOTNET
ECHO dotnet run --project %PROJECT%
dotnet run --project "%PROJECT%" -c %CONFIG%

:END
ECHO.
ECHO 완료. 창을 닫으셔도 됩니다.
PAUSE >nul
ENDLOCAL
