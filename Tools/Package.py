"""Archive the verified Windows player and the Unity source project."""
import argparse
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

project=Path(__file__).resolve().parents[1]
parent=project.parent
cli=argparse.ArgumentParser(description=__doc__)
cli.add_argument("--build",type=Path,default=project/"Builds"/"Windows")
cli.add_argument("--proof",type=Path,default=project/"Builds"/"ReleaseSmoke")
cli.add_argument("--campaign-proof",type=Path)
cli.add_argument("--suffix",default="")
options=cli.parse_args()
build=options.build
if not (build/"Genesis.exe").exists():
    raise FileNotFoundError(build/"Genesis.exe")
proof=options.proof
if not (proof/"smoke.json").exists():
    raise FileNotFoundError(proof/"smoke.json")
def archive(name, entries, required):
    paths=dict(entries)
    staging=parent/(name+".incomplete")
    final=parent/(name+".zip")
    with ZipFile(staging,"x",ZIP_DEFLATED,compresslevel=5) as bundle:
        for location, file in sorted(paths.items()):
            bundle.write(file,location)
    with ZipFile(staging) as bundle:
        assert bundle.testzip() is None
        assert set(required)<=set(bundle.namelist())
    staging.replace(final)
    print(f"{final} ({final.stat().st_size:,} bytes, {len(paths)} files)")

windows=[("Genesis Windows/"+f.relative_to(build).as_posix(),f) for f in build.rglob("*") if f.is_file()]
windows.append(("Genesis Windows/README.md",project/"README.md"))
windows.append(("Genesis Windows/START HERE.txt",project/"Tools/START HERE.txt"))
for name in ("main-menu.png","ground-level.png","settlement.png","flood-and-cyclone.png","river-valley.png","world-atlas.png","what-if.png","pause-menu.png","river-trader.png","smoke.json"):
    windows.append(("Genesis Windows/Preview/"+name,proof/name))
draft=proof/"conquest-draft.png"
if draft.is_file():
    windows.append(("Genesis Windows/Preview/"+draft.name,draft))
if options.campaign_proof:
    for name in ("complete-atlas.png","complete-what-if.png","complete-campaign.json"):
        windows.append(("Genesis Windows/Preview/"+name,options.campaign_proof/name))
    for name in ("complete-fullscreen.png","complete-reedwatch.png"):
        screenshot=options.campaign_proof/name
        if screenshot.is_file():
            windows.append(("Genesis Windows/Preview/"+name,screenshot))
campaign_payload="Genesis Windows/Genesis_Data/StreamingAssets/CompleteCampaign/"
if any(name.startswith(campaign_payload) and name.endswith("/genesis-ambient.wav") for name, _ in windows):
    raise ValueError("The Complete Campaign still contains the removed background soundtrack.")
archive("Genesis-Unity-Windows"+options.suffix,windows,["Genesis Windows/Genesis.exe","Genesis Windows/UnityPlayer.dll",
    campaign_payload+"GenesisCampaignHost.exe",campaign_payload+"Game/index.html",campaign_payload+"Game/Third-Party/DEPENDENCIES.txt"])

source=[]
for folder in ("Assets","Packages","ProjectSettings","Tools"):
    source.extend(("Genesis Unity/"+f.relative_to(project).as_posix(),f)
                  for f in (project/folder).rglob("*") if f.is_file() and "__pycache__" not in f.parts)
source.extend(("Genesis Unity/"+name,project/name) for name in ("README.md",".gitignore"))
archive("Genesis-Unity-Project"+options.suffix,source,["Genesis Unity/ProjectSettings/ProjectVersion.txt","Genesis Unity/Assets/Genesis/Genesis.unity"])
