"""Build .NET 11 once and stage private copies for the existing validation drivers."""
import os
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "project/net11"


def build(directory):
    subprocess.run([ROOT / "dev_info/ensure-sibling-libs.sh"], check=True)
    if not shutil.which("dotnet"):
        raise RuntimeError("Add the .NET 11 SDK to PATH. See dev_info/net11.md.")
    artifacts = directory / "artifacts"
    binaries = directory / "net11"
    binaries.mkdir()
    print("Building .NET 11 with SDK", subprocess.check_output(
        ["dotnet", "--version"], cwd=PROJECT, text=True).strip(), flush=True)
    for name in ("NWR.Tests", "NWR.Harness"):
        subprocess.run(["dotnet", "build", "--disable-build-servers", f"{name}/{name}.csproj", "-c", "Release",
                        "--artifacts-path", str(artifacts), "-m:1", "-v:minimal",
                        "-p:UseSharedCompilation=false"], cwd=PROJECT, check=True)
        output = artifacts / "bin" / name / "release"
        for file in output.iterdir():
            if file.suffix in (".dll", ".json", ".pdb"):
                shutil.copy2(file, binaries)
    for name in ("NWR", "NWR.Tests", "NWR.Harness"):
        if not (binaries / (name + ".runtimeconfig.json")).is_file():
            raise RuntimeError(f"Missing .NET runtime configuration for {name}")
    return binaries


def enable(directory):
    # Child Xvfb sessions inherit the path. Each session copies the binaries
    # before starting so neither saves nor the loaded assemblies are shared.
    os.environ["_NWR_NET11_BIN"] = str(build(directory))


def active():
    return bool(os.environ.get("_NWR_NET11_BIN"))


def stage(game):
    shutil.copytree(os.environ["_NWR_NET11_BIN"], game, dirs_exist_ok=True)


def test_command():
    return ["dotnet", "NWR.Tests.dll"] if active() else ["mono", "NWR.Tests.exe"]
