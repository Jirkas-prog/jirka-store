"""Build the four .NET 8 single-file distributions without publishing anything.

The archives have a fixed entry order, timestamps, modes and ownership. Use the
same SDK, dependencies, Python and zlib for byte-for-byte reproduction. The
macOS signatures are local ad-hoc seals, not a Developer ID or notarization.
"""
import argparse
import gzip
import hashlib
import io
import os
import plistlib
import re
import shutil
import stat
import struct
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
APP = "JirkaStore"
TITLE = "Jirka Store"
BUNDLE_ID = "cz.jirkas.store"
RIDS = ("linux-x64", "linux-arm64", "osx-x64", "osx-arm64")
BUNDLE_MAGIC = bytes.fromhex("8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae")
RC_FILE = "apple-codesign-0.29.0-x86_64-pc-windows-msvc.zip"
RC_URL = "https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign%2F0.29.0/" + RC_FILE
RC_DIGEST = "54bb500e2da7a8de02fcae0f331d1cac6e6d7173b4281042ff9c528ba3159aaa"
DESKTOP = """[Desktop Entry]
Type=Application
Name=Jirka Store
Comment=Browse applications and tools
Comment[cs]=Procházejte aplikace a nástroje
Exec=JirkaStore
Icon=cz.jirkas.store
Terminal=false
Categories=Utility;
StartupNotify=true
""".encode()
LAUNCHER = "bin/" + APP
ICON = "share/icons/hicolor/256x256/apps/" + BUNDLE_ID + ".png"
SHORTCUT = "share/applications/" + BUNDLE_ID + ".desktop"
CONTENTS = TITLE + ".app/Contents/"
MAC_EXE = CONTENTS + "MacOS/" + APP
MAC_ICON = CONTENTS + "Resources/" + APP + ".icns"
PLIST = CONTENTS + "Info.plist"
SEAL = CONTENTS + "_CodeSignature/CodeResources"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(data):
    return hashlib.sha256(data).digest()


def archive_name(rid, version):
    platform, cpu = rid.split("-")
    return f"{APP}-Linux-{cpu}-{version}.tar.gz" if platform == "linux" else f"{APP}-macOS-{cpu}-{version}.zip"


def icons():
    # Keep the existing application artwork without raster re-encoding.
    small = (ROOT / "assets/store.png").read_bytes()
    large = (ROOT / "src/Store.Windows/DockAssets/icons/jirka-store-windows.png").read_bytes()
    for data, size in ((small, 64), (large, 256)):
        require(data.startswith(b"\x89PNG\r\n\x1a\n") and struct.unpack_from(">II", data, 16) == (size, size), "Unexpected store icon dimensions")
    chunks = b"".join(struct.pack(">4sI", k, len(png) + 8) + png
                      for k, png in ((b"icp6", small), (b"ic12", small), (b"ic08", large), (b"ic13", large)))
    return large, b"icns" + struct.pack(">I", len(chunks) + 8) + chunks


def validate_executable(binary, rid, runtime):
    """Check OS, CPU, .NET bundle header and the actual embedded runtime pin."""
    arm = rid.endswith("-arm64")
    if rid.startswith("linux"):
        require(binary.startswith(b"\x7fELF\x02\x01") and struct.unpack_from("<H", binary, 18)[0] == (183 if arm else 62),
                "Linux binary has the wrong format or architecture")
    else:
        require(struct.unpack_from("<4I", binary)[:2] == (0xfeedfacf, 0x0100000c if arm else 0x01000007)
                and struct.unpack_from("<I", binary, 12)[0] == 2, "Unexpected Mach-O architecture or type")
    marker = binary.find(BUNDLE_MAGIC)
    require(marker >= 8, "Missing .NET single-file marker")
    header, = struct.unpack_from("<Q", binary, marker - 8)
    major, minor, count = struct.unpack_from("<III", binary, header)
    require((major, minor) == (6, 0) and count > 0, "Invalid .NET 8 bundle header")
    name_length = binary[header + 12]
    require(0 < name_length < 128, "Unexpected .NET bundle ID")
    entries = header + 13 + name_length
    _, _, offset, length, _ = struct.unpack_from("<5Q", binary, entries)
    require(0 < length < 1024 * 1024 and offset + length <= header, "Missing bundled runtime configuration")
    options = json.loads(binary[offset:offset + length])["runtimeOptions"]
    require(options.get("tfm") == "net8.0" and any(
        item["name"] == "Microsoft.NETCore.App" and item["version"] == runtime
        for item in options.get("includedFrameworks", ())), "Unexpected .NET runtime version")


