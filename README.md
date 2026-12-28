# XboxOmarchy (experimental)

The goal: Omarchy on an Xbox in Developer Mode, as easy to install as Try Omarchy. **Not there yet.** This is a fork of
[Install Other OS](https://github.com/YoCanIGetUhhhh/XboxInstallOtherOS) by YoCanIGetUhhhh, who made the QEMU port that everything here
stands on. It is not affiliated with Omarchy, Microsoft or the original project.

What this fork changes so far, for the **Xbox One S**:
- The engine is compiled for the Xbox One's processor (AMD Jaguar). The original needs a Series X|S. Choose in **Run workflow > console**.
- If the console refuses memory that is writable and runnable at once, the code memory is mapped twice instead.
- A read-only diagnostics page at `http://<Xbox address>:9190/` with the app's state and logs. It has no password, so use it on a home
  network only. An empty file named `diagnostics.off` in LocalState turns it off.
- Its own package name, so it installs next to the original.
- A machine can start a Linux kernel directly, without a boot loader on its disk (see "Direct kernel start").
- It can open straight into Omarchy (next section). **Not switched on yet:** there is no published image so far.

## Straight into Omarchy

Once an image is published, opening the app is all there is to do. The first time it downloads Omarchy (about 2 GB) to the Dev storage,
checks it and starts it. If the app is closed or the connection drops, the download goes on where it stopped. After that the app opens
Omarchy, and closes when Omarchy is switched off. Other machines are not touched.

- **The menu:** hold **View** on the controller or **Esc** while the app opens. `menukey.cfg` in `LocalState` can name other ones, for
  example `Y F2`. (View, Menu, X, Y, LeftShoulder, RightShoulder, LeftThumbstick, RightThumbstick; Esc, Tab, Space, F1 to F12.)
- **Always the menu:** put an empty file `menu.on` into `LocalState`.
- If Omarchy ends before its desktop was there, the app opens the menu once and says why.
- The account is `omarchy` with the password `omarchy`. It is public: change it with `passwd` if others can reach the machine.
- For tests, `omarchy-source.cfg` in `LocalState` names another place to download from: the address of the folder with the pieces, and the
  SHA-256 of its `omarchy.list`. `guest/pieces.py` makes the pieces.

## Direct kernel start

For a disk image that has no boot loader. Put these files into the app's `LocalState` folder:

| File | What it is |
| --- | --- |
| `boot.kernel` | the Linux kernel (`vmlinuz-...`) |
| `boot.initrd` | the initramfs, if the system has one |
| `boot.cmdline` | the kernel's command line: a text file with one line |

These names are for machine 1. Machine 2 has `boot-2.kernel`, `boot-2.initrd` and `boot-2.cmdline`, and so on.

**Upload:** create the machine first, because a new machine starts without boot files. Then, in the Device Portal, open **File explorer >
LocalAppData > XboxOmarchy > LocalState** and upload the files. **Start** now uses the kernel. If the machine has an ISO file that is still
there, it is in the virtual drive. Delete the files to start from the disk's own boot loader again. Deleting the machine deletes them too.

- With the disk type **Virtio** the disk is `/dev/vda`, with **IDE** it is `/dev/sda`.
- With `console=ttyS0` in the command line, the kernel's messages are at `http://<Xbox address>:9190/serial`.
- The app's log shows the files, their sizes and the command line, or says which file is missing or empty.

**Test with Alpine Linux** (the x86_64 "Virtual" ISO):
1. Upload the ISO file to `LocalState` and create a machine with it. When Alpine has started, stop it, and close and open the app.
2. Take `boot/vmlinuz-virt` and `boot/initramfs-virt` out of the ISO and upload them as `boot.kernel` and `boot.initrd`.
3. Upload a `boot.cmdline` with this line. It is the one from the ISO's `boot/syslinux/syslinux.cfg`, with the consoles instead of `quiet`:
   `modules=loop,squashfs,sd-mod,usb-storage console=tty0 console=ttyS0`
4. Press **Start**. There is no boot menu, the login prompt appears on the TV, and `/serial` shows the kernel's messages.

The original README follows.

---

# Install Other OS

Run Linux on your **Xbox Series X|S in Developer Mode**. Install several systems side by side, with GPU graphics, sound, video and internet.

![platform](https://img.shields.io/badge/platform-Xbox%20Dev%20Mode%20(UWP)-107C10)

![Your machines](screenshots/your-machines.png)

## What's new in 1.2.116.0
The biggest update so far.

**Improved**
- New, much faster engine: a calculation test on the Xbox went from 2.5 to 0.9 seconds
- Linux and programs start faster from the second time on
- Smoother desktop, and Firefox draws with the Xbox GPU

**New**
- Several systems side by side, like Debian and Linux Mint, each with its own disk
- Disks and ISO files can use the bigger Dev storage
- Sound
- H.264, VP9 and AV1 video
- OpenGL 3.0 graphics. I was able to test Duke Nukem 3D: Megaton Edition on Debian, and it ran perfectly well
- The controller works as a mouse, with an on-screen keyboard (press Y)
- Shared folder and SSH access from your PC
- Storage chart on the main screen
- Ctrl + Alt + Shift + E takes the ISO out after an installation and starts the new system

## Screenshots
**Linux Mint 27 XFCE on the Xbox**

![Linux Mint system information](screenshots/mint-system-info.png)

**Steam opened on Linux Mint**

![Steam on Linux Mint](screenshots/mint-steam.png)

**Duke Nukem 3D: Megaton Edition on Debian (Duke boots up well, kickin' ass and chewin' bubble gum at a perfect frame rate)**

![Duke Nukem 3D: Megaton Edition on Debian](screenshots/duke-nukem.png)

## What you need
- An Xbox Series X|S with **Developer Mode** turned on and the **Device Portal** enabled
- A PC or phone on the same network, for the Device Portal in a web browser
- An ISO file of a Linux system. Debian 13 and Linux Mint 27 XFCE were used here
- A USB keyboard and mouse are best. The controller works too

## 1. Make room on the Xbox
Dev Mode starts with only about 5 GB of storage. Make it bigger first:
1. Open **Dev Home**.
2. Press the **Menu button (☰)** on the controller and choose **Manage Dev Storage**.
3. Pick the size with **LB / RB**, apply it and restart the Xbox.

Linux Mint takes about 9 GB, plus 3 GB for its ISO file. Do this before you install anything, because changing the size could erase what is already there.

## 2. Install the app
1. Download the `.msix` file and the three `.appx` files from the **[Releases page](../../releases/latest)**. No GitHub account needed.
2. On your PC open the Device Portal: `https://<your-xbox-ip>:11443`.
3. Use **Add** under **My games & apps**, choose the `.msix` file, add the three `.appx` files as dependencies and start.

**Updating:** install the new version over the old one. Your systems stay. **Do not uninstall the app**, that can delete them. An older version cannot be installed over a newer one.

## 3. Install Linux
1. Put the ISO file on the Xbox: in the Device Portal open **File explorer > LocalAppData > "Install Other OS" > LocalState** and upload it. (The full name next to it starts with Microsoft.MicrosoftEdge.XboxVmHost.) Or copy it from a USB drive in step 3.
2. Open **Install Other OS**. For internet, turn **Network** on in **Settings**.
3. Press **Machine**, then **+ New machine**. Choose the disk size and the ISO file. If you see **Move ISO to Dev storage**, press it to save room.
4. Press **Create and start the installer** and install the system. **Leave the option to install GRUB turned on**, or the system cannot start.
5. When it asks you to remove the installation medium, press **Ctrl + Alt + Shift + E** twice.
6. **After the first start, shut Linux down once and press Start again.** The installer uses about 500 MB of extra memory, and the Xbox only gets it back when the virtual PC has been closed completely.

## Keys while Linux is running
Hold **Ctrl + Alt + Shift**, then press:

| Key | What it does |
| --- | --- |
| **Q** | Stop safely. Press it again to stop at once |
| **E** | Take the ISO file out and restart (press it twice) |
| **K** | Restart a frozen desktop |
| **S** | Screenshot, saved in `LocalState\screenshots` |

## Controller
| Button | What it does |
| --- | --- |
| Left stick / right stick | Mouse / scroll |
| A / B | Left click / right click |
| Y | On-screen keyboard |
| D-pad, X, Menu, View | Arrow keys, Backspace, Enter, Esc |

## Tips
- **The defaults are the recommended settings.** Change one at a time.
- **Best for** light desktops such as XFCE.
- **Linux Mint:** run this once for more video and sound formats: `sudo apt update && sudo apt install mint-meta-codecs`
- **Deleted big files, but the Xbox storage is still full?** Run `sudo fstrim -av`. It gives the empty space back and deletes nothing.
- **Files from your PC:** turn **Shared folder** on in Settings and upload files to `LocalState\shared` (up to 1950 MB). Linux sees them as a read-only drive called SHARED.
- **SSH / FileZilla:** turn **PC access** on in Settings, then connect to the Xbox on port **2222**. Linux needs an SSH server for this.
- The virtual PC stops when you leave the app. Shut Linux down first.
- Something went wrong? **Export log** on the main screen helps to find the reason.

This is a hobby project, so new builds are posted now and then. Older versions stay on the **[Releases page](../../releases)**.

## Contact
Steam: [YoCanIGetUhhhh](https://steamcommunity.com/profiles/76561198072420605)

**Newest post (1.2.116.0):** on [r/XboxRetailHomebrew](https://www.reddit.com/r/XboxRetailHomebrew/s/tJdZYUJkoM) and [r/XboxHomebrew](https://www.reddit.com/r/XboxHomebrew/s/wUYygJMuRC). Questions and ideas are welcome there.

Older progress posts: [Xbox VM running Linux](https://www.reddit.com/r/XboxRetailHomebrew/comments/1x1xrli/xbox_vm_running_linux/) and [Xbox VM update](https://www.reddit.com/r/XboxRetailHomebrew/comments/1x2pidd/xboxvmupdate/) on r/XboxRetailHomebrew.

## Special thanks
- **el_trash_panda** from the Xbox homebrew scene, for the tip that made the mouse work in the app. **THANK YOU!**
- **muriloprimata** from the Xbox homebrew scene, for the on-screen keyboard and controller button ideas. **THANK YOU!**
- **gwashark** from the Xbox homebrew scene, for the ideas for moving the mouse with the controller. **THANK YOU!**

## License and credits
This project is released under the **GNU General Public License v2** (see `LICENSE`), the same license as QEMU. `LICENSE` also lists the licenses of the other parts the app is built from.
- [QEMU](https://www.qemu.org/) (GPL-2.0) and [libslirp](https://gitlab.freedesktop.org/slirp/libslirp) (BSD-3-Clause) provide the emulation and the user-mode network.
- [virglrenderer](https://gitlab.freedesktop.org/virgl/virglrenderer) and [libepoxy](https://github.com/anholt/libepoxy) (MIT) provide the optional GPU drawing.
- [ANGLE](https://github.com/google/angle) (BSD-3-Clause) turns OpenGL ES into Direct3D 11 on the Xbox.
- The decoders of [FFmpeg](https://ffmpeg.org/) (LGPL-2.1 or later) and [dav1d](https://code.videolan.org/videolan/dav1d) (BSD-2-Clause) play videos for Linux.
- Tux the penguin is the Linux mascot.

---
Much love Mutahar <3 you a g
