param([string]$Src, [string]$OutDir)
Add-Type -Path 'C:\Valheim\server\BepInEx\core\Mono.Cecil.dll'
$res = New-Object Mono.Cecil.DefaultAssemblyResolver
$res.AddSearchDirectory([IO.Path]::GetDirectoryName($Src))
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.AssemblyResolver = $res
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Src, $rp)
function AllTypes($types) { foreach ($t in $types) { $t; if ($t.HasNestedTypes) { AllTypes $t.NestedTypes } } }
$all = @(AllTypes $asm.MainModule.Types)
$removed = 0; $ov = 0
foreach ($t in $all) {
  if (-not $t.IsInterface) { continue }
  $dims = @($t.Methods | Where-Object { -not $_.IsAbstract -and -not $_.IsStatic -and $_.Name -ne '.cctor' })
  foreach ($m in $dims) { "DIM " + $t.FullName + "::" + $m.Name; $m.IsVirtual = $false; $m.IsNewSlot = $false; $m.IsFinal = $false; $m.IsStatic = $true; $m.HasThis = $false; $removed++ }
}
foreach ($t in $all) { foreach ($m in $t.Methods) { if ($m.HasOverrides) {
  $bad = @($m.Overrides | Where-Object { $_.DeclaringType.Resolve() -ne $null -and $_.DeclaringType.Resolve().IsInterface -and $_.Resolve() -ne $null -and $_.Resolve().IsStatic })
  foreach ($b in $bad) { [void]$m.Overrides.Remove($b); $ov++ } } } }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$asm.Write((Join-Path $OutDir ([IO.Path]::GetFileName($Src))))
"removed DIMs: $removed, dangling overrides: $ov"
