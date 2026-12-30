param([switch]$Package)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    dotnet build Fluxor.slnx -c Release -m:1 -v:minimal
    if ($LASTEXITCODE) {throw 'Build failed'}
    dotnet ./Fluxor.QA/bin/Release/net10.0-windows/Fluxor.QA.dll
    if ($LASTEXITCODE) {throw 'QA failed'}
    if (!$Package) {return}

    $compiler=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe'
    if (!(Test-Path -LiteralPath $compiler)) {throw 'Install Inno Setup 6 before packaging'}
    $stage=Join-Path $PSScriptRoot 'artifacts\Studio'
    if (Test-Path -LiteralPath $stage) {throw 'Use a clean artifacts/Studio folder before packaging'}
    dotnet publish Fluxor.App -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $stage -v:minimal
    if ($LASTEXITCODE) {throw 'Publish failed'}
    $version=([xml](Get-Content -Raw Directory.Build.props)).Project.PropertyGroup.Version
    $runtime=Get-Content -Raw "$stage/Fluxor.App.runtimeconfig.json" | ConvertFrom-Json
    $nuget=(dotnet nuget locals global-packages --list --force-english-output) -replace '^global-packages:\s*',''
    foreach ($fx in $runtime.runtimeOptions.includedFrameworks) {
        $fxFolder=Join-Path $nuget ($fx.name.ToLowerInvariant()+'.runtime.win-x64/'+$fx.version)
        foreach ($notice in (Get-ChildItem -LiteralPath $fxFolder -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$')) {
            Copy-Item -LiteralPath $notice.FullName -Destination "$stage/$($fx.name)-$($notice.Name)"
        }
    }
    if (Get-ChildItem -LiteralPath $stage -Recurse -Filter 'Fluxor.Plugin*') {throw 'Unexpected add-on'}
    $release=New-Item -ItemType Directory -Force artifacts/release
    & $compiler /Q Installer/Fluxor.iss
    if ($LASTEXITCODE) {throw 'Installer creation failed'}
    $setup=Join-Path $release "Fluxor-Setup-v$version.exe"
    $zip=Join-Path $release "Fluxor-v$version-win-x64.zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
    Get-FileHash -LiteralPath $setup,$zip -Algorithm SHA256 |
        ForEach-Object {"$($_.Hash.ToLowerInvariant())  $(Split-Path $_.Path -Leaf)"} |
        Set-Content -Encoding ascii -LiteralPath (Join-Path $release 'SHA256SUMS.txt')
} finally {Pop-Location}
