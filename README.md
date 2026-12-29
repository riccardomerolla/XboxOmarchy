# XboxOmarchy

[Omarchy](https://omarchy.org) on an Xbox in Developer Mode: install one app, open it, and you are in Omarchy.

![The Omarchy desktop with a terminal](docs/omarchy-desktop.png)

*The image this app starts, photographed in the emulator on a computer. Not yet on an Xbox.*

> **Experimental, and not finished.** There is no release to install yet. Unofficial: not made or supported by the Omarchy team, Microsoft
> or the author of the original project.

## Where it stands

| | |
| --- | --- |
| The app and its engine on an Xbox One S | works, tested with Alpine Linux |
| Starting a Linux kernel directly, saving and resuming | works on the Xbox One S |
| The Omarchy image | builds, and its desktop starts on a computer |
| Omarchy's desktop on an Xbox | **not tested yet**, and its speed is unknown |
| Opening the app opens Omarchy | written, not tested on an Xbox, switched off until an image is published |

An Xbox has no way to run another system directly in Developer Mode, so the app emulates a whole PC. That is slow, and on an Xbox One S most of all.

## What you need

- An Xbox with **Developer Mode** and the **Device Portal** turned on. The test console is an Xbox One S; on a Series X|S this version is untested.
- About 7 GB of free Dev storage. In **Dev Home** press **Menu (☰)** and choose **Manage Dev Storage**. Do this first: a new size can erase
  the apps that are there.
- A USB keyboard. A mouse helps, and the controller works too.

## Install

Until there is a release, take the app from **Actions > Build Xbox UWP package > the latest green run > Artifacts**.

1. Open the Device Portal on a computer: `https://<Xbox address>:11443`.
2. Under **My games & apps** press **Add**, choose the `.msix` file, and add the three `.appx` files (x64) as dependencies.
3. Open the app.

To update, install the new version over the old one. **Do not uninstall the app:** that can delete your systems.

## Straight into Omarchy

This is how it works once an image is published. The first time, the app downloads Omarchy (about 2 GB), checks it and starts it. If the app
is closed or the connection drops, the download goes on where it stopped. After that the app opens Omarchy, and closes when Omarchy is
switched off. Other systems in the app are not touched.

- **Account:** `omarchy`, password `omarchy`. The password is public: change it with `passwd` if others can reach the machine.
- **The menu:** hold **View** on the controller or **Esc** while the app opens. It is also where [other systems](docs/other-systems.md) are.
- **Leaving the app stops Linux.** Shut it down first.
- If Omarchy ends before its desktop was there, the app opens the menu once and says why.

These files in the app's `LocalState` folder change it:

| File | What it does |
| --- | --- |
| `menu.on` (empty) | always opens the menu |
| `menukey.cfg` | other buttons or keys for the menu, for example `Y F2`. Known: View, Menu, X, Y, LeftShoulder, RightShoulder, LeftThumbstick, RightThumbstick; Esc, Tab, Space, F1 to F12 |
| `omarchy-source.cfg` | another place to download from: the address of the folder with the pieces, and the SHA-256 of its `omarchy.list` |
| `diagnostics.off` (empty) | turns the diagnostics page off |

The settings of a machine are files there too, one value in each. The number is the one in `omarchy.cfg` (often 1 or 2); machine 1 has
files without a number, for example `screen.cfg`. They count from the next start.

| File | Values |
| --- | --- |
| `screen-2.cfg` | `1280x720` (Omarchy's), `1024x768`, `800x600`, `Auto`, `GPU`, `GPU (new ANGLE)`, `GPU direct (new ANGLE)`. The GPU ones are untested with Omarchy |
| `smp-2.cfg` | number of processors, `1` to `6` (Omarchy's: `3`) |
| `ram-2.cfg` | memory in MB (Omarchy's: `2816`) |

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

## When something goes wrong

`http://<Xbox address>:9190/` shows the app's state and logs, and `/serial` shows Linux's own messages. The page is read-only and has **no
password**, so use it on a home network only.

## Build it

- **The app and the engine:** Actions > **Build Xbox UWP package**. They only build on GitHub's Windows machines.
- **The Omarchy image:** on a Mac with `guest/build-on-mac.sh`, on Linux, or with Actions > **Build Omarchy image**. See [guest/README.md](guest/README.md).

| Folder | What is in it |
| --- | --- |
| `*.cs`, `*.xaml` | the app. `Omarchy.cs` and `OmarchyImage.cs` are the start and the download |
| `native/` | changes to QEMU and the graphics and video libraries |
| `guest/` | the Omarchy image |
| `docs/` | other systems, and starting a kernel directly |

## Credits

XboxOmarchy is a fork of **[Install Other OS](https://github.com/YoCanIGetUhhhh/XboxInstallOtherOS)** by **YoCanIGetUhhhh**, who brought QEMU to the
Xbox. The engine, the menu and most of the code here are that work. For an Xbox Series X|S and Linux in general, look there.

What this fork adds: an engine for the Xbox One's processor, a second way to map code memory, the diagnostics page, the direct kernel start,
and Omarchy with its image and download.

The original thanks these people from the Xbox homebrew scene:
- **el_trash_panda**, for the tip that made the mouse work in the app.
- **muriloprimata**, for the on-screen keyboard and controller button ideas.
- **gwashark**, for the ideas for moving the mouse with the controller.

[Omarchy](https://omarchy.org) and [Try Omarchy](https://github.com/omacom/try-omarchy-windows), which the image is made from, are the work of the Omarchy team. The app's
icon, logo, colours and background are Omarchy's too ([MIT](Assets/omarchy/LICENSE)). The name and the logo belong to that project.

## License

**GNU General Public License v2**, the same as the original and QEMU. [LICENSE](LICENSE) also lists the licenses of the other parts.
- [QEMU](https://www.qemu.org/) (GPL-2.0) and [libslirp](https://gitlab.freedesktop.org/slirp/libslirp) (BSD-3-Clause) provide the emulation and the user-mode network.
- [virglrenderer](https://gitlab.freedesktop.org/virgl/virglrenderer) and [libepoxy](https://github.com/anholt/libepoxy) (MIT) provide the optional GPU drawing.
- [ANGLE](https://github.com/google/angle) (BSD-3-Clause) turns OpenGL ES into Direct3D 11 on the Xbox.
- The decoders of [FFmpeg](https://ffmpeg.org/) (LGPL-2.1 or later) and [dav1d](https://code.videolan.org/videolan/dav1d) (BSD-2-Clause) play videos for Linux.
