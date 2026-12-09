@echo off
chcp 65001 > nul
echo [HJ 뷰어] 로컬 테스트용 Release 빌드 중...
dotnet publish HJViewer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o ".\publish"
if %errorlevel% neq 0 (
    echo 빌드에 실패했습니다.
    pause
    exit /b 1
)
echo 빌드 완료! .\publish\HJViewer.exe
explorer ".\publish"
pause
