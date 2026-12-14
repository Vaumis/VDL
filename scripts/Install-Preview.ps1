[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedSha256,
    [string]$PackageDirectory = $PSScriptRoot,
    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'VAUMIS\DevLauncher\versions'),
    [switch]$CreateShortcut,
    [string]$ShortcutDirectory = [Environment]::GetFolderPath('Programs')
)
$ErrorActionPreference = 'Stop'
$ExpectedSha256 = $ExpectedSha256.ToLowerInvariant()
$source = Join-Path $PackageDirectory 'VAUMIS-Dev-Launcher.exe'
function Assert-Hash([string]$Path) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw 'Required executable missing' }
    $hash = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $ExpectedSha256) { throw 'Executable SHA-256 mismatch; installation refused' }
}
# Expected hash must come from an independently trusted build record.
# A matching checksum is NOT a digital signature or publisher verification.
Assert-Hash $source
$root = [IO.Path]::GetFullPath($InstallRoot)
$version = Join-Path $root $ExpectedSha256
$target = Join-Path $version 'VAUMIS-Dev-Launcher.exe'
New-Item -ItemType Directory -Force -Path $version | Out-Null
if (Test-Path -LiteralPath $target) {
    Assert-Hash $target
} else {
    $temp = Join-Path $version ([guid]::NewGuid().ToString('N') + '.tmp')
    try {
        Copy-Item -LiteralPath $source -Destination $temp
        Assert-Hash $temp
        [IO.File]::Move($temp,$target)
    } finally { Remove-Item -LiteralPath $temp -ErrorAction SilentlyContinue }
}
Assert-Hash $target
if ($CreateShortcut) {
    New-Item -ItemType Directory -Force -Path $ShortcutDirectory | Out-Null
    $link = Join-Path $ShortcutDirectory 'VDL.lnk'
    $tempLink = Join-Path $ShortcutDirectory ('VAUMIS-' + [guid]::NewGuid().ToString('N') + '.lnk')
    $shell = New-Object -ComObject WScript.Shell
    try {
        if (Test-Path -LiteralPath $link) {
            $existing = $shell.CreateShortcut($link)
            try {
                $oldTarget = $existing.TargetPath
                if ([string]::IsNullOrWhiteSpace($oldTarget) -or ![IO.Path]::IsPathRooted($oldTarget)) { throw 'Existing shortcut is not managed by VAUMIS' }
                $oldFull = [IO.Path]::GetFullPath($oldTarget)
                $oldVersion = [IO.Path]::GetDirectoryName($oldFull)
                if ([IO.Path]::GetFileName($oldFull) -ne 'VAUMIS-Dev-Launcher.exe' -or
                    [IO.Path]::GetFileName($oldVersion) -notmatch '^[0-9a-fA-F]{64}$' -or
                    [IO.Path]::GetDirectoryName($oldVersion).TrimEnd('\') -ne $root.TrimEnd('\')) { throw 'Existing shortcut points outside managed installation' }
            } finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($existing) }
        }
        $shortcut = $shell.CreateShortcut($tempLink)
        try {
            $shortcut.TargetPath = $target
            $shortcut.WorkingDirectory = $version
            $shortcut.IconLocation = "$target,0"
            $shortcut.Description = 'VDL (unsigned development preview)'
            $shortcut.Save()
        } finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shortcut) }
        $saved = $shell.CreateShortcut($tempLink)
        try {
            $icon = $saved.IconLocation
            $comma = $icon.LastIndexOf(',')
            if ($saved.TargetPath -ne $target -or $comma -le 0 -or
                $icon.Substring(0,$comma).Trim().Trim('"') -ne $target -or
                $icon.Substring($comma+1).Trim() -ne '0') { throw 'Shortcut target or icon verification failed' }
        } finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($saved) }
        if (Test-Path -LiteralPath $link) {
            # Windows PowerShell can coerce a null string argument to an empty path.
            $backup = Join-Path $ShortcutDirectory ('VAUMIS-' + [guid]::NewGuid().ToString('N') + '.backup.lnk')
            [IO.File]::Replace($tempLink,$link,$backup)
            Remove-Item -LiteralPath $backup -ErrorAction SilentlyContinue
        }
        else { [IO.File]::Move($tempLink,$link) }
    } finally {
        Remove-Item -LiteralPath $tempLink -ErrorAction SilentlyContinue
        [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell)
    }
}
Write-Output $target
