[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$IdentityName,
    [Parameter(Mandatory=$true)][string]$Publisher,
    [Parameter(Mandatory=$true)][string]$PublisherDisplayName,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedSha256,
    [string]$Executable = (Join-Path $PSScriptRoot '..\dist\VAUMIS-Dev-Launcher.exe'),
    [string]$Output = (Join-Path $PSScriptRoot '..\store-preview\VAUMIS-Dev-Launcher.msix')
)
$ErrorActionPreference='Stop'
if ($IdentityName -notmatch '^[A-Za-z0-9.-]{3,50}$' -or [string]::IsNullOrWhiteSpace($Publisher) -or [string]::IsNullOrWhiteSpace($PublisherDisplayName)) { throw 'Supply exact package identity fields from Partner Center, or an explicitly synthetic test identity.' }
$exe=(Resolve-Path -LiteralPath $Executable).Path
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne $ExpectedSha256) { throw 'Input executable hash mismatch.' }
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if ($info.ProductName -ne 'VAUMIS Dev Launcher' -or $info.FilePrivatePart -ne 0) { throw 'Unexpected product or Store version.' }
$version='{0}.{1}.{2}.0' -f $info.FileMajorPart,$info.FileMinorPart,$info.FileBuildPart
$kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
$sdk=Get-ChildItem -LiteralPath $kits -Directory | Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'x64\makeappx.exe')) } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) { throw 'Windows SDK MakeAppx not found.' }
$make=Join-Path $sdk.FullName 'x64\makeappx.exe'
$root=Join-Path ([IO.Path]::GetTempPath()) ('vaumis-msix-'+[guid]::NewGuid().ToString('N'))
$stage=Join-Path $root 'stage'
$verify=Join-Path $root 'verify'
$outputPath=[IO.Path]::GetFullPath($Output)
if(Test-Path -LiteralPath $outputPath){throw 'Choose a new output file; existing package preserved.'}
New-Item -ItemType Directory -Force -Path $stage,(Split-Path -Parent $outputPath) | Out-Null
try{
    Copy-Item -LiteralPath $exe -Destination (Join-Path $stage 'VAUMIS-Dev-Launcher.exe')
    python (Join-Path $PSScriptRoot 'build_store_logos.py') (Join-Path $stage 'Assets')
    if($LASTEXITCODE -ne 0){throw 'Store logo generation failed.'}
    $name=[Security.SecurityElement]::Escape($IdentityName)
    $pub=[Security.SecurityElement]::Escape($Publisher)
    $display=[Security.SecurityElement]::Escape($PublisherDisplayName)
    $manifest=@"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap rescap">
 <Identity Name="$name" Publisher="$pub" Version="$version" ProcessorArchitecture="x64"/>
 <Properties>
  <DisplayName>VAUMIS Dev Launcher</DisplayName>
  <PublisherDisplayName>$display</PublisherDisplayName>
  <Logo>Assets\StoreLogo.png</Logo>
 </Properties>
 <Dependencies>
  <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0"/>
 </Dependencies>
 <Resources><Resource Language="en-us"/></Resources>
 <Applications>
  <Application Id="Launcher" Executable="VAUMIS-Dev-Launcher.exe" EntryPoint="Windows.FullTrustApplication">
   <uap:VisualElements DisplayName="VAUMIS Dev Launcher" Description="Development client connectivity and diagnostics"
    BackgroundColor="transparent" Square150x150Logo="Assets\Square150x150Logo.png" Square44x44Logo="Assets\Square44x44Logo.png"/>
  </Application>
 </Applications>
 <Capabilities><rescap:Capability Name="runFullTrust"/></Capabilities>
</Package>
"@
    $manifest | Set-Content -LiteralPath (Join-Path $stage 'AppxManifest.xml') -Encoding UTF8
    $candidate=Join-Path $root 'candidate.msix'
    & $make pack /d $stage /p $candidate /o
    if($LASTEXITCODE -ne 0){throw 'MakeAppx package validation failed.'}
    & $make unpack /p $candidate /d $verify /o
    if($LASTEXITCODE -ne 0){throw 'MakeAppx round trip failed.'}
    if((Get-FileHash -LiteralPath (Join-Path $verify 'VAUMIS-Dev-Launcher.exe') -Algorithm SHA256).Hash -ne $ExpectedSha256){throw 'Packaged executable differs from tested executable.'}
    [xml]$m=Get-Content -LiteralPath (Join-Path $verify 'AppxManifest.xml') -Raw
    if($m.Package.Identity.Name -ne $IdentityName -or $m.Package.Identity.Publisher -ne $Publisher -or $m.Package.Identity.Version -ne $version){throw 'Package identity mismatch.'}
    if(Test-Path -LiteralPath (Join-Path $verify 'AppxSignature.p7x')){throw 'Unexpected signature.'}
    [IO.File]::Copy($candidate,$outputPath,$false)
    Write-Host ('PASS: MSIX packing, unpacking, identity and executable hash verified. UNSIGNED; not certified or installed.')
    Get-FileHash -LiteralPath $outputPath -Algorithm SHA256
}finally{Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue}
