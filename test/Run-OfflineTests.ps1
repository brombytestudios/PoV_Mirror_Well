<#
.SYNOPSIS
Baut und startet die Offline-Tests von PoV Mirror Well (ohne Unity, ohne Server), gegen echtes PoV 6.0.16 aus server\.

.DESCRIPTION
- VariantTest   (Variants.cs, Signs.cs): Wuerfelregeln, Speicherformat, Vorzeichen.
- TextMapTest   (PoV.cs, Signs.cs): Zeilentexte und Skalieren gegen PoVs Api.Items.Affixes (880 Ringe).
- EnvelopeTest  (nur Reflection): pt.gear-Umschlaege einer Charakter-Kopie dekodieren, skalieren, wieder kodieren.
- RingRulesTest (PoV.cs, ab 1.2.0): Brunnen ohne Divine Orb gegen PoV Divine Orb (Schluessel, Referenzen,
  Ring-/Rare-Regeln, Sperre).
Alles im Temp-Ordner (Standard: $env:TEMP\povmirrorwell-tests). Valheims assembly_valheim wird dort ueber
Patch-ManagedForTests.ps1 kopiert und angepasst; Server, dist und Charakterdateien bleiben unberuehrt (die .fch wird
nur kopiert und gelesen).

.EXAMPLE
.\Tools\PoVMirrorWell\test\Run-OfflineTests.ps1
.\Tools\PoVMirrorWell\test\Run-OfflineTests.ps1 -Well $env:TEMP\mw-check\PoVMirrorWell.dll   # Probebau pruefen
# PoV 7.1.2 (05.12.2026): -Src src-pov712 -PoV <PoV-7.1.2-DLL> -Managed <server-pov712\...\Managed> -Well/-Orb aus dist-pov712
#>
[CmdletBinding()]
param(
    [string]$Well = '',
    [string]$Orb = '',
    [string]$Fch = '',
    [string]$Work = (Join-Path $env:TEMP 'povmirrorwell-tests'),
    [string]$Src = 'src',
    [string]$PoV = '',
    [string]$Managed = ''
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$mw = Split-Path -Parent $here
$root = Split-Path -Parent (Split-Path -Parent $mw)
if (-not $Well) { $Well = Join-Path $mw 'dist\Senfdeckel-PoVMirrorWell\PoVMirrorWell.dll' }
if (-not $Orb) { $Orb = Join-Path $root 'Tools\PoVDivineOrb\dist\Senfdeckel-PoVDivineOrb\PoVDivineOrb.dll' }
if (-not $Fch) { $Fch = Join-Path $root 'backups\locallow-vor-testclient-pov7-20261204\characters_local\senfdeckel_backup_auto-20261203-022511.fch' }

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$mods = Get-Content (Join-Path $root 'Tools\mods.json') -Raw | ConvertFrom-Json
$bep = $mods.packages | Where-Object { $_.kind -eq 'bepinex' } | Select-Object -First 1
$core = Join-Path $root ("downloads\{0}-{1}-{2}\extracted\BepInExPack_Valheim\BepInEx\core" -f $bep.namespace, $bep.name, $bep.version)
$managed = if ($Managed) { $Managed } else { Join-Path $root 'server\valheim_server_Data\Managed' }
$pov = if ($PoV) { $PoV } else { Join-Path $root 'server\BepInEx\plugins\treextr-PathOfValheiman\PathOfValheiman\PathOfValheiman.dll' }
$jotunnDir = Join-Path $root 'server\BepInEx\plugins\ValheimModding-Jotunn'
$senealDir = Join-Path $root 'server\BepInEx\plugins\seneaL-SeneaL_API\SeneaL-API'
foreach ($p in $csc, $core, $managed, $pov, $Well, $Orb, $Fch) { if (-not (Test-Path $p)) { throw "$p fehlt." } }

New-Item -ItemType Directory -Force $Work | Out-Null
$patched = Join-Path $Work 'managed-patched'
if (-not (Test-Path (Join-Path $patched 'assembly_valheim.dll'))) {
    & (Join-Path $here 'Patch-ManagedForTests.ps1') -Src (Join-Path $managed 'assembly_valheim.dll') -OutDir $patched | Select-Object -Last 1
}
# RingRulesTest: PoV vergleicht m_dropPrefab ueber UnityEngine.Object; dessen statischer Konstruktor ruft Unity-Nativcode
# (offline SecurityException "ECall"). Kopie von UnityEngine.CoreModule mit leerem Object-Konstruktor, nur im Temp-Ordner;
# fuer null-Verweise rechnen die Vergleichsoperatoren dann rein in .NET.
$coreModule = Join-Path $patched 'UnityEngine.CoreModule.dll'
if (-not (Test-Path $coreModule)) {
    Add-Type -Path (Join-Path $root 'server\BepInEx\core\Mono.Cecil.dll')
    $res = New-Object Mono.Cecil.DefaultAssemblyResolver
    $res.AddSearchDirectory($managed)
    $rp = New-Object Mono.Cecil.ReaderParameters
    $rp.AssemblyResolver = $res
    $ue = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'UnityEngine.CoreModule.dll'), $rp)
    $cc = $ue.MainModule.GetType('UnityEngine.Object').Methods | Where-Object { $_.Name -eq '.cctor' }
    if ($cc) {
        $cc.Body.Instructions.Clear(); $cc.Body.ExceptionHandlers.Clear(); $cc.Body.Variables.Clear()
        $cc.Body.GetILProcessor().Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
    }
    $ue.Write($coreModule)
    $ue.Dispose()
}
$fchCopy = Join-Path $Work 'probe.fch'
Copy-Item $Fch $fchCopy -Force

