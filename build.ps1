param(
    [switch]$Setup,
    [switch]$Android,
    [string]$AndroidSdk = '',
    [string]$JavaSdk = '',
    [ValidatePattern('^8\.0\.\d+$')][string]$WindowsRuntime,
    [switch]$UseLocalCatalog
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $project = 'src\Store.Windows\Store.Windows.csproj'
    $output = Join-Path $PSScriptRoot 'dist\windows-v2'
    $catalog = Join-Path $PSScriptRoot 'catalog\desktop.json'
    $localCatalog = Join-Path $PSScriptRoot 'local\catalog.local.json'
    if ($UseLocalCatalog -and !(Test-Path -LiteralPath $localCatalog -PathType Leaf)) {
        throw 'Create local/catalog.local.json with tools/Package-Windows.ps1 first.'
    }
    if (!(Test-Path -LiteralPath 'assets\screens' -PathType Container) -or
        !(Get-ChildItem -LiteralPath 'assets\screens' -File | Where-Object Extension -in '.png','.jpg','.jpeg','.webp')) {
        throw 'Missing embedded screenshots in assets/screens.'
    }

    $catalogs = @($catalog)
    if ($UseLocalCatalog) { $catalogs += $localCatalog }
    dotnet run --project 'tests\Store.Checks\Store.Checks.csproj' -c Release -- @catalogs
    if ($LASTEXITCODE) { throw 'Store checks failed.' }

    # The project embeds the public catalog, screenshots and icon. A development
    # catalog can only be loaded as a sidecar and is never compiled into the EXE.
    $options = @(
        '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true', '-p:PublishTrimmed=false',
        '-o', $output, '--nologo'
    )
    if ($WindowsRuntime) { $options += "-p:RuntimeFrameworkVersion=$WindowsRuntime" }
    dotnet publish $project @options
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath (Join-Path $output 'JirkaStore.exe') -PathType Leaf)) {
        throw 'Windows publication failed.'
    }

    $sidecar = Join-Path $output 'catalog'
    $sidecarFile = Join-Path $sidecar 'catalog.json'
    if ($UseLocalCatalog) {
        New-Item -ItemType Directory -Path $sidecar -Force | Out-Null
        $data = Get-Content -LiteralPath $localCatalog -Raw -Encoding UTF8 | ConvertFrom-Json
        $data.apps = @($data.apps | Where-Object category -eq 'pc')
        foreach ($app in $data.apps) {
            if ($app.kind -notin 'portable-zip','portable-exe','apk' -or $app.url -match '^https://') { continue }
            # Local package paths have already passed the Store.Core catalog checks.
            $packageSource = Join-Path (Split-Path -Parent $localCatalog) $app.url
            $packageTarget = Join-Path $sidecar $app.url
            if ((Get-FileHash -LiteralPath $packageSource -Algorithm SHA256).Hash -ne $app.sha256) {
                throw 'A local development package does not match its catalog hash.'
            }
            New-Item -ItemType Directory -Path (Split-Path -Parent $packageTarget) -Force | Out-Null
            Copy-Item -LiteralPath $packageSource -Destination $packageTarget -Force
        }
        [IO.File]::WriteAllText($sidecarFile, ($data | ConvertTo-Json -Depth 20), [Text.UTF8Encoding]::new($false))
    } elseif (Test-Path -LiteralPath $sidecarFile -PathType Leaf) {
        # Deactivate a previous development override without removing local data.
        Rename-Item -LiteralPath $sidecarFile -NewName ('catalog.dev-' + [Guid]::NewGuid().ToString('N') + '.json')
    }

    if ($Setup) {
        if ($UseLocalCatalog) { throw 'Setup only supports the official catalog.' }
        $file = Get-Item -LiteralPath (Join-Path $output 'JirkaStore.exe')
        $version = $file.VersionInfo.ProductVersion
        $size = [math]::Ceiling($file.Length/1024)
        & makensis.exe /V2 /INPUTCHARSET UTF8 "/DVersion=$version" "/DSizeKB=$size" src\Store.Windows\Setup.nsi
        if ($LASTEXITCODE) { throw "EXE installer build failed." }
        $artifacts = foreach ($name in 'JirkaHub-Setup.exe','JirkaStore.exe') {
            $hash = (Get-FileHash (Join-Path $output $name) -Algorithm SHA256).Hash
            $hash.ToLowerInvariant()+'  '+$name
        }
        [IO.File]::WriteAllLines((Join-Path $output 'SHA256SUMS.txt'),$artifacts,[Text.UTF8Encoding]::new($false))
    }

    if ($Android) {
        if (!$AndroidSdk) { $AndroidSdk = $env:ANDROID_HOME }
        if (!$AndroidSdk -and (Test-Path -LiteralPath 'C:\Program Files (x86)\Android\android-sdk')) { $AndroidSdk = 'C:\Program Files (x86)\Android\android-sdk' }
        if (!$JavaSdk) { $JavaSdk = $env:JAVA_HOME }
        if (!$AndroidSdk -or !$JavaSdk) { throw 'Specify -AndroidSdk and -JavaSdk (Android SDK 36, JDK 21).' }
        dotnet build 'src\Store.Android\Store.Android.csproj' -c Release "-p:AndroidSdkDirectory=$AndroidSdk" "-p:JavaSdkDirectory=$JavaSdk" --nologo
        if ($LASTEXITCODE) { throw 'Android build failed.' }
        & (Join-Path $PSScriptRoot 'tools\Sign-Android.ps1') -AndroidSdk $AndroidSdk -JavaSdk $JavaSdk
    }
    Write-Output 'Built dist/windows-v2/JirkaStore.exe'
} finally {
    Pop-Location
}
