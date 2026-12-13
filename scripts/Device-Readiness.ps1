[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedSha256,
    [switch]$RunSelfTest
)
$ErrorActionPreference='Stop'
$exe=Join-Path $PSScriptRoot 'VAUMIS-Dev-Launcher.exe'
$hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
if($hash -ne $ExpectedSha256.ToLowerInvariant()){throw 'Executable hash mismatch. No execution performed.'}
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if($info.ProductName -ne 'VAUMIS Dev Launcher'){throw 'Unexpected product.'}
# Local inventory only. No account data, provider traffic, paths, credentials,
# network changes, installation, or access-control workarounds.
$native=Test-Path -LiteralPath (Join-Path $env:USERPROFILE '.local\bin\claude.exe') -PathType Leaf
$claudePath=[bool](Get-Command -Name claude.exe,claude.cmd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1)
$codexPath=[bool](Get-Command -Name codex.exe,codex.cmd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1)
$desktop='Unknown'
try {
    $apps=@(Get-StartApps | Where-Object {$_.AppID -like 'OpenAI.Codex_2p2nqsd0c76g0!*'})
    $desktop=if($apps.Count -gt 0){'Present'}else{'Not found'}
} catch {}
$self='Not executed'
if($RunSelfTest){
    $p=Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru
    try {
        if(!$p.WaitForExit(60000)){$p.Kill();$self='Timed out'}
        elseif($p.ExitCode -eq 0){$self='Passed'}else{$self='Failed'}
    } finally {$p.Dispose()}
}
[pscustomobject][ordered]@{
    LauncherVersion=$info.FileVersion
    ExecutableSHA256=$hash
    WindowsBuild=[Environment]::OSVersion.Version.Build
    Windows64Bit=[Environment]::Is64BitOperatingSystem
    CodexCLIOnPath=$codexPath
    ClaudeCLIOnPath=$claudePath
    ClaudeNativeInstall=$native
    CodexDesktopRegistration=$desktop
    LauncherSelfTest=$self
    LiveServiceTests='Not executed by this script'
    PublisherSignature=(Get-AuthenticodeSignature -LiteralPath $exe).Status.ToString()
} | ConvertTo-Json