$src = Join-Path $mw $Src
$refs = @("/r:$patched\assembly_valheim.dll", "/r:$managed\UnityEngine.CoreModule.dll", "/r:$managed\netstandard.dll", "/r:$core\0Harmony.dll")
$tests = @(
    @{ Name = 'VariantTest';   Files = @("$here\VariantTest.cs", "$src\Variants.cs", "$src\Signs.cs"); Refs = @(); Args = @() },
    @{ Name = 'TextMapTest';   Files = @("$here\TextMapTest.cs", "$src\PoV.cs", "$src\Signs.cs"); Refs = $refs; Args = @($pov, $managed, $patched, $core, (Join-Path $Work 'TextMapTest.out.txt')) },
    @{ Name = 'EnvelopeTest';  Files = @("$here\EnvelopeTest.cs"); Refs = @(); Args = @($pov, $managed, $fchCopy) },
    @{ Name = 'RingRulesTest'; Files = @("$here\RingRulesTest.cs", "$src\PoV.cs"); Refs = ($refs + "/r:$core\BepInEx.dll"); Args = @($pov, $managed, $patched, "$core;$jotunnDir;$senealDir", $Orb, $Well) }
)
$results = @()
foreach ($t in $tests) {
    $exe = Join-Path $Work ($t.Name + '.exe')
    $outText = & $csc /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 ("/out:" + $exe) @($t.Refs) @($t.Files) 2>&1
    if ($LASTEXITCODE -ne 0) { $outText | ForEach-Object { Write-Host $_ }; $results += [pscustomobject]@{ Test = $t.Name; Ergebnis = 'BAU FEHLGESCHLAGEN' }; continue }
    $log = Join-Path $Work ($t.Name + '.log')
    # PowerShell 5.1 macht aus stderr-Zeilen nativer Programme Fehler; hier zaehlt nur der Exit-Code.
    $ErrorActionPreference = 'Continue'
    & $exe @($t.Args) *> $log
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    Write-Host "===== $($t.Name) (Exit $code)"
    Get-Content $log -Tail 40 | ForEach-Object { Write-Host $_ }
    $results += [pscustomobject]@{ Test = $t.Name; Ergebnis = $(if ($code -eq 0) { 'bestanden' } else { "FEHLER (Exit $code)" }); Log = $log }
}
$results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
if ($results | Where-Object { $_.Ergebnis -ne 'bestanden' }) { exit 1 }
