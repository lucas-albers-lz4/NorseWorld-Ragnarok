"""Build .NET 11 once and stage private copies for the existing validation drivers."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "project/net11"


def build(directory, desktop=False):
    subprocess.run([ROOT / "dev_info/ensure-sibling-libs.sh"], check=True)
    if not shutil.which("dotnet"):
        sdk = os.environ.setdefault("DOTNET_ROOT", str(Path.home() / ".local/share/nwr-dotnet/11.0.101"))
        os.environ["PATH"] = sdk + os.pathsep + os.environ["PATH"]
    if not shutil.which("dotnet"):
        raise RuntimeError("Add the .NET 11 SDK to PATH. See dev_info/net11.md.")
    artifacts = directory / "artifacts"
    binaries = directory / "net11"
    binaries.mkdir(parents=True, exist_ok=True)
    print("Building .NET 11 with SDK", subprocess.check_output(
        ["dotnet", "--version"], cwd=PROJECT, text=True).strip(), flush=True)
    projects = ("NWR",) if desktop else ("NWR.Tests", "NWR.Harness")
    rebuild = ["--no-incremental"] if os.environ.get("NWR_FORCE_BUILD") == "1" else []
    for name in projects:
        subprocess.run(["dotnet", "build", "--disable-build-servers", f"{name}/{name}.csproj", "-c", "Release",
                        "--artifacts-path", str(artifacts), "-m:1", "-v:minimal",
                        "-p:UseSharedCompilation=false", *rebuild], cwd=PROJECT, check=True)
        output = artifacts / "bin" / name / "release"
        for file in output.iterdir():
            if file.suffix in (".dll", ".json", ".pdb"):
                shutil.copy2(file, binaries)
    for name in set(projects) | {"NWR"}:
        if not (binaries / (name + ".runtimeconfig.json")).is_file():
            raise RuntimeError(f"Missing .NET runtime configuration for {name}")
    return binaries


def enable(directory):
    # Child Xvfb sessions inherit the path. Each session copies the binaries
    # before starting so neither saves nor the loaded assemblies are shared.
    os.environ["_NWR_NET11_BIN"] = str(build(directory))


def stage(game):
    shutil.copytree(os.environ["_NWR_NET11_BIN"], game, dirs_exist_ok=True)


def test_command():
    return ["dotnet", "NWR.Tests.dll"]


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--desktop", action="store_true")
    args = parser.parse_args()
    output = build(PROJECT / "bin" / ("desktop" if args.desktop else "tests"), args.desktop)
    for file in output.iterdir():
        shutil.copy2(file, ROOT)
