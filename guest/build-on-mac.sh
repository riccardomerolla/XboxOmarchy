#!/bin/bash
# Builds and tests the Omarchy image on a Mac with Apple's "container" tool (https://github.com/apple/container), macOS 26 or newer.
#   guest/build-on-mac.sh <result folder>
# Result: image/ (as from build.sh), pieces/ (for the app, see pieces.py), test/ (pictures and messages).
# The download is kept in ~/Library/Caches/omarchy-xbox.
set -euo pipefail
repo=$(cd "$(dirname "$0")/.." && pwd)
if [ "${1:-}" != --inside ]; then
    mkdir -p "${1:?Usage: build-on-mac.sh <result folder>}" ~/Library/Caches/omarchy-xbox
    container system start --enable-kernel-install
    exec container run --rm --rosetta --cap-add ALL -c 10 -m 14G -v "$repo:/repo:ro" -v ~/Library/Caches/omarchy-xbox:/dl \
        -v "$(cd "$1" && pwd):/result" ubuntu:26.04 bash /repo/guest/build-on-mac.sh --inside
fi

t0=$(date +%s); at() { echo "== [$(($(date +%s) - t0)) s] $*"; }
apt-get update -qq >/dev/null
apt-get install -y -qq --no-install-recommends e2fsprogs qemu-system-x86 zstd python3 curl ca-certificates >/dev/null 2>&1
mountpoint -q /proc/sys/fs/binfmt_misc || mount -t binfmt_misc none /proc/sys/fs/binfmt_misc    # Rosetta runs pacman in the image
w=/root/work; mkdir -p $w; ln -sfn /dl $w/dl
/repo/guest/build.sh $w; at "built"
rm -rf /result/test; mkdir -p /result/test
start() {   # name, further arguments of boot.py. The tests only read the disk, so they run side by side.
    local name=$1; shift
    python3 /repo/guest/boot.py --disk $w/out/vmdisk.img --kernel $w/out/boot.kernel --initrd $w/out/boot.initrd \
        --cmdline "$w/out/$name/boot.cmdline" --screenshot /result/test/$name.png --serial /result/test/$name.txt "$@" >/result/test/$name.log 2>&1
}
start text --until "login prompt after" --settle 5 & a=$!
start desktop --until "desktop after" --settle 30 --keys meta_l+ret:60 & b=$!
bad=0
wait $a || bad=1; at "text mode:"; tail -n 5 /result/test/text.log
wait $b || bad=1; at "desktop:"; tail -n 5 /result/test/desktop.log
rm -rf /result/image /result/pieces
cp -r --sparse=always $w/out /result/image
python3 /repo/guest/pieces.py make $w/out $w/pieces "$(date +%Y.%m.%d)"
python3 /repo/guest/pieces.py check $w/out $w/pieces
cp -r $w/pieces /result/pieces; at "done"
exit $bad
