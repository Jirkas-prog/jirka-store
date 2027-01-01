param([switch]$Live)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('HubUpdateFixture-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $root
$project = Join-Path $PSScriptRoot 'Store.Update.Checks.csproj'
foreach ($v in '2.8.4','2.8.5') {
    dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true "-p:Version=$v" -o "$root\$v" | Out-Host
    if ($LASTEXITCODE) { throw "Publish failed for $v" }
}
$exe = Join-Path $root 'HubUpdateChecks.exe'
Copy-Item -LiteralPath "$root\2.8.4\HubUpdateChecks.exe" -Destination $exe
Copy-Item -LiteralPath "$root\2.8.5\HubUpdateChecks.exe" -Destination "$root\next.exe"
$null = New-Item -ItemType File -Path "$root\fixture"
$option = if ($Live) { '--live' } else { '--offline' }
$p = Start-Process $exe -ArgumentList $option -Wait -WindowStyle Hidden -PassThru
$steps = Get-Content -LiteralPath "$root\steps.log"
$steps
if ($p.ExitCode -or $steps -notcontains 'Confirmed 2.8.5' -or
    $steps -notcontains 'Restored previous image' -or $steps -notcontains 'Downgrade rejected' -or
    (Get-FileHash $exe).Hash -ne (Get-FileHash "$root\next.exe").Hash -or
    (Get-ChildItem -LiteralPath $root -Filter previous.exe -Recurse)) {
    throw "Update handoff failed in $root. Exit code $($p.ExitCode)"
}
"Self-update OK in $root"
