param([string]$Dotnet='dotnet')
& $Dotnet build (Join-Path $PSScriptRoot 'ImprovedWorkbenches.csproj') -c Release
if($LASTEXITCODE -ne 0){throw 'Build failed'}
