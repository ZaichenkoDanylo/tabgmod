#!/usr/bin/env python3
"""Put a version of the mod into the update folder that the program reads.

  publish.py --package HungerGames.zip --version 3.1.0 --notes "Нова карта" --out update
             [--updater HungerGames-TABG.exe --updater-version 1.0.1]

The package is a zip or folder with client/ and server/, each laid out like the folder it goes to.
"""
import argparse, hashlib, json, pathlib, sys, zipfile


def read_package(path):
    files = {}
    if path.is_dir():
        for f in sorted(path.rglob("*")):
            if f.is_file():
                files[f.relative_to(path).as_posix()] = f.read_bytes()
    else:
        with zipfile.ZipFile(path) as z:
            for info in z.infolist():
                if not info.is_dir():
                    files[info.filename] = z.read(info)
    sides = {"client": {}, "server": {}}
    for name, data in files.items():
        side, _, rest = name.partition("/")
        if side not in sides:
            continue
        if rest.startswith("BepInEx/config/") or not rest.startswith("BepInEx/"):
            print("left out, updates don't touch it:", name)
            continue
        sides[side][rest] = data
    for side, dll in (("client", "HungerGames.Client.dll"), ("server", "HungerGames.Server.dll")):
        if "BepInEx/plugins/" + dll not in sides[side]:
            sys.exit(f"{side}/BepInEx/plugins/{dll} is missing from the package")
    return sides


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--package", type=pathlib.Path, required=True)
    p.add_argument("--version", required=True)
    p.add_argument("--notes", default="")
    p.add_argument("--out", type=pathlib.Path, required=True)
    p.add_argument("--updater", type=pathlib.Path)
    p.add_argument("--updater-version")
    a = p.parse_args()
    if bool(a.updater) != bool(a.updater_version):
        p.error("--updater and --updater-version go together")

    sides = read_package(a.package)
    store = a.out / "files"
    store.mkdir(parents=True, exist_ok=True)
    manifest_path = a.out / "manifest.json"
    old = json.loads(manifest_path.read_text("utf-8"))["package"] if manifest_path.exists() else {}

    # GitHub serves the old manifest for some minutes more, so its files stay for one version.
    used = {e["sha256"] for e in old.get("client", []) + old.get("server", [])}
    if old.get("updater"):
        used.add(old["updater"]["sha256"])

    def put(data):
        digest = hashlib.sha256(data).hexdigest()
        (store / digest).write_bytes(data)
        used.add(digest)
        return digest

    package = {"version": a.version, "notes": a.notes}
    for side, files in sides.items():
        package[side] = [{"path": path, "sha256": put(data), "size": len(data)} for path, data in sorted(files.items())]
    if a.updater:
        package["updater"] = {"version": a.updater_version, "sha256": put(a.updater.read_bytes())}
    elif old.get("updater"):
        package["updater"] = old["updater"]

    manifest_path.write_text(json.dumps({"format": 1, "package": package}, ensure_ascii=False, indent=1) + "\n", "utf-8")
    for f in store.iterdir():
        if f.name not in used:
            f.unlink()
    print(f"{a.version}: {len(package['client'])} client files, {len(package['server'])} server files, {len(used)} stored")


if __name__ == "__main__":
    main()
