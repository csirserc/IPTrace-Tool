# IPtrace portable build - produces publish\IPtrace and IPtrace-v2.1.0-win-x64-portable.zip
# NOTE: VS MSBuild must be used (not `dotnet publish`, which lacks the PRI/Appx tasks).
$ErrorActionPreference = "Stop"
$root   = Split-Path -Parent $MyInvocation.MyCommand.Path
$msbuild = "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe"
$pubDir  = Join-Path $root "publish\IPtrace"

& $msbuild (Join-Path $root "IPtrace.WinUI3.csproj") -t:Publish -p:Configuration=Release `
    -p:Platform=x64 -p:RuntimeIdentifier=win-x64 -p:SelfContained=true `
    "-p:PublishDir=$pubDir\" -v:m -nologo
if ($LASTEXITCODE -ne 0) { throw "Publish failed" }

# The Publish target does not copy the compiled XAML + app PRI; take them from the build output.
# Copy ALL .xbf files (every page) plus the app PRI, otherwise the app crashes at startup.
$binDir = Join-Path $root "bin\x64\Release\net8.0-windows10.0.19041.0\win-x64"
Copy-Item (Join-Path $binDir "*.xbf") $pubDir -Force
Copy-Item (Join-Path $binDir "IPtrace.WinUI3.pri") $pubDir -Force

$zip = Join-Path $root "IPtrace-v2.1.0-win-x64-portable.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $pubDir -DestinationPath $zip -CompressionLevel Optimal
Write-Output "Portable package: $zip"
