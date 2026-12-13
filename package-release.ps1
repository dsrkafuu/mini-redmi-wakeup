param([string]$Dotnet = 'dotnet')

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'src/MiniRedmiWakeup'
$project = Join-Path $root 'MiniRedmiWakeup.csproj'
[xml]$xml = Get-Content -LiteralPath $project -Raw
$config = $xml.Project.PropertyGroup
if ($config.Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$' -or $config.RuntimeIdentifier -ne 'win-x64') {
  throw 'Expected a release version and win-x64 runtime.'
}
$output = Join-Path $root "bin/Release/$($config.TargetFramework)/$($config.RuntimeIdentifier)"
$zip = Join-Path $root "bin/MiniRedmiWakeup-$($config.Version)-x64.zip"
$staging = Join-Path $PSScriptRoot '.temp/package-release'
$partial = Join-Path $staging "$([guid]::NewGuid()).zip"

Push-Location $PSScriptRoot
try {
  & $Dotnet build $project -c Release --no-self-contained
  if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }

  $files = foreach ($suffix in 'exe', 'dll', 'deps.json', 'runtimeconfig.json') {
    (Get-Item -LiteralPath (Join-Path $output "MiniRedmiWakeup.$suffix")).FullName
  }
  $version = (Get-Item -LiteralPath $files[0]).VersionInfo.ProductVersion
  if ($version.Split('+')[0] -ne $config.Version) { throw "Unexpected EXE version: $version" }
  [IO.Directory]::CreateDirectory($staging) | Out-Null
  Compress-Archive -LiteralPath $files -DestinationPath $partial
  Move-Item -LiteralPath $partial -Destination $zip -Force
  Write-Output $zip
}
finally {
  Pop-Location
  if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
}
