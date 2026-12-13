[CmdletBinding()]
param([switch]$Headless,[switch]$UiSmokeTest,[switch]$UiBuildTest,[switch]$UiFailureTest)

$ErrorActionPreference='Stop'
if (@(@($Headless,$UiSmokeTest,$UiBuildTest,$UiFailureTest) | Where-Object { $_.IsPresent }).Count -gt 1) { throw 'Choose one builder mode.' }
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$build=Join-Path $PSScriptRoot 'build.ps1'
$dist=Join-Path $root 'dist'
$verifiedMarker='BUILDER: verified development output'

function Confirm-BuildOutput {
    $dir=Get-Item -LiteralPath $dist
    if (!$dir.PSIsContainer -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Output directory is not a normal directory.' }
    $expected=@('BUILD-MANIFEST.json','Device-Readiness.ps1','Install-Preview.ps1','SHA256SUMS.txt','VAUMIS-Dev-Launcher.exe')
    $entries=@(Get-ChildItem -LiteralPath $dist -Force)
    if (@(Compare-Object -ReferenceObject $expected -DifferenceObject @($entries.Name) -CaseSensitive).Count -ne 0) { throw 'Output inventory differs from the expected five files.' }
    if (@($entries | Where-Object { $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) }).Count -ne 0) { throw 'Output contains an unexpected directory or link.' }
    $manifest=Get-Content -LiteralPath (Join-Path $dist 'BUILD-MANIFEST.json') -Raw | ConvertFrom-Json
    $hash=(Get-FileHash -LiteralPath (Join-Path $dist 'VAUMIS-Dev-Launcher.exe') -Algorithm SHA256).Hash.ToLowerInvariant()
    $record=(Get-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Raw).Trim()
    if ($manifest.product -cne 'VAUMIS Dev Launcher' -or $manifest.executable -cne 'VAUMIS-Dev-Launcher.exe' -or
        $manifest.channel -cne 'development-preview' -or $manifest.signed -isnot [bool] -or $manifest.signed -or
        $manifest.sha256 -cne $hash -or $record -cne ($hash+'  VAUMIS-Dev-Launcher.exe')) {
        throw 'Output provenance or checksum could not be verified.'
    }
    return $manifest
}

