param([ValidateSet('2024')][string]$RevitVersion='2024')
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../..')
$version='0.7.3'
$loaderVersion='0.6.9'
$commit=$env:GITHUB_SHA
if($commit -notmatch '^[0-9a-f]{40}$' -or (& git rev-parse HEAD).Trim() -cne $commit){throw 'Source commit mismatch'}
if((Get-Content VERSION.txt -Raw).Trim() -ne '0.7.2' -or (Get-Content src/Loader/VERSION.txt -Raw).Trim() -ne '0.6.8'){throw 'Test requires the accepted normal build baseline'}
$componentDir='tools/update3/components/Bootstrap-3.0.1/Loader-0.6.8/Revit2024'
$pinPath=Join-Path $componentDir 'component.json'
$pin=Get-Content $pinPath -Raw | ConvertFrom-Json
$bootstrap=Join-Path $componentDir 'WFAS.Calculations.Bootstrap.dll'
if((Get-FileHash $bootstrap -Algorithm SHA256).Hash -ine $pin.bootstrap_sha256){throw 'Pinned Bootstrap changed'}
foreach($project in @('src/Core/WFAS.Calculations.Core.csproj','src/Loader/WFAS.Calculations.Loader.csproj')){
    dotnet build $project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' "-p:PluginVersion=$version" "-p:LoaderVersion=$loaderVersion" '-p:WFASUpdate2Metadata48=false' --no-incremental
    if($LASTEXITCODE -ne 0){throw "Build failed: $project"}
}
$stage=Join-Path $env:RUNNER_TEMP ("WFAS_NextStart_"+[guid]::NewGuid().ToString('N'))
$seed=Join-Path $env:RUNNER_TEMP ("WFAS_NextStartSeed_"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$stage/bootstrap","$stage/version" | Out-Null
Copy-Item $bootstrap "$stage/bootstrap/WFAS.Calculations.Bootstrap.dll"
Copy-Item "src/Loader/bin/Release/$RevitVersion/WFAS.Calculations.Loader.dll" "$stage/version/WFAS.Calculations.Loader.dll"
Copy-Item "src/Core/bin/Release/$RevitVersion/WFAS.Calculations.Core.dll" "$stage/version/WFAS.Calculations.Core.dll"
Copy-Item 'tools/update3/WFAS_Calculations.addin' "$stage/WFAS_Calculations.addin"
python tools/update3/pack.py --stage $stage --out $seed --year 2024 --version $version --commit $commit --contract 2
if($LASTEXITCODE -ne 0){throw 'Next-start package failed'}
dotnet run --project tools/update3/Verify/Verify.csproj -c Release -- (Join-Path $seed 'seed-release.txt') (Join-Path $seed 'seed.zip') 'WFAS_Calculations' 2024 $commit --export-next-start-test $pinPath
if($LASTEXITCODE -ne 0){throw 'Next-start package verification failed'}
Remove-Item -LiteralPath $stage -Recurse -Force
Remove-Item -LiteralPath $seed -Recurse -Force
