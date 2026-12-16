$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'Framework compiler not found' }
# Exclusive filesystem lock covers shared generated sources and final output.
# The zero-byte lock file persists; Windows releases its handle if the process exits.
$buildLockPath = Join-Path (Get-Location).Path '.vaumis-build.lock'
$buildLock = $null
try {
    if (Test-Path -LiteralPath $buildLockPath) {
        $lockItem = Get-Item -LiteralPath $buildLockPath -Force
        if ($lockItem.PSIsContainer -or ($lockItem.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Build lock is not a normal file; refusing build'
        }
    }
    try {
        $buildLock = [IO.File]::Open($buildLockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    } catch [IO.IOException] {
        throw 'Build lock unavailable; another build may be running. No generated output was changed.'
    }
$dist = Join-Path (Get-Location).Path 'dist'
$core = @((Resolve-Path 'src\core\RouteSessionGuard.cs').Path,(Resolve-Path 'src\core\CliPathGuard.cs').Path,(Resolve-Path 'src\core\RouteProfile.cs').Path,(Resolve-Path 'src\core\DiagnosticRunner.cs').Path,(Resolve-Path 'src\core\ProviderDiagnostics.cs').Path,(Resolve-Path 'src\core\DesktopActivation.cs').Path,(Resolve-Path 'src\core\LauncherPreferences.cs').Path,(Resolve-Path 'src\core\WindowsCurlProbe.cs').Path,(Resolve-Path 'src\core\ReleaseUpdate.cs').Path,(Resolve-Path 'src\core\UpdateActivation.cs').Path,(Resolve-Path 'src\core\PackageIdentity.cs').Path,(Resolve-Path 'src\core\DeviceReadiness.cs').Path,(Resolve-Path 'src\core\UpdateStatus.cs').Path,(Resolve-Path 'src\core\UiLanguage.cs').Path,(Resolve-Path 'src\core\PreviewInstall.cs').Path,(Resolve-Path 'src\core\PreviewNotice.cs').Path,(Resolve-Path 'src\core\OpenBotDesktop.cs').Path)
$tests = @(
    @($core[2],$core[3],$core[6],$core[7],$core[13],$core[16],(Resolve-Path 'tests\OpenBotDesktopTests.cs').Path),
    @($core[0],(Resolve-Path 'tests\RouteSessionGuardTests.cs').Path),
    @($core[1],(Resolve-Path 'tests\CliPathGuardTests.cs').Path),
    @($core[2],$core[3],$core[7],(Resolve-Path 'tests\RouteProfileTests.cs').Path),
    @($core[3],$core[4],(Resolve-Path 'tests\DiagnosticRunnerTests.cs').Path),
    @($core[3],$core[4],$core[5],(Resolve-Path 'tests\DesktopActivationTests.cs').Path),
    @($core[2],$core[3],$core[6],$core[7],$core[13],$core[16],(Resolve-Path 'tests\LauncherPreferencesTests.cs').Path),
    @($core[2],$core[3],$core[6],$core[7],$core[13],$core[16],(Resolve-Path 'tests\AppearanceTests.cs').Path),
    @($core[3],(Resolve-Path 'tests\InteractiveLaunchTests.cs').Path),
    @($core[2],$core[3],$core[7],(Resolve-Path 'tests\WindowsCurlProbeTests.cs').Path),
    @($core[2],$core[3],$core[7],$core[8],$core[15],(Resolve-Path 'tests\ReleaseUpdateTests.cs').Path),
    @($core[2],$core[3],$core[7],$core[8],$core[9],$core[15],(Resolve-Path 'tests\UpdateActivationTests.cs').Path),
    @($core[10],(Resolve-Path 'tests\PackageIdentityTests.cs').Path),
    @($core[1],$core[3],$core[4],$core[5],$core[10],$core[11],(Resolve-Path 'tests\DeviceReadinessTests.cs').Path),
    @($core[2],$core[3],$core[7],$core[8],$core[12],$core[15],(Resolve-Path 'tests\UpdateStatusTests.cs').Path),
    @($core[13],(Resolve-Path 'tests\UiLanguageTests.cs').Path),
    @($core[2],$core[3],$core[7],$core[8],$core[9],$core[10],$core[14],$core[15],(Resolve-Path 'tests\PreviewInstallTests.cs').Path),
    @($core[2],$core[3],$core[7],$core[8],$core[15],(Resolve-Path 'tests\PreviewNoticeTests.cs').Path)
)
foreach ($pair in $tests) {
    $suite = [IO.Path]::GetFileNameWithoutExtension($pair[-1])
    Write-Host "Running offline suite: $suite"
    $out = Join-Path ([System.IO.Path]::GetTempPath()) ('vaumis-' + [guid]::NewGuid().ToString('N') + '.exe')
    try {
        & $csc /nologo /target:exe /warnaserror+ /reference:System.Web.Extensions.dll "/out:$out" @pair
        if ($LASTEXITCODE -ne 0) { throw "Test compilation failed: $suite (exit $LASTEXITCODE)" }
        & $out
        if ($LASTEXITCODE -ne 0) { throw "Test failed: $suite (exit $LASTEXITCODE)" }
    } finally { Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue }
}
$icon = Join-Path (Get-Location).Path 'obj\launcher.ico'
$brand = Join-Path (Get-Location).Path 'obj\WorkspaceBrand.g.cs'
python scripts/build_icon.py $icon $brand
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
$source = if ($env:GITHUB_SHA -match '^[0-9a-fA-F]{40}$') { $env:GITHUB_SHA.ToLowerInvariant() } else { 'local-unverified' }
$identity = Join-Path (Get-Location).Path 'obj\BuildIdentity.g.cs'
# Keep the source identity a runtime value. A const makes the local title-bar branch unreachable under /warnaserror.
('namespace VaumisDevLauncher { internal static class BuildIdentity { internal static readonly string Source = "' + $source + '"; } }') | Set-Content -LiteralPath $identity -Encoding ascii

# Never place a partially validated candidate at the public preview output path.
$buildId = [guid]::NewGuid().ToString('N')
$stage = Join-Path (Get-Location).Path ('dist-candidate-' + $buildId)
$backup = Join-Path (Get-Location).Path ('dist-previous-' + $buildId)
New-Item -ItemType Directory -Path $stage | Out-Null
$exe = Join-Path $stage 'VAUMIS-Dev-Launcher.exe'
$temp = Join-Path $stage ('build-' + $buildId + '.exe')
try {
    $ui = (Resolve-Path 'src\Dashboard.cs').Path
    & $csc /nologo /target:winexe /platform:anycpu /warnaserror+ /optimize+ /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll "/win32icon:$icon" "/resource:$icon,VAUMIS.Launcher.ico" "/out:$temp" $ui $brand $identity (Resolve-Path 'src\WorkspaceControls.cs').Path (Resolve-Path 'src\AssemblyInfo.cs').Path @core
    if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed' }
    Write-Host 'PASS: candidate executable compiled; full self-test will run once on the hash-verified installed copy.'
    Move-Item -LiteralPath $temp -Destination $exe -Force
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    if ($info.ProductName -ne 'VAUMIS Dev Launcher' -or $info.FileDescription -ne 'VDL' -or $info.FileVersion -ne '2.4.51.0') { throw 'Product version resource mismatch' }
    Add-Type -AssemblyName System.Drawing
    $embeddedIcon = [Drawing.Icon]::ExtractAssociatedIcon($exe)
    if (!$embeddedIcon) { throw 'Application icon missing' }
    $embeddedIcon.Dispose()
    $assembly = [Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes($exe))
    $resource = $assembly.GetManifestResourceStream("VAUMIS.Launcher.ico")
    if (!$resource) { throw "Missing managed launcher icon resource" }
    try {
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $iconHash = [BitConverter]::ToString($sha.ComputeHash($resource)).Replace("-","") } finally { $sha.Dispose() }
        if ($iconHash -ne (Get-FileHash -LiteralPath $icon -Algorithm SHA256).Hash) { throw "Managed icon differs from approved asset" }
    } finally { $resource.Dispose() }
    Write-Host "PASS: exact embedded icon resource matches approved vector-derived ICO"
    $denied = $false
    try { & (Join-Path $PSScriptRoot 'Test-SignedRelease.ps1') -Path $exe -ExpectedCertificateSha256 ('0'*64) | Out-Null } catch { $denied = $true }
    if (!$denied) { throw 'Unsigned executable passed signing gate' }
    Write-Host 'PASS: version resource, embedded icon extraction, and unsigned publication rejection'
    $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  VAUMIS-Dev-Launcher.exe" | Set-Content -LiteralPath (Join-Path $stage 'SHA256SUMS.txt') -Encoding ascii
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install-Preview.ps1') -Destination $stage -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Device-Readiness.ps1') -Destination $stage -Force
    $manifest = [ordered]@{ product='VAUMIS Dev Launcher'; channel='development-preview'; version='2.4.51'; source_commit=$source; executable='VAUMIS-Dev-Launcher.exe'; sha256=$hash; signed=$false }
    $manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $stage 'BUILD-MANIFEST.json') -Encoding UTF8
    Write-Host "Executable SHA256: $hash"
    & (Join-Path $PSScriptRoot '..\tests\InstallPreview.Tests.ps1') -PackageDirectory $stage
    $finalHash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($finalHash -ne $hash) { throw 'Candidate executable changed during validation' }
    # Keep any existing output intact if candidate validation fails. Preserve the
    # previous successful output as a sibling directory rather than deleting it.
    if (Test-Path -LiteralPath $dist) {
        $prior = Get-Item -LiteralPath $dist -Force
        if (!$prior.PSIsContainer -or ($prior.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Existing dist is not a normal directory; refusing replacement'
        }
        Move-Item -LiteralPath $dist -Destination $backup -ErrorAction Stop
    }
    try {
        # Rename rather than merge with a destination created by a concurrent build.
        [IO.Directory]::Move($stage,$dist)
    } catch {
        if ((Test-Path -LiteralPath $backup) -and !(Test-Path -LiteralPath $dist)) {
            [IO.Directory]::Move($backup,$dist)
        }
        throw
    }
    if (Test-Path -LiteralPath $backup) { Write-Host "Previous validated output retained: $backup" }
    Write-Host "Validated unsigned development preview: $dist"
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }
}

} finally {
    if ($null -ne $buildLock) { $buildLock.Dispose() }
}
