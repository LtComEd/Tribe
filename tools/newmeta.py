#!/usr/bin/env python3
"""Create Unity .meta files for new files and folders under Assets/.

Unity gives every asset a .meta file with a GUID. If a chat adds a script
without one, Unity makes its own on the user's PC, and his next `git pull`
then clashes with that untracked file. So a chat runs this before every
commit that adds files under Assets/:

    python3 tools/newmeta.py            # creates the missing ones, lists them
    python3 tools/newmeta.py --check    # lists missing ones, exit code 1 if any

It never changes an existing .meta. The formats match what Unity 6 wrote in
this repo: scripts get the short form (format + guid), folders a
DefaultImporter with folderAsset, JSON and text a TextScriptImporter.
Run it from the repo root (or pass the root as an argument).
"""
import os, sys, uuid

TEXT = {".json", ".txt", ".md", ".xml", ".csv", ".bytes"}


def meta_text(path, is_dir):
    guid = uuid.uuid4().hex
    if is_dir:
        return ("fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n"
                "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid)
    ext = os.path.splitext(path)[1].lower()
    if ext in (".cs", ".asmdef", ".asmref"):
        if ext == ".cs":
            return "fileFormatVersion: 2\nguid: %s" % guid          # as Unity 6 wrote them here
        return ("fileFormatVersion: 2\nguid: %s\nAssemblyDefinitionImporter:\n"
                "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid)
    if ext in TEXT:
        return ("fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n"
                "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid)
    return ("fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n"
            "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    check = "--check" in sys.argv
    root = args[0] if args else "."
    assets = os.path.join(root, "Assets")
    missing = []
    for dirpath, dirs, files in os.walk(assets):
        dirs[:] = [d for d in dirs if not d.startswith(".") and not d.endswith("~")]
        for d in dirs:
            missing.append((os.path.join(dirpath, d), True))
        for f in files:
            if f.endswith(".meta") or f.startswith("."):
                continue
            missing.append((os.path.join(dirpath, f), False))
    missing = [(p, isdir) for p, isdir in missing if not os.path.exists(p + ".meta")]
    for p, isdir in missing:
        print(("missing " if check else "created ") + os.path.relpath(p, root) + ".meta")
        if not check:
            with open(p + ".meta", "w", encoding="utf-8", newline="\n") as o:
                o.write(meta_text(p, isdir))
    if check and missing:
        sys.exit(1)


if __name__ == "__main__":
    main()
