#!/bin/bash
# Makes the Omarchy image for the Xbox app out of the finished image of Try Omarchy (source.env).
# Needs Linux, root, zstd, e2fsprogs, python3 and qemu-system-x86.   sudo guest/build.sh <work folder>
# Result, in <work folder>/out: vmdisk.img, boot.kernel, boot.initrd, text/boot.cmdline, desktop/boot.cmdline
set -euo pipefail
# In a mount namespace of its own: on GitHub's machines system services kept the disk mounted after "umount",
# and the virtual machine started from a half-written disk.
[ "${OWN_MOUNTS:-}" = 1 ] || OWN_MOUNTS=1 exec unshare --mount --propagation private "$0" "$@"
here=$(cd "$(dirname "$0")" && pwd)
work=$(realpath -m "${1:?Usage: build.sh <work folder>}")
source "$here/source.env"
mkdir -p "$work/dl" "$work/out" "$work/root"
cd "$work"
root="$work/root"; img="$work/out/vmdisk.img"

unmount() { mountpoint -q "$root" && umount -R "$root"; return 0; }
trap unmount EXIT
released() {   # after "umount": nobody else may have the disk
    [ -z "$(losetup -j "$img")" ] || { echo "The disk is still in use after umount:"; losetup -j "$img"; exit 1; }
}
list() { grep -vE '^\s*(#|$)' "$here/$1"; }

echo "== Downloading $SOURCE_NAME"
get() {   # file, checksum
    echo "$2  dl/$1" | sha256sum -c --status 2>/dev/null || curl -fL --retry 3 -sS -o "dl/$1" "$SOURCE_URL/$1"
    echo "$2  dl/$1" | sha256sum -c
}
get vmlinuz-linux "$SHA_KERNEL"
get initramfs-linux.img "$SHA_INITRD"
get rootfs.ext4.zst "$SHA_ROOTFS_ZST"
cp dl/vmlinuz-linux out/boot.kernel
cp dl/initramfs-linux.img out/boot.initrd
rm -rf out/text out/desktop; cp -r "$here/text" "$here/desktop" out/
rm -f "$img"
zstd -dq --long=28 --sparse dl/rootfs.ext4.zst -o "$img"

echo "== Adapting it"
mount -o loop,discard "$img" "$root"
tar -C "$here/overlay" --owner=0 --group=0 --mode=u=rwX,go=rX -cf - etc usr | tar -C "$root" --keep-directory-symlink --no-overwrite-dir -xpf -
for f in usr/local/lib/omarchy-xbox/report etc/systemd/system/multi-user.target.wants/omarchy-xbox-report.service; do
    ls -lL "$root/$f"
done
test -x "$root/usr/local/lib/omarchy-xbox/report"
# The desktop has 30 seconds to start (uwsm), then it is ended and the login screen comes. The Xbox needs minutes.
echo UWSM_WAIT_VARNAMES_TIMEOUT=900 >> "$root/etc/environment"
while read -r kind unit; do ln -sfn /dev/null "$root/etc/systemd/$kind/$unit"; done < <(list mask.txt)
python3 -I "$here/overlay/usr/local/lib/omarchy-xbox/hyprland-patience" "$root/usr/bin/Hyprland"
# Only packages that are there; -dd because the package with Omarchy's settings names some of them.
mapfile -t gone < <(list remove.txt | while read -r p; do compgen -G "$root/var/lib/pacman/local/$p-[0-9]*" >/dev/null && echo "$p"; done)
if ((${#gone[@]})); then
    for d in proc sys dev; do mount --rbind "/$d" "$root/$d"; mount --make-rslave "$root/$d"; done
    chroot "$root" pacman -Rdd --noconfirm "${gone[@]}"
    for d in proc sys dev; do umount -R "$root/$d"; done
fi
cmp "$root/boot/vmlinuz-linux" out/boot.kernel    # the modules on the disk belong to this kernel
umount "$root"; released

echo "== First start: Omarchy creates the account and sets itself up (here, because it would take very long on the Xbox)"
python3 "$here/boot.py" --disk "$img" --kernel out/boot.kernel --initrd out/boot.initrd --cmdline out/text/boot.cmdline \
    --append "tryomarchy.instant=1 omarchy.xbox=prepare" --until off --write --timeout "${PREPARE_TIMEOUT:-1500}" --serial prepare.txt
grep -q "omarchy-xbox: prepared" prepare.txt

echo "== Removing what must be different on every console, and shrinking the disk to $DISK_MB MB"
e2fsck -fy "$img" >/dev/null || [ $? -le 2 ]
mount -o loop,discard "$img" "$root"
test -d "$root/home/omarchy/.config/hypr"
# A held key repeats after a second, not after 250 ms: on the Xbox the release of a key can come late, and "ps" became "pppppps"
echo 'hl.config({ input = { repeat_delay = 1000, repeat_rate = 20 } })' >> "$root/home/omarchy/.config/hypr/input.lua"
# Not in the bar: the use of AI tools and the search for updates. Right after the start they kept a processor busy for minutes
# on the Xbox. "omarchy update" still works, and both can be put back in the settings of the bar.
python3 -I - "$root/home/omarchy/.config/omarchy/shell.json" <<'EOF'
import json, sys
c = json.load(open(sys.argv[1])); gone = {"omarchy.agents", "omarchy.system-update"}; n = 0
for side in c["bar"]["layout"].values():
    n += sum(w["id"] in gone for w in side); side[:] = [w for w in side if w["id"] not in gone]
assert n == 2, n
text = json.dumps(c, indent=2, ensure_ascii=False) + "\n"
open(sys.argv[1], "w").write(text)
EOF
# No screensaver and no lock after five minutes: on a TV they only keep the processor busy ("omarchy toggle idle allow-idle" turns them on)
awake="$root/home/omarchy/.local/state/omarchy/indicators"
mkdir -p "$awake"; touch "$awake/stay-awake"; chown -R --reference="$root/home/omarchy" "$awake"
: > "$root/etc/machine-id"
echo omarchy-xbox > "$root/etc/hostname"
sed -i 's/^127\.0\.1\.1.*/127.0.1.1 omarchy-xbox/' "$root/etc/hosts"
rm -rf "$root"/etc/ssh/ssh_host_* "$root"/var/log/journal/* "$root"/var/lib/systemd/random-seed "$root"/var/lib/NetworkManager/*.lease \
    "$root"/var/lib/NetworkManager/secret_key "$root"/var/cache/pacman/pkg/*
df -h "$root" | tail -1
umount "$root"; released
e2fsck -fy "$img" >/dev/null || [ $? -le 2 ]
resize2fs "$img" "${DISK_MB}M" 2>&1 | tail -1
truncate -s "${DISK_MB}M" "$img"
# Unused blocks become holes, so the packed image stays small
mount -o loop,discard "$img" "$root"; fstrim "$root"; umount "$root"; released
e2fsck -fn "$img" >/dev/null
(cd out && sha256sum boot.kernel boot.initrd vmdisk.img > SHA256SUMS)
ls -ls out
