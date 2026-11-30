@echo off
REM Needs the .NET 8 SDK. Output: publish\ScreenShotsSorter.exe (small; users need the .NET 8 Desktop Runtime)
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
pause
