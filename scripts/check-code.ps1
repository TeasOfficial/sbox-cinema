# PowerShell 7.7 / .NET 11. Compile against the local engine without launching a lobby.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/sbox-common.ps1"
$managed = Join-Path (Get-SboxEngine) 'bin/managed'
$root = Split-Path -Parent $PSScriptRoot
$refs = @(Get-ChildItem "$PSHOME/ref/*.dll", "$managed/Sandbox.*.dll", "$managed/Microsoft.AspNetCore.Components.dll")
$files = @(Get-ChildItem "$root/cinema/Code/*.cs", "$root/cinema/Code/UI/*.cs", "$root/tests/EngineImports.cs")
Add-Type -Path $files.FullName -ReferencedAssemblies $refs.FullName
Write-Host 'C# compile passed (no s&box generators or runtime checks).'
