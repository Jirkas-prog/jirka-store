param([switch]$IncludeAndroid)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = [xml](Get-Content -LiteralPath (Join-Path $root 'src\Store.Windows\Store.Windows.csproj') -Raw)
$version = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid Windows project version.' }

$exe = Join-Path $root 'dist\windows-v2\JirkaStore.exe'
$apk = Join-Path $root 'dist\android\JirkaStore.apk'
$readme = Join-Path $root 'README.md'
if (!(Test-Path -LiteralPath $exe -PathType Leaf) -or [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion -ne $version) {
    throw 'Build the current Windows project with build.ps1 before packaging.'
}
if ($IncludeAndroid -and !(Test-Path -LiteralPath $apk -PathType Leaf)) { throw 'Build the signed Android APK first.' }

$releases = Join-Path $root 'dist\releases'
$release = Join-Path $releases $version
if (Test-Path -LiteralPath $release) { throw 'This release directory already exists. Published versions are immutable.' }
$archiveName = "JirkaStore-Windows-$version.zip"
$names = @('JirkaStore.exe', $archiveName)
if ($IncludeAndroid) { $names += 'JirkaStore.apk' }
$staging = Join-Path $releases ('.building-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging -Force | Out-Null
try {
    # Never enumerate the build directory. It may contain local packages and settings.
    $packagedExe = Join-Path $staging 'JirkaStore.exe'
    Copy-Item -LiteralPath $exe -Destination $packagedExe
    if ($IncludeAndroid) { Copy-Item -LiteralPath $apk -Destination (Join-Path $staging 'JirkaStore.apk') }
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = Join-Path $staging $archiveName
    $zip = [IO.Compression.ZipFile]::Open($archive, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $packagedExe, 'JirkaStore.exe', [IO.Compression.CompressionLevel]::NoCompression) | Out-Null
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $readme, 'README.md') | Out-Null
    } finally { $zip.Dispose() }

    $lines = foreach ($name in $names) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $staging $name) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $name"
    }
    [IO.File]::WriteAllLines((Join-Path $staging 'SHA256SUMS.txt'), [string[]]$lines, [Text.UTF8Encoding]::new($false))
    # Rename within dist/releases only after every artifact and checksum is complete.
    [IO.Directory]::Move($staging, $release)
} finally {
    if (Test-Path -LiteralPath $staging -PathType Container) {
        foreach ($name in ($names + 'SHA256SUMS.txt')) {
            [IO.File]::Delete((Join-Path $staging $name))
        }
        [IO.Directory]::Delete($staging, $false)
    }
}
Get-ChildItem -LiteralPath $release -File | Select-Object Name,Length
