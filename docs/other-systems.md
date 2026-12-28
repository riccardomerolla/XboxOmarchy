# Other Linux systems, and the menu

The app can also run other Linux systems beside Omarchy, each with its own disk. This part comes from
[Install Other OS](https://github.com/YoCanIGetUhhhh/XboxInstallOtherOS). To get to the menu, hold **View** (or **Esc**) while the app opens.

## Install a system from an ISO file

1. Upload the ISO file: Device Portal > **File explorer > LocalAppData > XboxOmarchy > LocalState**.
2. In the app press **Machine**, then **+ New machine**. Choose the disk size and the ISO file. **Move ISO to Dev storage** saves room.
   For internet, turn **Network** on in **Settings**.
3. Press **Create and start the installer** and install the system. Leave the option to install GRUB turned on, or it cannot start.
4. When it asks you to remove the installation medium, press **Ctrl + Alt + Shift + E** twice.
5. After the first start, shut Linux down once and press **Start** again. The installer uses about 500 MB of extra memory, which only comes back then.

Light desktops such as XFCE work best. Linux Mint takes about 9 GB, plus 3 GB for its ISO file.

## Tips

- The settings you find are the recommended ones. Change one at a time.
- **Storage still full after deleting big files?** Run `sudo fstrim -av` in Linux. It gives the empty space back.
- **Files from your PC:** turn **Shared folder** on in Settings and upload files to `LocalState\shared` (up to 1950 MB). Linux sees a
  read-only drive called SHARED.
- **SSH:** turn **PC access** on in Settings and connect to the Xbox on port **2222**. Linux needs an SSH server for this.
- **Export log** on the main screen helps to find out what went wrong.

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
