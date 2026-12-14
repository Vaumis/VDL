# Preview packaging and release integrity

The Windows CI artifact contains the unsigned executable, SHA256SUMS.txt, BUILD-MANIFEST.json and Install-Preview.ps1. The installer is explicitly opt-in: it requires the independently obtained expected executable SHA-256 (printed in the corresponding CI log), installs by full hash in the current user's local application data, and optionally creates a Start menu shortcut. It never requests elevation, changes global proxy settings, launches the executable, reads credentials, or downloads an update. Previous versions remain available. No registry or startup entry is created. To remove an installed preview, delete only its own version directory and shortcut while it is closed; preferences are retained separately.

The checksum detects mismatches against a separately trusted value; neither a checksum nor the unsigned manifest authenticates the publisher. Review the installer source, the build log and artifact provenance independently. Do not disable Windows security. Installer tests use an isolated temporary directory and a synthetic upgrade payload that is never executed. A trusted signed release and automatic update mechanism remain separate, uncompleted gates.

Manual preview install from an extracted, reviewed package in an authorized PowerShell environment:
```powershell
.\Install-Preview.ps1 -ExpectedSha256 '<64 hex characters from verified CI log>' -CreateShortcut
```