def verify_adhoc(binary, info, resources, icon):
    """Check Mach-O CodeDirectory page hashes and seal the plist and application icon."""
    pos, start, size = 32, 0, 0
    commands, command_bytes = struct.unpack_from("<2I", binary, 16)
    for _ in range(commands):
        cmd, step = struct.unpack_from("<2I", binary, pos)
        require(8 <= step <= 32 + command_bytes - pos, "Invalid Mach-O command")
        if cmd == 0x1d:  # LC_CODE_SIGNATURE
            start, size = struct.unpack_from("<2I", binary, pos + 8)
        pos += step
    require(start > pos and size and start + size <= len(binary), "Missing Mach-O signature")
    signature = binary[start:start + size]
    magic, length, entries = struct.unpack_from(">3I", signature)
    require(magic == 0xfade0cc0 and length <= size and 0 < entries < 64, "Invalid signature envelope")
    slots = dict(struct.unpack_from(">2I", signature, 12 + i * 8) for i in range(entries))
    cd = signature[slots[0]:]
    magic, length, _, flags, hashes, ident, special, pages, limit, width, algorithm, _, shift = struct.unpack_from(">9I4B", cd)
    require(magic == 0xfade0c02 and flags & 2 and cd[ident:].split(b"\0", 1)[0] == BUNDLE_ID.encode(),
            "Missing ad-hoc application identity")
    require((width, algorithm) == (32, 2) and 12 <= shift <= 16 and special >= 3 and limit == start,
            "Unsupported or incomplete CodeDirectory")
    stride = 1 << shift
    require(pages == (limit + stride - 1) // stride and special * width <= hashes and
            hashes + pages * width <= length <= len(cd), "Invalid CodeDirectory extent")
    for i in range(pages):
        block = binary[i * stride:min(limit, (i + 1) * stride)]
        require(digest(block) == cd[hashes + i * width:hashes + (i + 1) * width], "Signed executable page differs")
    for slot, data in ((1, info), (3, resources)):
        require(digest(data) == cd[hashes - slot * width:hashes - (slot - 1) * width], "Mac metadata seal differs")
    sealed = plistlib.loads(resources)["files2"]
    require(sealed["Resources/JirkaStore.icns"]["hash2"] == digest(icon), "Mac icon seal differs")


def package_linux(target, binary, icon):
    with target.open("xb") as file, gzip.GzipFile(filename="", mode="wb", fileobj=file, mtime=0, compresslevel=6) as gz:
        with tarfile.open(fileobj=gz, mode="w", format=tarfile.USTAR_FORMAT) as tar:
            for name, mode, data in ((LAUNCHER, 0o755, binary), (ICON, 0o644, icon), (SHORTCUT, 0o644, DESKTOP)):
                entry = tarfile.TarInfo(name)
                entry.mode, entry.size, entry.mtime = mode, len(data), 0
                tar.addfile(entry, io.BytesIO(data))


def package_mac(target, binary, icon, version, signer, folder, env):
    contents = folder / CONTENTS
    plist = {
        "CFBundleName": TITLE, "CFBundleDisplayName": TITLE, "CFBundleExecutable": APP,
        "CFBundleIdentifier": BUNDLE_ID, "CFBundleIconFile": APP + ".icns",
        "CFBundleVersion": version, "CFBundleShortVersionString": version,
        "CFBundleInfoDictionaryVersion": "6.0", "CFBundlePackageType": "APPL",
        "CFBundleDevelopmentRegion": "cs", "CFBundleLocalizations": ["cs", "en"],
        "CFBundleSupportedPlatforms": ["MacOSX"], "NSHighResolutionCapable": True,
        "NSPrincipalClass": "NSApplication", "LSApplicationCategoryType": "public.app-category.utilities"
    }
    for path, data in ((MAC_EXE, binary), (MAC_ICON, icon), (PLIST, plistlib.dumps(plist))):
        dest = folder / path
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(data)
    if os.name != "nt":
        (folder / MAC_EXE).chmod(0o755)
    app = contents.parent
    if signer:
        subprocess.run([str(signer), "sign", "-C", "/dev/null", "--timestamp-url", "none", "--digest", "sha256", str(app)],
                       cwd=folder, env=env, check=True)
    else:
        subprocess.run(["/usr/bin/codesign", "--force", "--sign", "-", "--timestamp=none", "--identifier", BUNDLE_ID, str(app)],
                       cwd=folder, env=env, check=True)
    if sys.platform == "darwin":
        subprocess.run(["/usr/bin/codesign", "--verify", "--strict", "--verbose=2", str(app)], check=True)
    signed = (folder / MAC_EXE).read_bytes()
    require(signed[16384:len(binary)] == binary[16384:], "Signing changed the .NET payload")
    with zipfile.ZipFile(target, "x", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for name in sorted((PLIST, MAC_EXE, MAC_ICON, SEAL)):
            entry = zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0))
            entry.create_system = 3
            entry.external_attr = (stat.S_IFREG | (0o755 if name == MAC_EXE else 0o644)) << 16
            archive.writestr(entry, (folder / name).read_bytes(), compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)