if ($Headless) {
    Push-Location -LiteralPath $root
    try {
        & $build
        $verified=Confirm-BuildOutput
        Write-Host ($verifiedMarker+' '+$verified.version+' SHA-256 '+$verified.sha256)
    } finally { Pop-Location }
    return
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$window=New-Object System.Windows.Forms.Form
$window.Text='VDL Builder'
$window.StartPosition='CenterScreen'
$window.Size=New-Object System.Drawing.Size(800,565)
$window.MinimumSize=New-Object System.Drawing.Size(615,410)
$window.Font=New-Object System.Drawing.Font('Segoe UI',10)
$window.BackColor=[Drawing.Color]::FromArgb(28,32,36)
$window.ForeColor=[Drawing.Color]::WhiteSmoke

$layout=New-Object System.Windows.Forms.TableLayoutPanel
$layout.Dock='Fill';$layout.ColumnCount=1;$layout.RowCount=4
$layout.Padding=New-Object System.Windows.Forms.Padding(18)
foreach($row in @(40,34,52)){[void]$layout.RowStyles.Add(([Windows.Forms.RowStyle]::new([Windows.Forms.SizeType]::Absolute,[single]$row)))}
[void]$layout.RowStyles.Add(([Windows.Forms.RowStyle]::new([Windows.Forms.SizeType]::Percent,[single]100)))
$window.Controls.Add($layout)
$title=New-Object System.Windows.Forms.Label
$title.Text='VDL Builder';$title.Dock='Fill'
$title.Font=New-Object System.Drawing.Font('Segoe UI Semibold',17)
$layout.Controls.Add($title,0,0)
$status=New-Object System.Windows.Forms.Label
$status.Text='Ready. Builds an unsigned development preview; never installs or publishes it.'
$status.Dock='Fill'
$layout.Controls.Add($status,0,1)
$actions=New-Object System.Windows.Forms.FlowLayoutPanel
$actions.Dock='Fill';$actions.WrapContents=$false
$layout.Controls.Add($actions,0,2)
$start=New-Object System.Windows.Forms.Button
$start.Text='Build launcher';$start.Size=New-Object System.Drawing.Size(150,34);$start.AccessibleName='Build launcher'
$open=New-Object System.Windows.Forms.Button
$open.Text='Open output';$open.Size=New-Object System.Drawing.Size(150,34);$open.AccessibleName='Open verified output';$open.Enabled=$false
foreach($button in @($start,$open)) {
    $button.FlatStyle='Flat'
    $button.BackColor=[Drawing.Color]::FromArgb(43,56,62)
    $button.ForeColor=[Drawing.Color]::WhiteSmoke
    $actions.Controls.Add($button)
}
$log=New-Object System.Windows.Forms.RichTextBox
$log.Dock='Fill';$log.ReadOnly=$true;$log.WordWrap=$false;$log.DetectUrls=$false
$log.BackColor=[Drawing.Color]::FromArgb(20,24,27);$log.ForeColor=[Drawing.Color]::WhiteSmoke
$log.Font=New-Object System.Drawing.Font('Consolas',10)
$log.AccessibleName='Build output log'
$layout.Controls.Add($log,0,3)
$timer=New-Object System.Windows.Forms.Timer
$timer.Interval=650
$state=@{Process=$null; Stdout=$null; Stderr=$null; LogDir=$null; Verified=$false; ExitCode=$null}
$hostExe=Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$entry=$PSCommandPath

function Show-BuildOutput {
    $latest=@()
    if ($state.Stdout -and (Test-Path -LiteralPath $state.Stdout)) {
        $latest+=@(Get-Content -LiteralPath $state.Stdout -Tail 70 -ErrorAction SilentlyContinue)
    }
    if ($state.Stderr -and (Test-Path -LiteralPath $state.Stderr)) {
        $errors=@(Get-Content -LiteralPath $state.Stderr -Tail 20 -ErrorAction SilentlyContinue)
        if ($errors.Count -gt 0) { $latest+=''; $latest+='Diagnostics:'; $latest+=$errors }
    }
    $result=$latest -join [Environment]::NewLine
    if ($result.Length -gt 24576) { $result=$result.Substring($result.Length-24576) }
    if ($log.Text -ne $result) { $log.Text=$result; $log.SelectionStart=$log.TextLength; $log.ScrollToCaret() }
}

$start.add_Click({
    if ($null -ne $state.Process) { return }
    $start.Enabled=$false;$open.Enabled=$false;$state.Verified=$false;$state.ExitCode=$null;$log.Clear()
    $status.Text='Building and running offline tests...'
    try {
        if (-not (Test-Path -LiteralPath $hostExe -PathType Leaf)) { throw 'Windows PowerShell is unavailable.' }
        $state.LogDir=Join-Path ([IO.Path]::GetTempPath()) ('VAUMIS-Builder-'+[guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $state.LogDir | Out-Null
        $state.Stdout=Join-Path $state.LogDir 'build.log'
        $state.Stderr=Join-Path $state.LogDir 'errors.log'
        $argsLine='-NoProfile -NonInteractive -File "'+$entry+'" -Headless'
        $state.Process=Start-Process -FilePath $hostExe -ArgumentList $argsLine -WorkingDirectory $root -WindowStyle Hidden -RedirectStandardOutput $state.Stdout -RedirectStandardError $state.Stderr -PassThru
        # Windows PowerShell can lose the exit code of a redirected child unless its handle is opened now.
        try { $null=$state.Process.Handle } catch { $log.Text='Process handle not available; successful completion will require an exit code.' }
        $timer.Start()
    } catch {
        $state.Process=$null;$start.Enabled=$true
        $status.Text='Could not start the build. No new output was verified.'
        $log.Text=$_.Exception.Message
    }
})

$timer.add_Tick({
    if ($null -eq $state.Process) { $timer.Stop(); return }
    Show-BuildOutput
    if (-not $state.Process.HasExited) { return }
    $timer.Stop()
    try {
        $state.Process.WaitForExit()
        $state.ExitCode=$state.Process.ExitCode
    } catch { $state.ExitCode=$null }
    finally { $state.Process.Dispose();$state.Process=$null }
    Show-BuildOutput
    $start.Enabled=$true;$open.Enabled=$false
    try {
        if ($null -eq $state.ExitCode) { throw 'Build process exit status was unavailable; no result was accepted.' }
        if ($state.ExitCode -ne 0) { throw ('Build process failed with exit code '+$state.ExitCode+'.') }
        if (-not (Select-String -LiteralPath $state.Stdout -SimpleMatch $verifiedMarker -Quiet)) {
            throw 'The completed build did not report verified output.'
        }
        $m=Confirm-BuildOutput
        $state.Verified=$true;$open.Enabled=$true
        $status.Text='Build '+$m.version+' verified. Unsigned development preview.'
    } catch {
        $status.Text='Build not verified. See the log; do not use old output as this build.'
        $log.AppendText([Environment]::NewLine+$_.Exception.Message)
    }
})

$open.add_Click({
    if (-not $state.Verified) { return }
    try {
        [void](Confirm-BuildOutput)
        $info=New-Object System.Diagnostics.ProcessStartInfo
        $info.FileName=$dist;$info.UseShellExecute=$true
        $child=[Diagnostics.Process]::Start($info)
        if($null -ne $child){$child.Dispose()}
    } catch {
        $state.Verified=$false;$open.Enabled=$false;$status.Text='Output is not available or no longer verifies.'
    }
})

$window.add_FormClosing({
    param($sender,$eventArgs)
    if ($null -ne $state.Process) {
        $eventArgs.Cancel=$true
        $status.Text='A build is in progress. The window can close when it finishes.'
    }
})

try {
    if ($UiSmokeTest) {
        $window.Show()
        [Windows.Forms.Application]::DoEvents()
        if (!$start.Visible -or !$start.Enabled -or !$open.Visible -or $open.Enabled -or !$log.ReadOnly -or $state.Process) {
            throw 'Builder window startup or initial safety state failed.'
        }
        $window.Close()
        Write-Host 'PASS: builder window opens without launching a build or enabling existing output.'
    } elseif ($UiBuildTest -or $UiFailureTest) {
        $held=$null;$prior=$null
        try {
            if ($UiFailureTest) {
                $prior=Confirm-BuildOutput
                $lock=Join-Path $root '.vaumis-build.lock'
                if (!(Test-Path -LiteralPath $lock -PathType Leaf) -or ((Get-Item -LiteralPath $lock -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Build lock fixture must be a normal existing file.' }
                $held=[IO.File]::Open($lock,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
            }
            $window.Show()
            [Windows.Forms.Application]::DoEvents()
            $start.PerformClick()
            if ($null -eq $state.Process) { throw 'Build button did not start its worker.' }
            $clock=[Diagnostics.Stopwatch]::StartNew()
            while ($null -ne $state.Process -and $clock.Elapsed.TotalMinutes -lt 6) {
                [Windows.Forms.Application]::DoEvents()
                Start-Sleep -Milliseconds 35
            }
            if ($null -ne $state.Process) { throw 'Builder verification timed out.' }
            Write-Host $log.Text
            if ($UiFailureTest) {
                $retained=Confirm-BuildOutput
                if ($null -eq $state.ExitCode -or $state.ExitCode -eq 0 -or $open.Enabled -or $state.Verified -or $retained.sha256 -cne $prior.sha256) {
                    throw 'Expected failed GUI build to leave prior output intact and disabled.'
                }
                Write-Host 'PASS: failed GUI build reports failure and leaves the previous verified output intact.'
            } else {
                if ($state.ExitCode -ne 0 -or !$state.Verified -or !$open.Enabled) {
                    throw 'Completed GUI build did not enable verified output.'
                }
                Write-Host 'PASS: Build button completed the real build and enabled verified output.'
            }
            $window.Close()
        } finally { if ($null -ne $held) { $held.Dispose() } }
    } else { [void]$window.ShowDialog() }
} finally { $timer.Dispose(); $window.Dispose() }
