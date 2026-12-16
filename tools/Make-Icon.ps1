# Requires Node.js with the sharp package. No icon tooling is needed to build the app.
$ErrorActionPreference = 'Stop'
node (Join-Path $PSScriptRoot 'make-icon.cjs')
if ($LASTEXITCODE) { throw 'Could not render the Store icons.' }
