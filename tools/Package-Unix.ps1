<#
.SYNOPSIS
Build and verify self-contained Linux and macOS archives. Does not publish releases.
.EXAMPLE
./tools/Package-Unix.ps1
.EXAMPLE
./tools/Package-Unix.ps1 -VerifyOnly
.EXAMPLE
./tools/Package-Unix.ps1 -Offline -WorkDirectory D:\build-cache\jirka-store
#>
[CmdletBinding()]
param(
    [string]$Project = '',
    [string]$OutputDirectory = '',
    [string]$WorkDirectory = '',
    [string]$Python = '',
    [string]$CodesignTool = '',
    [ValidatePattern('^8\.0\.\d+$')][string]$RuntimeVersion = '8.0.34',
    [switch]$VerifyOnly,
    [switch]$Offline
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (!$Project) { $Project = Join-Path $root 'src/Store.Unix/Store.Unix.csproj' }
if (!$Python) {
    $cmd = Get-Command python -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$cmd -or $cmd.Source -like '*WindowsApps*') {
        $cmd = Get-Command python3 -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if (!$cmd -or $cmd.Source -like '*WindowsApps*') { throw 'Set -Python to a Python 3.9+ executable.' }
    $Python = $cmd.Source
}
$arguments = @('-I','-B',(Join-Path $PSScriptRoot 'package_unix.py'),'--project',$Project,'--runtime',$RuntimeVersion)
if ($OutputDirectory) { $arguments += @('--output',$OutputDirectory) }
if ($WorkDirectory) { $arguments += @('--work',$WorkDirectory) }
if ($CodesignTool) { $arguments += @('--codesign',$CodesignTool) }
if ($VerifyOnly) { $arguments += '--verify-only' }
if ($Offline) { $arguments += '--offline' }
& $Python @arguments
if ($LASTEXITCODE) { throw 'Unix packaging or verification failed.' }
