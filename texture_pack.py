#!/usr/bin/env python3
"""Make an HD texture pack for the hook's texture.pack_dir from a texture dump.

The hook (texture.dump) writes each texture the game uploads as <hash>.png,
and loads <hash>.png from the pack folder in its place. This tool upscales a
dump into a pack, and checks a pack against the dump it came from:

  texture_pack.py build DUMP PACK [--scale 4] [--upscaler 'CMD {input} {output}']
  texture_pack.py check DUMP PACK

build resizes with Lanczos by default, filtering colour by alpha so the
transparent parts of cutouts do not bleed dark edges. --upscaler runs an
external tool instead (for example an ESRGAN build), with {input}, {output}
and {scale} filled in; its result is resized to the exact target size if it
differs. Existing pack files are kept unless --force is given, so hand-edited
textures survive a rebuild.
"""
import argparse
import re
import shlex
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

NAME = re.compile(r"^[0-9a-fA-F]{16}\.(png|tga|jpg)$")
MAX_SIZE = 8192


def dump_files(folder):
    return sorted(p for p in Path(folder).iterdir() if p.is_file() and NAME.match(p.name) and p.suffix == ".png")


def resize(image, size):
    """Lanczos resize; colour is weighted by alpha (premultiplied) when present."""
    if image.mode in ("RGBA", "LA"):
        rgba = image.convert("RGBA")
        premultiplied = rgba.convert("RGBa").resize(size, Image.LANCZOS)
        return premultiplied.convert("RGBA").convert(image.mode)
    return image.resize(size, Image.LANCZOS)


def upscale(source, target, scale, upscaler=None):
    with Image.open(source) as image:
        image.load()
        size = (image.width * scale, image.height * scale)
        if max(size) > MAX_SIZE:
            raise ValueError(f"{source.name}: {size[0]}x{size[1]} is over {MAX_SIZE}")
        if upscaler:
            with tempfile.TemporaryDirectory() as work:
                output = Path(work) / "out.png"
                command = [part.format(input=str(source), output=str(output), scale=scale)
                           for part in shlex.split(upscaler)]
                subprocess.run(command, check=True, stdout=subprocess.DEVNULL)
                with Image.open(output) as result:
                    result.load()
                    result = result.convert(image.mode if image.mode in ("RGB", "RGBA", "L", "LA") else "RGBA")
                    if result.size != size:
                        result = resize(result, size)
                    result.save(target)
            return size
        resize(image, size).save(target)
    return size


def check(dump, pack):
    """Problems with pack files: unknown names, wrong aspect, too small."""
    originals = {p.stem.lower(): p for p in dump_files(dump)}
    problems = []
    for path in sorted(Path(pack).iterdir()):
        if not path.is_file():
            continue
        if not NAME.match(path.name):
            problems.append(f"{path.name}: not named <16 hex digits>.png/.tga/.jpg; the hook ignores it")
            continue
        original = originals.get(path.stem.lower())
        if original is None:
            problems.append(f"{path.name}: no texture with this hash in the dump")
            continue
        with Image.open(original) as a, Image.open(path) as b:
            if b.width * a.height != b.height * a.width:
                problems.append(f"{path.name}: {b.width}x{b.height} does not keep the {a.width}x{a.height} aspect ratio")
            elif b.width < a.width:
                problems.append(f"{path.name}: {b.width}x{b.height} is smaller than the original {a.width}x{a.height}")
            elif b.width > MAX_SIZE:
                problems.append(f"{path.name}: wider than {MAX_SIZE}")
    return problems


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    build = sub.add_parser("build", help="upscale a dump into a pack")
    build.add_argument("dump")
    build.add_argument("pack")
    build.add_argument("--scale", type=int, default=4, choices=(2, 3, 4, 8))
    build.add_argument("--upscaler", help="external command; {input} {output} {scale} are filled in")
    build.add_argument("--min-size", type=int, default=16,
                       help="skip textures smaller than this on both sides (default 16)")
    build.add_argument("--force", action="store_true", help="overwrite existing pack files")
    checker = sub.add_parser("check", help="check a pack against its dump")
    checker.add_argument("dump")
    checker.add_argument("pack")
    args = parser.parse_args(argv)

    if args.command == "check":
        problems = check(args.dump, args.pack)
        for problem in problems:
            print(problem)
        print(f"{len(problems)} problem(s)")
        return 1 if problems else 0

    pack = Path(args.pack)
    pack.mkdir(parents=True, exist_ok=True)
    made = kept = skipped = failed = 0
    for source in dump_files(args.dump):
        target = pack / source.name.lower()
        if target.exists() and not args.force:
            kept += 1
            continue
        with Image.open(source) as image:
            small = image.width < args.min_size and image.height < args.min_size
        if small:
            skipped += 1
            continue
        try:
            upscale(source, target, args.scale, args.upscaler)
            made += 1
        except (OSError, ValueError, subprocess.CalledProcessError) as error:
            print(f"{source.name}: {error}", file=sys.stderr)
            failed += 1
    print(f"{made} made, {kept} kept, {skipped} too small, {failed} failed -> {pack}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