def verify_archive(path, rid, version, runtime):
    png, icns = icons()
    if rid.startswith("linux"):
        with tarfile.open(path, "r:gz") as tar:
            require(sorted(tar.getnames()) == sorted((LAUNCHER, SHORTCUT, ICON)), "Unexpected Linux archive member")
            for item in tar.getmembers():
                require(item.isfile() and item.mode == (0o755 if item.name == LAUNCHER else 0o644), "Incorrect tar mode")
            require(tar.extractfile(ICON).read() == png and tar.extractfile(SHORTCUT).read() == DESKTOP, "Incorrect .desktop or icon")
            binary = tar.extractfile(LAUNCHER).read()
    else:
        with zipfile.ZipFile(path) as archive:
            require(sorted(archive.namelist()) == sorted((MAC_EXE, PLIST, MAC_ICON, SEAL)), "Unexpected app bundle member")
            for entry in archive.infolist():
                mode = entry.external_attr >> 16
                require(entry.create_system == 3 and stat.S_ISREG(mode) and stat.S_IMODE(mode) == (0o755 if entry.filename == MAC_EXE else 0o644),
                        "Incorrect ZIP Unix metadata")
            binary, info = archive.read(MAC_EXE), archive.read(PLIST)
            plist = plistlib.loads(info)
            require(plist["CFBundleExecutable"] == APP and plist["CFBundleIdentifier"] == BUNDLE_ID
                    and plist["CFBundleVersion"] == plist["CFBundleShortVersionString"] == version
                    and plist["CFBundleIconFile"] == APP + ".icns" and archive.read(MAC_ICON) == icns, "Incorrect macOS bundle metadata")
            verify_adhoc(binary, info, archive.read(SEAL), icns)
    validate_executable(binary, rid, runtime)
    return digest(path.read_bytes()).hex() + "  " + path.name + "\n"


def signer_path(args, work):
    if args.codesign:
        tool = args.codesign.resolve()
        require(tool.is_file(), "Cannot find the specified rcodesign executable")
        return tool
    if sys.platform == "darwin":
        return None
    if os.name != "nt":
        raise ValueError("Provide --codesign with the path to rcodesign on this host")
    archive = work / RC_FILE
    if not archive.is_file():
        require(not args.offline, "Offline mode requires a cached rcodesign archive or --codesign")
        print("Downloading pinned apple-codesign 0.29.0 from its official release...", flush=True)
        with urllib.request.urlopen(RC_URL, timeout=90) as response:
            payload = response.read(16 * 1024 * 1024)
        require(digest(payload).hex() == RC_DIGEST, "rcodesign download SHA-256 mismatch")
        archive.write_bytes(payload)
    require(digest(archive.read_bytes()).hex() == RC_DIGEST, "Cached rcodesign SHA-256 mismatch")
    with zipfile.ZipFile(archive) as source:
        entries = [item for item in source.infolist() if item.filename.split("/")[-1] == "rcodesign.exe"]
        require(len(entries) == 1, "Unexpected rcodesign package layout")
        tool = work / "rcodesign.exe"
        tool.write_bytes(source.read(entries[0]))
    return tool


