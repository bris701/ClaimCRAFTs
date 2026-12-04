$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'ClaimCRAFTs\ClaimCRAFTs.csproj'
$output = Join-Path $PSScriptRoot 'publish\win-x64'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 10 SDK is required. Install from https://dotnet.microsoft.com/download/dotnet/10.0.'
}
$versionText = (& dotnet --version).Trim()
if ([int]($versionText.Split('.')[0]) -lt 10) { throw ".NET 10 SDK or later required, found $versionText." }
Write-Host "Building ClaimCRAFTs v0.4.1 for Windows x64 ($versionText)..." -ForegroundColor Cyan
if (Test-Path $output) { Remove-Item $output -Recurse -Force }
& dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --output $output `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
$exe = Join-Path $output 'ClaimCRAFTs.exe'
if (-not (Test-Path $exe)) { throw 'Build finished without a ClaimCRAFTs.exe.' }
# Verify the published PE contains at least one extractable icon group.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ClaimIconCheck {
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    public static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, uint count);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
}
'@
$large = [IntPtr[]]::new(1); $small = [IntPtr[]]::new(1)
try {
    $count = [ClaimIconCheck]::ExtractIconEx($exe, 0, $large, $small, 1)
    if ($count -ne 1 -or $large[0] -eq [IntPtr]::Zero -or $small[0] -eq [IntPtr]::Zero) {
        throw 'Published executable does not contain usable large and small icons.'
    }
} finally {
    if ($large[0] -ne [IntPtr]::Zero) { [void][ClaimIconCheck]::DestroyIcon($large[0]) }
    if ($small[0] -ne [IntPtr]::Zero) { [void][ClaimIconCheck]::DestroyIcon($small[0]) }
}
Write-Host "Build complete: $exe" -ForegroundColor Green
