#Requires -Version 5.1
<#
    《深空当铺：可能是群友》离线完整度与不变量回归（不引用宿主、不启动游戏）。
    退出码：0 全过 / 1 有失败 / 3 CacheDir 不可写 / 4 编译失败
#>
[CmdletBinding()]
param(
    [string]$CacheDir = '',
    [string]$SdkRoot = 'C:\Program Files\dotnet\sdk',
    [string]$RefPackRoot = 'C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref'
)
$ErrorActionPreference = 'Stop'

$here = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$project = Split-Path -Parent (Split-Path -Parent $here)
$src = Join-Path $project 'src'
$charFile = Join-Path $src 'FreyaCharacter.cs'
if (!(Test-Path -LiteralPath $charFile)) { throw "source not found: $charFile" }
$animAtlasFile = Join-Path $src 'DspPortraitAnimAtlas.cs'
if (!(Test-Path -LiteralPath $animAtlasFile)) { throw "source not found: $animAtlasFile" }

if ([string]::IsNullOrWhiteSpace($CacheDir)) {
    $CacheDir = Join-Path (Join-Path $project 'build\regression') 'freya-integrity'
}
try { [void](New-Item -ItemType Directory -Force -Path $CacheDir) }
catch { Write-Host "CacheDir not writable: $CacheDir"; exit 3 }

$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$sdk = Get-ChildItem -LiteralPath $SdkRoot -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Roslyn\bincore\csc.dll')) } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) { throw "Roslyn not found under $SdkRoot" }
$csc = Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'

$refPack = Get-ChildItem -LiteralPath $RefPackRoot -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$refPack) { throw "No local .NET reference pack under $RefPackRoot" }
$netRefs = Get-ChildItem -LiteralPath (Join-Path $refPack.FullName 'ref\net10.0') -Filter '*.dll' |
    ForEach-Object { '/reference:' + $_.FullName }

$outDll = Join-Path $CacheDir 'FreyaIntegrityTests.dll'
$cfg = Join-Path $CacheDir 'FreyaIntegrityTests.runtimeconfig.json'
[System.IO.File]::WriteAllText($cfg, '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}', (New-Object System.Text.UTF8Encoding($false)))

$sources = @($charFile, $animAtlasFile, (Join-Path $here 'Program.cs'))
$argv = @($csc, '/nologo', '/target:exe', '/nostdlib+', '/langversion:9.0', '/optimize+',
          '/nowarn:1701,1702,1591,0169', ('/out:' + $outDll), '/main:Entry') + $netRefs + $sources
$compile = & $dotnet @argv 2>&1
foreach ($line in $compile) { Write-Host ([string]$line) }
if ($LASTEXITCODE -ne 0) { Write-Host 'overall: FAIL (compile)'; exit 4 }

$run = & $dotnet exec --runtimeconfig $cfg $outDll $project 2>&1
foreach ($line in $run) { Write-Host ([string]$line) }
$code = $LASTEXITCODE
if ($code -eq 0) { Write-Host 'overall: PASS' } else { Write-Host 'overall: FAIL' }
exit $code
