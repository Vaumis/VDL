[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
$count = 0
function Check([bool]$Condition,[string]$Message) {
    if (!$Condition) { throw $Message }
    $script:count++
    Write-Host "PASS: installation assertion $script:count - $Message"
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('vaumis-install-' + [guid]::NewGuid().ToString('N'))
$installRoot = Join-Path $root 'versions'
$links = Join-Path $root 'links'
$installer = Join-Path $PackageDirectory 'Install-Preview.ps1'
$exe = Join-Path $PackageDirectory 'VAUMIS-Dev-Launcher.exe'
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
$testFailure = $null
$cleanupFailure = $null
try {
    $target = & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $installRoot -CreateShortcut -ShortcutDirectory $links
    Check (Test-Path -LiteralPath $target -PathType Leaf) 'per-user executable installed'
    Check ((Get-FileHash -LiteralPath $target).Hash.ToLowerInvariant() -eq $hash) 'installed content matches'
    $link = Join-Path $links 'VDL.lnk'
    $shell = New-Object -ComObject WScript.Shell
    try {
        $actual = $shell.CreateShortcut($link)
        Check ($actual.TargetPath -eq $target) 'shortcut points to verified path'
        Check ($actual.Description -eq 'VDL (unsigned development preview)') 'shortcut uses VDL display name'
        $icon = $actual.IconLocation
        $comma = $icon.LastIndexOf(',')
        Check ($comma -gt 0 -and $icon.Substring(0,$comma).Trim().Trim('"') -eq $target -and $icon.Substring($comma+1).Trim() -eq '0') 'shortcut uses embedded launcher icon'
        [void][Runtime.InteropServices.Marshal]::ReleaseComObject($actual)
    }
    finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
    $p = Start-Process -FilePath $target -ArgumentList '--self-test' -PassThru
    $tracePath = "$target.self-test.log"
    $selfTestClock = [Diagnostics.Stopwatch]::StartNew()
    try {
        while (!$p.WaitForExit(250)) {
            if ($selfTestClock.ElapsedMilliseconds -ge 180000) {
                $p.Kill()
                [void]$p.WaitForExit(10000)
                if (Test-Path -LiteralPath $tracePath) { Get-Content -LiteralPath $tracePath }
                throw 'installed self-test exceeded 180-second bounded runtime'
            }
        }
        if (Test-Path -LiteralPath $tracePath) {
            Get-Content -LiteralPath $tracePath
            Remove-Item -LiteralPath $tracePath -Force
        }
        Write-Host ("Installed self-test completed in {0:N1}s." -f $selfTestClock.Elapsed.TotalSeconds)
        Check ($p.ExitCode -eq 0) 'installed executable self-test'
    } finally { $p.Dispose() }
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
    try {
        $currentLink = $shell.CreateShortcut($link)
        try { Check ($currentLink.TargetPath -eq $other) 'shortcut changed to selected version' }
        finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($currentLink) }
    }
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
        $currentLink = $shell.CreateShortcut($link)
        try { Check ($currentLink.TargetPath -eq $unrelated) 'unrelated shortcut retained' }
        finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($currentLink) }
    } finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
    # Never overwrite the executable that Windows just loaded. Exercise exactly
    # the same existing-install hash check with a fresh, never-executed fixture.
    $corruptRoot = Join-Path $root 'corrupt-versions'
    $corruptTarget = & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $corruptRoot
    [IO.File]::WriteAllText($corruptTarget,'corrupted')
    $rejected = $false
    try { & $installer -ExpectedSha256 $hash -PackageDirectory $PackageDirectory -InstallRoot $corruptRoot | Out-Null } catch { $rejected = $true }
    Check $rejected 'corrupt existing installation refused'
    Check ((Get-FileHash -LiteralPath $target).Hash.ToLowerInvariant() -eq $hash) 'original installed executable remains intact'
} catch {
    $testFailure = $_
    Write-Host "FAIL: installation test after $count assertions"
} finally {
    # Release temporary COM wrappers before bounded cleanup. Never stop unrelated
    # processes or change filesystem permissions to force deletion.
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    while (Test-Path -LiteralPath $root) {
        try {
            Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction Stop
            $cleanupFailure = $null
            break
        } catch {
            $cleanupFailure = $_
            if ($deadline.ElapsedMilliseconds -ge 15000) { break }
            Start-Sleep -Milliseconds 250
        }
    }
    if (!(Test-Path -LiteralPath $root)) { $cleanupFailure = $null }
    if ($null -ne $cleanupFailure) {
        Write-Warning "Temporary installer fixture cleanup failed; retained at $root. $($cleanupFailure.Exception.Message)"
    }
}
if ($null -ne $testFailure) { throw $testFailure }
if ($null -ne $cleanupFailure) { throw $cleanupFailure }
Write-Host "PASS: $count installation assertions"
