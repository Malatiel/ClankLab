[CmdletBinding()]
param(
    [string] $OutDir = (Join-Path $PSScriptRoot 'bin'),
    [string] $Scratch = [System.IO.Path]::GetTempPath(),
    [switch] $Test,
    [switch] $Preview,
    [string] $NamModelPath
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) { throw 'The Windows .NET Framework 4.x x64 compiler is required.' }
$OutDir = [IO.Path]::GetFullPath($OutDir)
$Scratch = [IO.Path]::GetFullPath($Scratch)
[void][IO.Directory]::CreateDirectory($OutDir)
[void][IO.Directory]::CreateDirectory($Scratch)
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
try {
    $env:TEMP = $Scratch
    $env:TMP = $Scratch
    $base = @('/nologo','/platform:x64','/optimize+','/unsafe','/codepage:65001','/warn:4','/warnaserror+',
        '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.dll','/r:System.Web.Extensions.dll')
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
    $sources += Join-Path $PSScriptRoot 'dsp\Steel.h'
    $sources += Join-Path $PSScriptRoot 'dsp\Voice.h'
    $exe = Join-Path $OutDir 'ClankLab.exe'
    $icon = Join-Path $Scratch 'ClankLab.ico'
    & (Join-Path $PSScriptRoot 'tools\Icon.ps1') -Destination $icon
    & $compiler @base '/target:winexe' "/win32icon:$icon" "/out:$exe" @sources
    if ($LASTEXITCODE -ne 0) { throw 'ClankLab compilation failed.' }
    Write-Output 'PASS  ClankLab.exe, Windows x64, warnings as errors'
    if ($Test -or $Preview -or $NamModelPath) {
        $testSources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
        $testSources += Join-Path $PSScriptRoot 'firmware\FixedVoice.h'
        $suite = Join-Path $Scratch 'ClankLab.Tests.exe'
        & $compiler @base '/target:exe' '/main:ClankLab.Suite' "/out:$suite" @sources @testSources
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        $testArgs = @($Scratch)
        if ($Preview) { $testArgs += '--preview' }
        if ($NamModelPath) { $testArgs += @('--nam-model', (Resolve-Path -LiteralPath $NamModelPath).Path) }
        & $suite @testArgs
        if ($LASTEXITCODE -ne 0) { throw 'ClankLab checks failed.' }
    }
}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
}
