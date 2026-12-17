param(
    [Parameter(Mandatory=$true)][string]$Apk,
    [Parameter(Mandatory=$true)][string]$BuildTools
)
$ErrorActionPreference = 'Stop'
# apksigner verifies the certificate but does not check the resource table offset.
& (Join-Path $BuildTools 'zipalign.exe') -c -P 16 4 $Apk
if ($LASTEXITCODE) { throw 'APK alignment check failed. Align before signing.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$package = [IO.Compression.ZipFile]::OpenRead($Apk)
try {
    $table = $package.GetEntry('resources.arsc')
    if (!$table -or !$table.Length -or $table.Length -ne $table.CompressedLength) {
        throw 'Missing or compressed resources.arsc. Android 11 and newer reject this package.'
    }
    foreach ($abi in @('arm64-v8a','armeabi-v7a','x86','x86_64')) {
        if (!$package.GetEntry("lib/$abi/libmonodroid.so")) { throw "Missing $abi runtime in universal APK." }
    }
} finally { $package.Dispose() }
& (Join-Path $BuildTools 'apksigner.bat') verify --verbose --print-certs $Apk
if ($LASTEXITCODE) { throw 'APK signature validation failed.' }
