[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Path,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCertificateSha256
)
$ErrorActionPreference='Stop'
$file=(Resolve-Path -LiteralPath $Path).Path
$sig=Get-AuthenticodeSignature -LiteralPath $file
if ($sig.Status -ne 'Valid' -or $sig.SignatureType -ne 'Authenticode' -or !$sig.SignerCertificate -or !$sig.TimeStamperCertificate) {
    throw 'Windows Authenticode signature or timestamp not valid; publication refused.'
}
$sha=[Security.Cryptography.SHA256]::Create()
try { $certHash=([BitConverter]::ToString($sha.ComputeHash($sig.SignerCertificate.RawData))).Replace('-','').ToLowerInvariant() }
finally { $sha.Dispose() }
if ($certHash -ne $ExpectedCertificateSha256.ToLowerInvariant()) { throw 'Unexpected publisher certificate; publication refused.' }
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo($file)
if ($info.ProductName -ne 'VAUMIS Dev Launcher') { throw 'Unexpected signed product; publication refused.' }
[pscustomobject]@{
    Product=$info.ProductName
    FileVersion=$info.FileVersion
    SignatureStatus=$sig.Status.ToString()
    PublisherCertificateSha256=$certHash
    Sha256=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
}
