@echo off
setlocal
chcp 65001 >nul
set "PYTHONUTF8=1"
pushd "%~dp0" || exit /b 1
where py >nul 2>nul
if errorlevel 1 goto python
py -3 -B pack.py
goto done
:python
python -B pack.py
:done
set "packResult=%errorlevel%"
if "%packResult%"=="0" echo 贴图已合成。项目内使用时，请在 tModLoader 重新构建并加载 Luxcinder。
if not "%packResult%"=="0" echo 合成失败，请查看上方的文件名或错误信息。
popd
pause
exit /b %packResult%
