from pathlib import Path
root = Path(__file__).resolve().parents[1]
required = ["src/Dashboard.cs", "src/core/RouteSessionGuard.cs", "src/core/CliPathGuard.cs", "src/core/RouteProfile.cs", "src/core/DiagnosticRunner.cs", "scripts/build.ps1", "tests/RouteProfileTests.cs"]
for name in required:
    assert (root / name).is_file(), name
source = "\n".join((root / p).read_text(encoding="utf-8-sig") for p in required if p.endswith(".cs"))
windows_ci = (root / ".github/workflows/windows-ci.yml").read_text(encoding="utf-8-sig")
assert "-ExpectedSha256 $hash -RunSelfTest" not in windows_ci, "CI readiness inventory must not repeat installed-copy self-test"
assert "Check clean development deliverable inventory" in windows_ci, "CI must reject extra package files"
assert "          path: dist/\n" not in windows_ci, "never upload the whole development directory"

build_script = (root / "scripts/build.ps1").read_text(encoding="utf-8-sig")
install_test = (root / "tests/InstallPreview.Tests.ps1").read_text(encoding="utf-8-sig")
validation_script = (root / "scripts/Validate-Development.ps1").read_text(encoding="utf-8-sig")
assert "internal static readonly string Source" in build_script and "internal const string Source" not in build_script, "local source identity must not produce unreachable C# code"
assert "Start-Process -FilePath $temp -ArgumentList '--self-test'" not in build_script, "candidate self-test must not be duplicated"
assert "Start-Process -FilePath $target -ArgumentList '--self-test'" in install_test, "hash-verified installed copy must run the full self-test"
assert "-ExpectedSha256 $hash -RunSelfTest" not in validation_script, "readiness inventory must not run a third full self-test"
assert "$readiness.LauncherSelfTest -ne 'Not executed'" in validation_script, "readiness inventory must remain read-only"
for forbidden in ["ServerCertificateValidationCallback =", "EnvironmentVariableTarget.User", "EnvironmentVariableTarget.Machine", "danger-full-access"]:
    assert forbidden not in source, forbidden
print("PASS: source inventory and selected forbidden-pattern checks; not a security audit")

# The approved dark-backed icon and sidebar share the exact source.
# Check the dark tile, thin silver outline, transparent rounded corners and all four arrow colors.
import sys
sys.path.insert(0,str(root/"scripts"))
from build_icon import read_source, dib, SIZES
assert (root/"assets/launcher-icon.svg").read_bytes()==(root/"assets/launcher-symbol.svg").read_bytes()
shapes=read_source()
assert shapes==read_source("launcher-symbol.svg")
for size in (16,32,48,256):
    raw=dib(size,shapes)
    def pixel(x,y):
        i=40+((size-1-y)*size+x)*4
        b,g,r,a=raw[i:i+4]
        return r,g,b,a
    # At 16px the rounded corner intersects a fraction of the corner pixel.
    # Preserve antialiasing rather than requiring an artificially hard cutout.
    corner_limit=64 if size==16 else 0
    assert all(pixel(x,y)[3]<=corner_limit for x,y in ((0,0),(size-1,0),(0,size-1),(size-1,size-1)))
    assert pixel(size//2,size//2)==(26,28,32,255)
    assert pixel(size//2,max(1,size//16))==(26,28,32,255)
    # The silver frame touches all four straight edges, with no extra padding.
    edges=[pixel(size//2,0),pixel(size//2,size-1),pixel(0,size//2),pixel(size-1,size//2)]
    assert all(r>40 and g>42 and b>46 and a==255 for r,g,b,a in edges)
    if size==256:
        assert all(p==(191,196,203,255) for p in edges)
        assert pixel(size//2,1)==(191,196,203,255)
        assert pixel(size//2,3)==(26,28,32,255)
    colors=[pixel(x,y) for y in range(size) for x in range(size)]
    assert any(r>200 and g<115 and b<110 and a>=96 for r,g,b,a in colors)
    assert any(r>200 and 115<=g<185 and b<100 and a>=96 for r,g,b,a in colors)
    assert any(r>200 and g>=185 and b<120 and a>=96 for r,g,b,a in colors)
    assert any(r<110 and g>155 and b<160 and a>=96 for r,g,b,a in colors)
assert SIZES==(16,20,24,32,40,48,64,128,256)
print("PASS: edge-to-edge silver-framed four-color icon raster regression")
