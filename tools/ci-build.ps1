param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026','2027')]
    [string]$RevitVersion
)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$version = (Get-Content VERSION.txt -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$root = (Get-Location).Path
$out = Join-Path $root 'ci-output'
$stage = Join-Path $root ("ci-stage-" + [guid]::NewGuid().ToString('N'))
$plugin = Join-Path $stage 'WFAS_Calculations'
New-Item -ItemType Directory -Force $out,$plugin,(Join-Path $root 'logs') | Out-Null
$report = Join-Path $root "logs/build_$RevitVersion.log"
"Version=$version; Revit=$RevitVersion; Commit=$env:GITHUB_SHA" | Set-Content $report
try {
foreach ($project in @('src/Core/WFAS.Calculations.Core.csproj','src/Loader/WFAS.Calculations.Loader.csproj')) {
    & dotnet build $project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' --no-incremental 2>&1 | Tee-Object -FilePath $report -Append
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
}
$dll = "src/Core/bin/Release/$RevitVersion/WFAS.Calculations.Core.dll"
if (!(Test-Path $dll -PathType Leaf)) { throw "Missing assembly: $dll" }
$av = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString()
if ($av -ne "$version.0") { throw "Assembly version mismatch: $av ($dll)" }
Copy-Item $dll $plugin
$dll = "src/Loader/bin/Release/$RevitVersion/WFAS.Calculations.Loader.dll"
if (!(Test-Path $dll -PathType Leaf)) { throw "Missing assembly: $dll" }
$av = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString()
if ($av -ne "$version.0") { throw "Assembly version mismatch: $av ($dll)" }
Copy-Item $dll $plugin
Copy-Item 'WFAS_Calculations.addin' $stage
Copy-Item 'tools/install.bat' (Join-Path $stage 'INSTALL.bat')
Set-Content (Join-Path $stage 'revit_version.txt') $RevitVersion -Encoding ascii
Get-ChildItem $stage -File -Recurse | Sort-Object FullName | ForEach-Object {
    $rel = [IO.Path]::GetRelativePath($stage,$_.FullName)
    "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)|$rel"
} | Set-Content (Join-Path $stage 'SHA256SUMS.txt') -Encoding ascii
$zip = Join-Path $out ('WFAS_Calculations_v{0}_Revit{1}.zip' -f $version,$RevitVersion)
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force
"$((Get-FileHash $zip -Algorithm SHA256).Hash)  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $out 'SHA256.txt') -Encoding ascii
'Compilation and packaging succeeded. Runtime and installation testing not performed.' | Add-Content $report
@("Version=$version","Revit=$RevitVersion","Commit=$env:GITHUB_SHA","Compilation and packaging succeeded; runtime acceptance not performed.") | Set-Content (Join-Path $out 'BUILD_REPORT.txt') -Encoding ascii
} finally {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
}
