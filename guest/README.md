# The Omarchy image for the Xbox

Makes a disk with a finished Omarchy that the app starts directly, without a BIOS, a boot loader or an installer.

It is not built from nothing: `build.sh` downloads the finished image of
[Try Omarchy](https://github.com/omacom/try-omarchy-windows) (version and checksums in `source.env`) and changes what the Xbox needs:

- **The first start is already done.** The account `omarchy` (password `omarchy`) exists and Omarchy has set itself up. That
  takes a long time on an emulated processor. The password is public: change it with `passwd` if other people can reach the machine.
- **Time limits.** systemd waits longer, and Hyprland has 5 minutes to read its settings instead of 1.5 seconds. Without that,
  key bindings are missing on a slow processor (`overlay/usr/local/lib/omarchy-xbox/hyprland-patience`). The desktop as a whole gets
  15 minutes to start instead of 30 seconds (`UWSM_WAIT_VARNAMES_TIMEOUT` in `/etc/environment`). Without that, the login screen comes instead.
- **Less in it.** Chrome, compilers, kernel headers and Chinese, Japanese and Korean fonts are out (`remove.txt`), and so are the services that talk
  to Windows (`mask.txt`). The disk is 6 GB instead of 8.
- **Progress on the serial port.** Lines with `omarchy-xbox:` say how far it is, at `http://<Xbox address>:9190/serial`.
- **No lock screen and no screensaver.** `omarchy toggle idle allow-idle` turns them on.

## Get it

**Actions > Build Omarchy image > the latest green run > Artifacts > omarchy-xbox.** Unpack the ZIP file:

| File | Goes to |
| --- | --- |
| `vmdisk.img` (6 GB) | Dev storage: `DevelopmentFiles\InstallOtherOS` |
| `boot.kernel`, `boot.initrd` | the app's `LocalState` |
| `text/boot.cmdline` **or** `desktop/boot.cmdline` | the app's `LocalState` |

`vmdisk.img` is the disk of machine 1. It must not be there already: delete the old machine 1 in the app first, which also
deletes its boot files. So upload the disk before the boot files. Dev storage needs at least 7 GB free.

In the app's **Settings**: disk type **Virtio (fast)**, 3 CPUs, 2816 MB, a screen size that does **not** start with "GPU" (1280x720).
Then press **Start**.

- `text/boot.cmdline` ends at a login prompt. Try this one first.
- `desktop/boot.cmdline` goes on to the Omarchy desktop, drawn by the processor (llvmpipe).
- For another keyboard or time zone, add words to the line in `boot.cmdline`, for example `tryomarchy.kb=it tryomarchy.tz=Europe/Rome`.

`noxsave` in the command line hides AVX from Linux. The emulator has to do AVX instructions in many small steps, so programs
are better off with SSE.

## Build it yourself

On a Mac with Apple's [container](https://github.com/apple/container) tool: `guest/build-on-mac.sh <result folder>`. It builds, tests and
makes the pieces for the app. The source image (2 GB) is downloaded once and kept.

On Linux, as root, with 15 GB free: `sudo guest/build.sh <work folder>`. The result is in `<work folder>/out`.

`boot.py` starts it in QEMU with the devices of the app, in software emulation as on the Xbox:

    cd <work folder>/out
    python3 <repository>/guest/boot.py --disk vmdisk.img --kernel boot.kernel --initrd boot.initrd \
        --cmdline desktop/boot.cmdline --until "desktop after" --settle 30 --screenshot desktop.png

`--until off --write` keeps the changes. Without `--write` the disk stays as it was.

## Publish it for the app

**Actions > Build Omarchy image > Run workflow** with a name such as `omarchy-1`. When the tests pass, `pieces.py` cuts the disk into pieces
and they go into a release with that name. Then put the release's address and the SHA-256 of `omarchy.list` (in the run's summary) into
`Omarchy.cs`, and build the app.

## Not done yet

- **The Xbox GPU** ("GPU" screen sizes) is untested with this image. The app then starts it with `tryomarchy.render=gpu` instead of `cpu`. The state cannot be saved in this mode.
- **A light desktop** (Sway with the pixman renderer), in case Hyprland is too slow.
- The kernel is held back in pacman, because the one that starts is in `LocalState` and not on the disk.
