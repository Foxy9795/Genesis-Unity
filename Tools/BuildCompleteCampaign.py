"""Bundle the locally built browser simulation and a Windows WebView2 host."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from urllib.request import urlopen
from zipfile import ZipFile

PROJECT = Path(__file__).resolve().parents[1]
VERSION = "1.0.4370.26"
SDK = f"microsoft.web.webview2.{VERSION}.nupkg"
URL = f"https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/{VERSION}/{SDK}"
PACKAGES = PROJECT / "Builds" / "Dependencies"
PACKAGE = PACKAGES / SDK
OUTPUT = PROJECT / "Assets" / "StreamingAssets" / "CompleteCampaign"

def prepare(web, reuse_dist):
    web = web.resolve()
    if not reuse_dist:
        npm = shutil.which("npm.cmd") or shutil.which("npm")
        if npm is None:
            raise RuntimeError("Install Node.js to rebuild the complete campaign.")
        subprocess.run([npm, "run", "build"], cwd=web, check=True)
    if not (web / "dist" / "index.html").is_file():
        raise FileNotFoundError(web / "dist" / "index.html")
    PACKAGES.mkdir(parents=True, exist_ok=True)
    if not PACKAGE.exists():
        temporary = PACKAGE.with_suffix(".download")
        with urlopen(URL, timeout=60) as response, temporary.open("wb") as out:
            shutil.copyfileobj(response, out)
        temporary.replace(PACKAGE)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUTPUT.parent, prefix="campaign-build-") as directory:
        stage = Path(directory) / "CompleteCampaign"
        stage.mkdir()
        with ZipFile(PACKAGE) as package:
            for name in ("Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll"):
                if name == "WebView2Loader.dll":
                    entry = "runtimes/win-x64/native/" + name
                else:
                    entry = "lib/net462/" + name
                (stage / name).write_bytes(package.read(entry))
            notices = [n for n in package.namelist() if "/" not in n and "license" in n.lower()]
            for notice in notices:
                (stage / ("WebView2-" + notice)).write_bytes(package.read(notice))
        framework = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET" / "Framework64" / "v4.0.30319"
        subprocess.run([
            str(framework / "csc.exe"), "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
            "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll",
            "/r:" + str(stage / "Microsoft.Web.WebView2.Core.dll"),
            "/r:" + str(stage / "Microsoft.Web.WebView2.WinForms.dll"),
            "/out:" + str(stage / "GenesisCampaignHost.exe"), str(PROJECT / "Tools/CompleteCampaign/Program.cs")
        ], check=True)
        shutil.copytree(web / "dist", stage / "Game")
        subprocess.run([sys.executable, str(web / "scripts/bundle_notices.py"), str(stage / "Game/Third-Party")], check=True)
        version = json.loads((web / "package.json").read_text(encoding="utf-8"))["version"]
        (stage / "version.txt").write_text(version + "\n", encoding="utf-8")
        backup = Path(directory) / "PreviousCampaign"
        if OUTPUT.exists():
            OUTPUT.rename(backup)
        try:
            stage.rename(OUTPUT)
        except OSError:
            if backup.exists():
                backup.rename(OUTPUT)
            raise
    print(f"Bundled Genesis {version} into {OUTPUT}")

if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--web-project", type=Path, default=PROJECT.parent / "Genesis")
    cli.add_argument("--reuse-dist", action="store_true")
    args = cli.parse_args()
    prepare(args.web_project, args.reuse_dist)
