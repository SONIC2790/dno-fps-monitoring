param([string]$Inno="ISCC.exe")
$ErrorActionPreference="Stop"
Set-Location "$PSScriptRoot\.."
dotnet publish DNO.FPS.csproj -c Release -r win-x64 --self-contained true -o build/publish-1.0.10 -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=None
if ($LASTEXITCODE) {throw "dotnet publish failed"}
$dist="build/publish-1.0.10"
Copy-Item README.md,LICENSE.txt $dist -Force
New-Item -ItemType Directory -Force "$dist/licenses","releases/1.0.10/windows" | Out-Null
Copy-Item licenses/1.0.10/* "$dist/licenses" -Force
Copy-Item docs/QUICK-START-RU.txt $dist -Force
& $Inno installer/DNO.FPS.iss
if ($LASTEXITCODE) {throw "Inno Setup failed"}
Compress-Archive -Path "$dist/*" -DestinationPath releases/1.0.10/windows/DNO.FPS-1.0.10-Windows-x64.zip -Force
