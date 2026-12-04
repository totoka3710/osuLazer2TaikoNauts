@echo off
chcp 65001 >nul
dotnet publish BeatmapRespacer.csproj -c Release -o publish
if errorlevel 1 (
  echo ビルドに失敗しました。
  exit /b 1
)
echo 完了: publish\BeatmapRespacer.exe
