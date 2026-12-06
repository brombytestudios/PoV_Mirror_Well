<#
.SYNOPSIS
Zeichnet eine Skizze des Brunnenfensters 1.1.0 (SeneaL-Stil) nach Tools\PoVMirrorWell\model\preview\W3_fenster-*.png.

.DESCRIPTION
Nur Vorschau ohne Spiel: model\src\WindowSketch.cs (csc, .NET Framework 4, System.Drawing). Anordnung wie WellWindow.cs,
Farben und Formen nach SeneaL UI 1.2.10; Schriften und Symbole sind Ersatz. Keine fremden Grafiken, keine neue Software.

.EXAMPLE
.\Tools\PoVMirrorWell\model\Make-WindowSketch.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4) nicht gefunden.' }
$obj = Join-Path $here 'obj'
$out = Join-Path $here 'preview'
New-Item -ItemType Directory -Force $obj, $out | Out-Null
$exe = Join-Path $obj 'Make-WindowSketch.exe'
& $csc /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /warnaserror+ ("/out:" + $exe) /r:System.Drawing.dll (Join-Path $here 'src\WindowSketch.cs')
if ($LASTEXITCODE -ne 0) { throw 'Kompilieren fehlgeschlagen.' }
& $exe $out
if ($LASTEXITCODE -ne 0) { throw 'Zeichnen fehlgeschlagen.' }
