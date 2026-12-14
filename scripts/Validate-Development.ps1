[CmdletBinding()]
param([ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedCommit)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location -LiteralPath $root
$oldSource = $env:GITHUB_SHA
$report = $null
$evidence = $null
try {
    $source = (& git rev-parse --verify HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $source -notmatch '^[0-9a-f]{40}$') { throw 'Git checkout identity unavailable.' }
    if ($ExpectedCommit -and $source -ne $ExpectedCommit.ToLowerInvariant()) { throw 'Checkout is not the expected commit.' }
    $dirty = @(git status --porcelain --untracked-files=normal)
    if ($LASTEXITCODE -ne 0 -or $dirty.Count -ne 0) { throw 'Use a clean checkout before validation.' }
    $evidence = Join-Path ([IO.Path]::GetTempPath()) ('vaumis-validation-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $evidence | Out-Null
    $report = [ordered]@{
        source_commit = $source
        runner = 'local-windows'
        static_validation = 'Not run'
        build_and_install = 'Not run'
        ui_render = 'Not run'
        readiness_self_test = 'Not run'
        executable_sha256 = $null
        signed_release_approved = $false
        live_provider_tests = 'Not run'
        result = 'Failed or incomplete'
    }
    & python tests/static_validation.py
    if ($LASTEXITCODE -ne 0) { throw 'Static validation failed.' }
    $report.static_validation = 'Passed'
    $env:GITHUB_SHA = $source
    $ps = Join-Path $PSHOME 'powershell.exe'
    if (!(Test-Path -LiteralPath $ps -PathType Leaf)) { throw 'Run this script in Windows PowerShell 5.1.' }
    $build = Join-Path $PSScriptRoot 'build.ps1'
    Write-Host 'Offline build and tests started. Synthetic CLI test consoles may open; do not close them manually.'
    $report.build_and_install = 'Failed or incomplete'
    $p = Start-Process -FilePath $ps -ArgumentList ('-NoLogo -NoProfile -NonInteractive -File "' + $build + '"') -WorkingDirectory $root -RedirectStandardOutput (Join-Path $evidence 'build.stdout.log') -RedirectStandardError (Join-Path $evidence 'build.stderr.log') -PassThru -Wait
    try { if ($p.ExitCode -ne 0) { throw "Build or installer validation failed (exit $($p.ExitCode)). See local logs." } } finally { $p.Dispose() }
    $dist = Join-Path $root 'dist'
    $exe = Join-Path $dist 'VAUMIS-Dev-Launcher.exe'
    $manifest = Get-Content -LiteralPath (Join-Path $dist 'BUILD-MANIFEST.json') -Raw | ConvertFrom-Json
    $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($manifest.source_commit -ne $source -or $manifest.sha256 -ne $hash -or $manifest.channel -ne 'development-preview' -or $manifest.signed -ne $false) { throw 'Output manifest mismatch.' }
    $report.build_and_install = 'Passed'
    $report.executable_sha256 = $hash
    $report.ui_render = 'Failed or incomplete'
    $render = Join-Path $evidence 'ui-preview'
    $p = Start-Process -FilePath $exe -ArgumentList ('--ui-preview "' + $render + '"') -PassThru
    try {
        if (!$p.WaitForExit(180000)) { $p.Kill(); throw 'UI render timed out.' }
        if ($p.ExitCode -ne 0) { throw 'UI render failed.' }
    } finally { $p.Dispose() }
    if (@(Get-ChildItem -LiteralPath $render -Filter '*.png').Count -ne 60) { throw 'UI render inventory mismatch.' }
    $report.ui_render = 'Passed'
    $report.readiness_self_test = 'Failed or incomplete'
    # build.ps1 already runs the full self-test against the hash-verified installed copy.
    # This final report is a read-only local inventory; do not run the same 57-second UI suite a third time.
    $readiness = & (Join-Path $dist 'Device-Readiness.ps1') -ExpectedSha256 $hash | ConvertFrom-Json
    if ($readiness.LauncherSelfTest -ne 'Not executed' -or $readiness.LiveServiceTests -ne 'Not executed by this script') { throw 'Offline readiness inventory failed.' }
    $report.readiness_self_test = 'Passed in hash-verified installed-executable test; not repeated by inventory'
    $finalSource = (& git rev-parse --verify HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $finalSource -ne $source) { throw 'Checkout changed during validation.' }
    $dirty = @(git status --porcelain --untracked-files=normal)
    if ($LASTEXITCODE -ne 0 -or $dirty.Count -ne 0) { throw 'Working tree changed during validation.' }
    if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw 'Output changed during validation.' }
    $report.result = 'Offline checks passed; live connectivity and release not approved'
} finally {
    $env:GITHUB_SHA = $oldSource
    if ($null -ne $report) {
        $json = $report | ConvertTo-Json
        $json | Set-Content -LiteralPath (Join-Path $evidence 'VALIDATION-REPORT.json') -Encoding UTF8
        Write-Host "Local evidence directory: $evidence"
        Write-Host 'Share only the sanitized VALIDATION-REPORT.json; review local logs before sharing.'
        Write-Output $json
    }
    Pop-Location
}
