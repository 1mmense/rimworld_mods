param([string]$InputDll=(Join-Path $PSScriptRoot '../1.7/Assemblies/ImprovedWorkbenches.dll'))
$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll"
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory('D:/steam/steamapps/common/RimWorld')
$resolver.AddSearchDirectory('D:/steam/steamapps/workshop/content/294100/2009463077/1.7/Assemblies')
$resolver.AddSearchDirectory([IO.Path]::GetDirectoryName([object].Assembly.Location))
$rp=[Mono.Cecil.ReaderParameters]::new(); $rp.AssemblyResolver=$resolver
$asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($InputDll,$rp)
$unity=[Mono.Cecil.AssemblyNameReference]::new('UnityStubs',[Version]'1.0.0.0')
$asm.MainModule.AssemblyReferences.Add($unity)
foreach($t in $asm.MainModule.GetTypeReferences()) {if($t.Scope.Name -like 'UnityEngine*'){$t.Scope=$unity}}
$missing=[Collections.Generic.List[string]]::new()
foreach($t in $asm.MainModule.GetTypeReferences()) {
 if($t.Scope.Name -in @('Assembly-CSharp','UnityStubs','0Harmony')) {
  try {if(!$t.Resolve()){$missing.Add("TYPE $t")}}catch{$missing.Add("TYPE $t : $_")}
 }
}
foreach($m in $asm.MainModule.GetMemberReferences()) {
 if($m.DeclaringType.Scope.Name -in @('Assembly-CSharp','UnityStubs','0Harmony')) {
  try {if(!$m.Resolve()){$missing.Add("MEMBER $m")}}catch{$missing.Add("MEMBER $m : $_")}
 }
}
$missing | Sort-Object -Unique
"Missing: $($missing.Count)"

