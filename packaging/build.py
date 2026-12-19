"""Produce both self-contained win-x64 distributions on Windows or Linux."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
APP = ROOT / "src/SnowFlux"
OUT = ROOT / "artifacts"
EXE = OUT / "publish/SnowFlux.exe"
SETUP = OUT / "SnowFlux-Setup.exe"
PORTABLE = OUT / "SnowFlux-Portable.zip"


def notices():
    # Keep the runtime notices aligned with the actual SDK patch used by publish.
    assets = json.loads((APP / "obj/project.assets.json").read_text(encoding="utf-8-sig"))
    packs = assets["project"]["frameworks"]["net10.0"]["downloadDependencies"]
    pack = next(p for p in packs if p["name"] == "Microsoft.NETCore.App.Runtime.win-x64")
    version = pack["version"].strip("[]").split(",")[0]
    folders = [Path(base) / pack["name"].lower() / version for base in assets["packageFolders"]]
    runtime = next(folder for folder in folders if folder.is_dir())
    name = "THIRD-PARTY-NOTICES.txt"
    files = [ROOT / name, runtime / "LICENSE.TXT", runtime / "THIRD-PARTY-NOTICES.TXT"]
    (OUT / name).write_text("\n\n".join(f.read_text(encoding="utf-8-sig") for f in files), encoding="utf-8")
    return OUT / name


def build():
    compiler = shutil.which("makensis")
    if not compiler:
        base = Path(os.environ.get("ProgramFiles(x86)", "C:/Program Files (x86)"))
        compiler = base / "NSIS/makensis.exe"
        if not compiler.exists():
            raise SystemExit("Install NSIS 3 and put makensis on PATH.")
    subprocess.run(["dotnet", "publish", APP, "-c", "Release", "-p:PublishProfile=Windows"], check=True, cwd=ROOT)
    notice = notices()
    with ZipFile(PORTABLE, "w", ZIP_DEFLATED) as archive:
        archive.write(EXE, EXE.name)
        archive.write(notice, notice.name)
        archive.writestr("portable.flag", "Keep this file beside SnowFlux.exe to store preferences in ./data.\n")
    with ZipFile(PORTABLE) as archive:
        if archive.testzip() is not None or archive.read(EXE.name) != EXE.read_bytes():
            raise RuntimeError("Portable archive failed validation")
    subprocess.run([compiler, "setup.nsi"], cwd=ROOT / "packaging", check=True)
    lines = []
    for path in [SETUP, PORTABLE]:
        with path.open("rb") as binary:
            if path == SETUP and binary.read(2) != b"MZ":
                raise RuntimeError("NSIS did not produce an executable")
        lines.append(f"{hashlib.sha256(path.read_bytes()).hexdigest()}  {path.name}\n")
    (OUT / "SHA256SUMS.txt").write_text("".join(lines), encoding="ascii")
    print("".join(lines))


if __name__ == "__main__":
    build()
