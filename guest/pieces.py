#!/usr/bin/env python3
"""Cuts the finished image into the pieces that the Xbox app downloads, and checks them.

  pieces.py make  <out folder of build.sh> <pieces folder> <version>
  pieces.py check <out folder of build.sh> <pieces folder>

Each piece is 32 MB of the disk, packed with gzip. Pieces with nothing but zeros are left out. omarchy.list names every file
with its size and SHA-256; the app knows the SHA-256 of omarchy.list itself (Omarchy.cs). The format is read by OmarchyImage.cs."""
import concurrent.futures, gzip, hashlib, os, pathlib, sys

PIECE = 32 << 20
FILES = {"boot.kernel": "boot.kernel", "boot.initrd": "boot.initrd", "boot.cmdline": "desktop/boot.cmdline"}
sha = lambda b: hashlib.sha256(b).hexdigest()

def part(disk, n):
    with open(disk, "rb") as f:
        f.seek(n * PIECE)
        return f.read(PIECE)

def pack(disk, to, n):
    raw = part(disk, n)
    if not raw.strip(b"\0"): return None
    packed = gzip.compress(raw, 9, mtime=0)
    (to / f"disk-{n:03}.gz").write_bytes(packed)
    return f"piece {n} {len(packed)} {sha(packed)}"

def make(out, to, version):
    to.mkdir(parents=True, exist_ok=True)
    if any(to.iterdir()): sys.exit(f"{to} is not empty")
    disk = out / "vmdisk.img"; size = disk.stat().st_size
    lines = ["omarchy-image 1", f"version {version}", f"disk {size} {PIECE}"]
    for name, source in FILES.items():
        b = (out / source).read_bytes(); (to / name).write_bytes(b)
        lines.append(f"file {name} {len(b)} {sha(b)}")
    count = (size + PIECE - 1) // PIECE
    with concurrent.futures.ProcessPoolExecutor() as ex:
        lines += [l for l in ex.map(pack, [disk] * count, [to] * count, range(count)) if l]
    text = ("\n".join(lines) + "\n").encode()
    (to / "omarchy.list").write_bytes(text)
    total = sum(f.stat().st_size for f in to.iterdir())
    print(f"{len(list(to.iterdir()))} files, {total / 1e6:.0f} MB, for a disk of {size / 1e6:.0f} MB\nomarchy.list SHA-256: {sha(text)}")

def same(disk, to, n, want):
    raw = part(disk, n)
    if want is None: return not raw.strip(b"\0")
    b = (to / f"disk-{n:03}.gz").read_bytes()
    return len(b) == int(want[0]) and sha(b) == want[1] and gzip.decompress(b) == raw

def check(out, to):
    disk = out / "vmdisk.img"; pieces = {}; size = 0
    for l in (to / "omarchy.list").read_text().splitlines():
        w = l.split()
        if w[0] == "disk": size = int(w[1])
        if w[0] == "piece": pieces[int(w[1])] = w[2:]
        if w[0] == "file":
            b = (to / w[1]).read_bytes()
            if [str(len(b)), sha(b)] != w[2:] or b != (out / FILES[w[1]]).read_bytes(): sys.exit(f"{w[1]} is wrong")
    if size != disk.stat().st_size: sys.exit("the size of the disk is wrong")
    count = (size + PIECE - 1) // PIECE
    with concurrent.futures.ProcessPoolExecutor() as ex:
        bad = [n for n, ok in enumerate(ex.map(same, [disk] * count, [to] * count, range(count), [pieces.get(n) for n in range(count)])) if not ok]
    if bad: sys.exit(f"wrong pieces: {bad}")
    print(f"OK: {len(pieces)} pieces and {count - len(pieces)} empty ones give the same disk")

if __name__ == "__main__":
    if len(sys.argv) == 5 and sys.argv[1] == "make": make(pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3]), sys.argv[4])
    elif len(sys.argv) == 4 and sys.argv[1] == "check": check(pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3]))
    else: sys.exit(__doc__)
