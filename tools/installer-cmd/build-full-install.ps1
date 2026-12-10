param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$RevitVersion)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../..')
$version=(Get-Content VERSION.txt -Raw).Trim()
$commit=$env:GITHUB_SHA
if($version -ne '0.6.8' -or $commit -notmatch '^[0-9a-f]{40}$'){throw 'Unexpected WFAS_Calculations version or source commit'}
$checkedOutCommit=(& git rev-parse HEAD 2>$null)
if($LASTEXITCODE -ne 0 -or $checkedOutCommit.Trim() -cne $commit){throw 'Checked-out source commit differs from GITHUB_SHA'}
$outRoot='tasks-output/CMD_FULL_INSTALL'
$out=Join-Path $outRoot "Revit$RevitVersion"
if(Test-Path $out){throw 'Fresh full-install output required'}
New-Item -ItemType Directory -Force $out | Out-Null
dotnet run --project tests/Calculations/Checks.csproj -c Release
if($LASTEXITCODE -ne 0){throw 'Calculation regression checks failed'}
foreach($project in @('src/Core/WFAS.Calculations.Core.csproj','src/Loader/WFAS.Calculations.Loader.csproj')){
    dotnet build $project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' --no-incremental
    if($LASTEXITCODE -ne 0){throw "Build failed: $project"}
}
$core="src/Core/bin/Release/$RevitVersion/WFAS.Calculations.Core.dll"
$loader="src/Loader/bin/Release/$RevitVersion/WFAS.Calculations.Loader.dll"
foreach($path in @($core,$loader)){if(!(Test-Path $path -PathType Leaf)){throw "Missing build output: $path"}}
$coreVersion=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $core).Path).Version.ToString()
$loaderVersion=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $loader).Path).Version.ToString()
if($coreVersion -ne "$version.0"){throw "Core version mismatch: $coreVersion"}
$expectedLoader=(Get-Content src/Loader/VERSION.txt -Raw).Trim()+".0"
if($loaderVersion -ne $expectedLoader){throw "Loader version mismatch: $loaderVersion"}
$payload=Join-Path $out 'PAYLOAD'
$plugin=Join-Path $payload 'WFAS_Calculations'
New-Item -ItemType Directory -Force $plugin | Out-Null
Copy-Item $core $plugin
Copy-Item $loader $plugin
Copy-Item 'WFAS_Calculations.addin' (Join-Path $payload 'WFAS_Calculations.addin')
$cmdGuide=(Get-Content 'tools/installer-cmd/CMD-INSTALL-RU.txt' -Raw).Replace('__REVIT_YEAR__',$RevitVersion)
if($cmdGuide.Contains('__REVIT_YEAR__')){throw 'CMD guide Revit year token was not replaced'}
Set-Content (Join-Path $out 'CMD-INSTALL-RU.txt') $cmdGuide -Encoding utf8
$readme=(Get-Content 'tools/installer-cmd/README-RU.txt' -Raw).Replace('__REVIT_YEAR__',$RevitVersion)
if($readme.Contains('__REVIT_YEAR__')){throw 'README Revit year token was not replaced'}
Set-Content (Join-Path $out 'README-RU.txt') $readme -Encoding utf8
Set-Content (Join-Path $out 'revit_version.txt') $RevitVersion -Encoding ascii
@("Product=WFAS_Calculations","Version=$version","LoaderVersion=$loaderVersion","Revit=$RevitVersion","Commit=$commit",
  "InstallMode=FullInstall CMD","HotUpdate=not included","EmployeeRollout=false","EmployeeScripts=none",
  "No PowerShell/SDK/EXE dependency on employee workstation") | Set-Content (Join-Path $out 'BUILD_INFO.txt') -Encoding ascii
$rows=Get-ChildItem $out -File -Recurse | Sort-Object FullName | ForEach-Object {
  $relative=[IO.Path]::GetRelativePath($out,$_.FullName).Replace('/','\')
  "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)|$relative"
}
$rows | Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
$zipTemp=Join-Path $outRoot "WFAS_Calculations_${version}_FullInstall_CMD_Revit${RevitVersion}_CANDIDATE.zip"
Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zipTemp -Force
python -X utf8 tools/installer-cmd/verify_full_outer.py $zipTemp
if($LASTEXITCODE -ne 0){throw 'Full-install outer package verification failed'}
python -X utf8 tools/installer-cmd/test_cmd_full_install.py $zipTemp $RevitVersion $version
if($LASTEXITCODE -ne 0){throw 'Windows CMD full-install acceptance failed'}
$zip=Join-Path $out (Split-Path $zipTemp -Leaf)
Copy-Item $zipTemp $zip
Remove-Item $zipTemp -Force
"$((Get-FileHash $zip -Algorithm SHA256).Hash)  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $out 'FULL_INSTALL_SHA256.txt') -Encoding ascii