def publish(args, rid, work, destination, env):
    properties = (
        "PublishSingleFile=true", "IncludeNativeLibrariesForSelfExtract=true", "EnableCompressionInSingleFile=true",
        "PublishTrimmed=false", "PublishReadyToRun=false", "EnableMacOSCodeSign=false", "UseSharedCompilation=false",
        "IncludeSourceRevisionInInformationalVersion=false", "GenerateRepositoryUrlAttribute=false",
        "EnableSourceControlManagerQueries=false", "DebugType=none", "DebugSymbols=false", "Deterministic=true",
        "NuGetAudit=false", "RuntimeFrameworkVersion=" + args.runtime,
        "RestoreSources=" + (str(work / "packages") if args.offline else "https://api.nuget.org/v3/index.json"),
    )
    if rid.startswith("osx"):
        # Avalonia ships universal (fat Mach-O) dylibs. The .NET 8 bundler
        # otherwise leaves all three alongside the apphost on a Windows build.
        properties += ("IncludeAllContentForSelfExtract=true",)
    command = ["dotnet", "publish", str(args.project), "-c", "Release", "-r", rid, "--self-contained", "true",
               "--artifacts-path", str(work / "artifacts" / rid), "--nologo", "--disable-build-servers",
               "-v:q", "-o", str(destination)] + ["-p:" + item for item in properties]
    subprocess.run(command, cwd=args.project.parent, env=env, check=True)
    require([p.name for p in destination.iterdir()] == [APP], "Expected exactly one self-contained executable")
    binary = (destination / APP).read_bytes()
    validate_executable(binary, rid, args.runtime)
    return binary


def verify_all(directory, version, runtime):
    expected = []
    for rid in RIDS:
        path = directory / archive_name(rid, version)
        expected.append(verify_archive(path, rid, version, runtime))
        print("Verified", path.name, flush=True)
    require((directory / "SHA256SUMS.txt").read_bytes() == "".join(expected).encode("ascii"), "Release SHA-256 manifest mismatch")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=ROOT / "src/Store.Unix/Store.Unix.csproj")
    parser.add_argument("--runtime", default="8.0.34")
    parser.add_argument("--output", type=Path)
    parser.add_argument("--work", type=Path)
    parser.add_argument("--codesign", type=Path)
    parser.add_argument("--offline", action="store_true")
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()
    require(re.fullmatch(r"8\.0\.\d+", args.runtime), "Use a stable .NET 8 patch release")
    args.project = args.project.resolve()
    project = ET.parse(args.project).getroot()
    version = project.findtext("./PropertyGroup/Version", "")
    require(re.fullmatch(r"\d+\.\d+\.\d+", version) and project.findtext("./PropertyGroup/AssemblyName") == APP,
            "Expected JirkaStore and a three-component project version")
    output = (args.output or ROOT / "dist/unix" / version).resolve()
    if args.verify_only:
        verify_all(output, version, args.runtime)
        return
    work = (args.work or ROOT / "dist/unix/.build").resolve()
    require(work != output and output not in work.parents, "Build cache must be outside the release folder")
    work.mkdir(parents=True, exist_ok=True)
    output.parent.mkdir(parents=True, exist_ok=True)
    require(not output.exists() or (output.is_dir() and not any(output.iterdir())),
            "Release folder already contains files. Verify it or choose a separate output directory")
    signer = signer_path(args, work)
    env = {k: v for k, v in os.environ.items() if not k.upper().startswith("RCODESIGN_")}
    env.update(DOTNET_CLI_HOME=str(work / "cli"), NUGET_PACKAGES=str(work / "packages"),
               NUGET_HTTP_CACHE_PATH=str(work / "nuget-http"), DOTNET_NOLOGO="1",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_GENERATE_ASPNET_CERTIFICATE="false",
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true", TEMP=str(work), TMP=str(work))
    png, icns = icons()
    with tempfile.TemporaryDirectory(prefix=".store-unix-", dir=output.parent) as temp:
        stage = Path(temp)
        result = stage / "release"
        result.mkdir()
        checksums = []
        for rid in RIDS:
            print("Building", rid, "runtime", args.runtime, flush=True)
            folder = stage / rid
            folder.mkdir()
            binary = publish(args, rid, work, folder / "publish", env)
            archive = result / archive_name(rid, version)
            if rid.startswith("linux"):
                package_linux(archive, binary, png)
            else:
                package_mac(archive, binary, icns, version, signer, folder, env)
            checksums.append(verify_archive(archive, rid, version, args.runtime))
            print("Verified", archive.name, flush=True)
        (result / "SHA256SUMS.txt").write_bytes("".join(checksums).encode("ascii"))
        if output.is_dir() and not any(output.iterdir()):
            output.rmdir()
        result.rename(output)
    print("All four archives and SHA256SUMS.txt are ready in", output)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, struct.error, subprocess.CalledProcessError, zipfile.BadZipFile, tarfile.TarError) as error:
        sys.exit("Packaging stopped: " + str(error))
