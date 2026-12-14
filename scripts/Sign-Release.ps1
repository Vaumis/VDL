[CmdletBinding(SupportsShouldProcess=$true)]
param(
    [Parameter(Mandatory=$true)][string]$UnsignedExe,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [Parameter(Mandatory=$true)][string]$SignTool,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedSignToolSha256,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$CertificateThumbprint,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCertificateSha256,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUnsignedSha256,
    [Parameter(Mandatory=$true)][uri]$TimestampUrl
)
$ErrorActionPreference='Stop'
# Explicit maintainer-only operation; no key generation, export, installation or secret logging.
if ($TimestampUrl.Scheme -ne 'https' -or $TimestampUrl.UserInfo) { throw 'Use an authorized HTTPS RFC3161 timestamp service.' }
$source=(Resolve-Path -LiteralPath $UnsignedExe).Path
$tool=(Resolve-Path -LiteralPath $SignTool).Path
if ([IO.Path]::GetFileName($tool) -ne 'signtool.exe') { throw 'Provide the Windows SDK SignTool path.' }
if ((Get-FileHash -LiteralPath $tool -Algorithm SHA256).Hash -ne $ExpectedSignToolSha256) { throw 'Windows SDK SignTool hash mismatch; refusing to execute signing tool.' }
$toolSignature=Get-AuthenticodeSignature -LiteralPath $tool
$toolVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo($tool)
if ($toolSignature.Status -ne 'Valid' -or !$toolSignature.SignerCertificate -or
    $toolSignature.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -ne 'Microsoft Corporation' -or
    $toolVersion.OriginalFilename -ne 'signtool.exe') {
    throw 'Windows SDK SignTool identity could not be verified; refusing to execute signing tool.'
}
$sourceInfo=[Diagnostics.FileVersionInfo]::GetVersionInfo($source)
if ($sourceInfo.ProductName -ne 'VAUMIS Dev Launcher') { throw 'Unexpected unsigned product; signing refused.' }

if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $ExpectedUnsignedSha256) { throw 'Unsigned build hash mismatch.' }
if ((Get-AuthenticodeSignature -LiteralPath $source).Status -ne 'NotSigned') { throw 'Expected an unsigned input.' }
$cert=Get-Item -LiteralPath ('Cert:\CurrentUser\My\'+$CertificateThumbprint)
if (!$cert.HasPrivateKey) { throw 'Authorized signing key is not available in the user certificate store.' }
$sha=[Security.Cryptography.SHA256]::Create()
try { $pin=([BitConverter]::ToString($sha.ComputeHash($cert.RawData))).Replace('-','').ToLowerInvariant() } finally { $sha.Dispose() }
if ($pin -ne $ExpectedCertificateSha256.ToLowerInvariant()) { throw 'Certificate does not match enrolled publisher.' }
$root=[IO.Path]::GetFullPath($OutputDirectory)
$out=Join-Path $root 'VAUMIS-Dev-Launcher.exe'
if ([string]::Equals($source,$out,[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $out)) { throw 'Choose a new signing output directory; original build is retained.' }
if (!$PSCmdlet.ShouldProcess($out,'Sign the verified release executable')) { return }
New-Item -ItemType Directory -Force -Path $root | Out-Null
$stage=Join-Path $root ('staging-'+[guid]::NewGuid().ToString('N')+'.exe')
try {
    Copy-Item -LiteralPath $source -Destination $stage
    & $tool sign /s My /sha1 $CertificateThumbprint /fd SHA256 /tr $TimestampUrl.AbsoluteUri /td SHA256 $stage
    if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
    & $tool verify /pa /all /v $stage
    if ($LASTEXITCODE -ne 0) { throw 'SignTool verification failed.' }
    $verified=& (Join-Path $PSScriptRoot 'Test-SignedRelease.ps1') -Path $stage -ExpectedCertificateSha256 $ExpectedCertificateSha256
    [IO.File]::Move($stage,$out)
    $verified | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root 'SIGNED-RELEASE.json') -Encoding UTF8
    $verified
} finally { Remove-Item -LiteralPath $stage -ErrorAction SilentlyContinue }
