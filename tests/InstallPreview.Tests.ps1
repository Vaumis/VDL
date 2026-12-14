[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
$count = 0
function Check([bool]$Condition,[string]$Message) {
    if (!$Condition) { throw $Message }
    $script:count++
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('vaumis-install-' + [guid]::NewGuid().ToString('N'))
$installRoot = Join-Path $root 'versions'
$links = Join-Path $root 'links'
$installer = Join-Path $PackageDirectory 'Install-Preview.ps1'
$exe = Join-Path $PackageDirectory 'VAUMIS-Dev-Launcher.exe'
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
try {
    $target = & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $installRoot -CreateShortcut -ShortcutDirectory $links
    Check (Test-Path -LiteralPath $target -PathType Leaf) 'per-user executable installed'
    Check ((Get-FileHash -LiteralPath $target).Hash.ToLowerInvariant() -eq $hash) 'installed content matches'
    $link = Join-Path $links 'VAUMIS Dev Launcher.lnk'
    $shell = New-Object -ComObject WScript.Shell
    try {
        $actual = $shell.CreateShortcut($link)
        Check ($actual.TargetPath -eq $target) 'shortcut points to verified path'
        $icon = $actual.IconLocation
        $comma = $icon.LastIndexOf(',')
        Check ($comma -gt 0 -and $icon.Substring(0,$comma).Trim().Trim('"') -eq $target -and $icon.Substring($comma+1).Trim() -eq '0') 'shortcut uses embedded launcher icon'
        [void][Runtime.InteropServices.Marshal]::ReleaseComObject($actual)
    }
    finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
    $p = Start-Process -FilePath $target -ArgumentList '--self-test' -PassThru
    if (!$p.WaitForExit(60000)) { $p.Kill(); throw 'installed self-test timeout' }
    Check ($p.ExitCode -eq 0) 'installed executable self-test'
    $again = & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $installRoot -CreateShortcut -ShortcutDirectory $links
    Check ($again -eq $target) 'idempotent install'
    $wrong = '0' * 64
    if ($wrong -eq $hash) { $wrong = '1' * 64 }
    $rejected = $false
    try { & $installer -ExpectedSha256 $wrong -PackageDirectory $PackageDirectory -InstallRoot $installRoot | Out-Null } catch { $rejected = $true }
    Check $rejected 'wrong expected hash rejected'
    Check (!(Test-Path -LiteralPath (Join-Path $installRoot $wrong))) 'no directory created for mismatch'
    $tampered = Join-Path $root 'tampered'
    New-Item -ItemType Directory -Path $tampered | Out-Null
    [IO.File]::WriteAllText((Join-Path $tampered 'VAUMIS-Dev-Launcher.exe'),'tampered')
    $rejected = $false
    try { & $installer -ExpectedSha256 $hash -PackageDirectory $tampered -InstallRoot $installRoot | Out-Null } catch { $rejected = $true }
    Check $rejected 'modified source rejected even with existing install'
    Check ((Get-FileHash -LiteralPath $target).Hash.ToLowerInvariant() -eq $hash) 'previous version preserved'
    # Simulate another version without executing its synthetic payload.
    $otherHash = (Get-FileHash -LiteralPath (Join-Path $tampered 'VAUMIS-Dev-Launcher.exe')).Hash.ToLowerInvariant()
    $other = & $installer -ExpectedSha256 $otherHash -PackageDirectory $tampered -InstallRoot $installRoot -CreateShortcut -ShortcutDirectory $links
    Check ($other -ne $target -and (Test-Path -LiteralPath $target)) 'side-by-side update preserves previous executable'
    $shell = New-Object -ComObject WScript.Shell
    try { Check ($shell.CreateShortcut($link).TargetPath -eq $other) 'shortcut changed to selected version' }
    finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
    $shell = New-Object -ComObject WScript.Shell
    $unrelated = Join-Path $env:WINDIR 'System32\notepad.exe'
    try {
        $foreign = $shell.CreateShortcut($link)
        $foreign.TargetPath = $unrelated
        $foreign.Save()
        [void][Runtime.InteropServices.Marshal]::ReleaseComObject($foreign)
        $rejected = $false
        try { & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $installRoot -CreateShortcut -ShortcutDirectory $links | Out-Null } catch { $rejected = $true }
        Check $rejected 'unrelated shortcut replacement refused'
        Check ($shell.CreateShortcut($link).TargetPath -eq $unrelated) 'unrelated shortcut retained'
    } finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
    [IO.File]::WriteAllText($target,'corrupted')
    $rejected = $false
    try { & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $installRoot | Out-Null } catch { $rejected = $true }
    Check $rejected 'corrupt existing installation refused'
    Write-Host "PASS: $count installation assertions"
} finally { if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force } }
