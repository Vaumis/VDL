from pathlib import Path
root = Path(__file__).resolve().parents[1]
required = ["src/Dashboard.cs", "src/core/RouteSessionGuard.cs", "src/core/CliPathGuard.cs", "src/core/RouteProfile.cs", "src/core/DiagnosticRunner.cs", "scripts/build.ps1", "tests/RouteProfileTests.cs"]
for name in required:
    assert (root / name).is_file(), name
source = "\n".join((root / p).read_text(encoding="utf-8-sig") for p in required if p.endswith(".cs"))
for forbidden in ["ServerCertificateValidationCallback =", "EnvironmentVariableTarget.User", "EnvironmentVariableTarget.Machine", "danger-full-access"]:
    assert forbidden not in source, forbidden
print("PASS: source inventory and selected forbidden-pattern checks; not a security audit")
