<#
.SYNOPSIS
Prueft und rendert das Spiegelbrunnen-Modell nach Tools\PoVMirrorWell\model\preview\.

.DESCRIPTION
Kompiliert den Mesh-Baukasten des Recyclers (Tools\PoVRecycler\model\src: Geometry, PreviewKit, Surfaces, SurfacesV1,
MeshBuild, Checks, DesignKit) zusammen mit model\src\WellDesign.cs und WellPreview.cs (csc, .NET Framework 4, C# 5).
Ergebnis: Huellenpruefung, Unity-Meshdaten, Shader-Regel und Roentgen (W2_huellenpruefung.txt), Vergleich alt/neu und
grosse Ansichten. Exit 3 = Pruefung nicht bestanden. Keine fremden Grafiken, keine neue Software.

.EXAMPLE
.\Tools\PoVMirrorWell\model\Make-Previews.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$kit = Join-Path (Split-Path -Parent (Split-Path -Parent $here)) 'PoVRecycler\model\src'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4) nicht gefunden.' }
$obj = Join-Path $here 'obj'
$out = Join-Path $here 'preview'
New-Item -ItemType Directory -Force $obj, $out | Out-Null
$exe = Join-Path $obj 'Make-WellPreviews.exe'
$files = @('Geometry.cs', 'PreviewKit.cs', 'Surfaces.cs', 'SurfacesV1.cs', 'MeshBuild.cs', 'Checks.cs', 'DesignKit.cs' | ForEach-Object { Join-Path $kit $_ })
$files += (Join-Path $here 'src\WellDesign.cs'), (Join-Path $here 'src\WellPreview.cs')
foreach ($f in $files) { if (-not (Test-Path $f)) { throw "$f fehlt." } }
& $csc /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /warnaserror+ ("/out:" + $exe) /r:System.Drawing.dll /main:RecyclerModel.WellPreview @files
if ($LASTEXITCODE -ne 0) { throw 'Kompilieren fehlgeschlagen.' }
& $exe $out
if ($LASTEXITCODE -eq 3) { Write-Warning 'Pruefung NICHT bestanden (siehe W2_huellenpruefung.txt).' } elseif ($LASTEXITCODE -ne 0) { throw 'Rendern fehlgeschlagen.' }
Get-ChildItem $out -Filter '*.png' | ForEach-Object { '{0}  {1:N0} Byte' -f $_.Name, $_.Length }
