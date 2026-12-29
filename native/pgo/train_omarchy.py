#!/usr/bin/env python3
"""The training run with the Omarchy image: to the desktop, then a terminal, the way it is used on the Xbox.

  train_omarchy.py <image folder> <cpu type> <seconds for each start> <command that runs qemu-system-x86_64 ...>

Starts twice with the same file of saved code (native/tcg/store.c.inc): the first start translates everything, every later one
finds most of it, and both happen on the Xbox. The engine must end by itself ("quit"), or it writes no profile."""
import json, os, pathlib, re, socket, subprocess, sys, time

image, cpu, limit, run = pathlib.Path(sys.argv[1]).resolve(), sys.argv[2], int(sys.argv[3]), sys.argv[4:]
store = pathlib.Path("omarchy-codestore.bin").resolve()
store.unlink(missing_ok=True)
# As on an Xbox One: no AVX2 and FMA, and "Fast memory access" is off there
env = dict(os.environ, UWP_TB_STORE=str(store), UWP_SIMD="128", UWP_FLAT="0")
words = (image / "desktop/boot.cmdline").read_text().split()
shifted = {"|": "backslash", "_": "minus", "&": "7", "*": "8", ">": "dot"}
plain = {" ": "spc", "-": "minus", "/": "slash", ".": "dot", ";": "semicolon", "\n": "ret"}


class Monitor:
    def __init__(self, port):
        self.s = socket.create_connection(("127.0.0.1", port), 60)
        self.s.settimeout(300)
        self.f = self.s.makefile("rw")
        self.f.readline()
        self("qmp_capabilities")

    def __call__(self, command, **arguments):
        self.f.write(json.dumps({"execute": command, "arguments": arguments}) + "\n")
        self.f.flush()
        while True:
            r = json.loads(self.f.readline())
            if "error" in r: raise RuntimeError(r["error"])
            if "return" in r: return

    def press(self, *keys):
        self("send-key", **{"hold-time": 100, "keys": [{"type": "qcode", "data": k} for k in keys]})
        time.sleep(0.5)

    def type(self, text):
        for c in text:
            if c in shifted: self.press("shift", shifted[c])
            else: self.press(plain.get(c, c))


def start(n):
    serial, out = pathlib.Path(f"train-omarchy-{n}.txt").resolve(), pathlib.Path(f"train-out-omarchy-{n}.txt").resolve()
    serial.unlink(missing_ok=True)
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        port = s.getsockname()[1]
    # The devices of the app, see MainPage.xaml.cs
    args = [a.replace("{OUT}", str(out)) for a in run] + [
        "-M", "pc,usb=off", "-accel", "tcg,thread=multi,tb-size=768", "-cpu", cpu, "-smp", "3", "-m", "2816", "-nodefaults",
        "-monitor", "none", "-display", "none", "-serial", f"file:{serial}", "-device", "virtio-vga,edid=on,xres=1280,yres=720",
        "-drive", f"file={image / 'vmdisk.img'},format=raw,if=none,id=hd0,cache=writeback,discard=unmap",
        "-object", "iothread,id=io0", "-device", "virtio-blk-pci,drive=hd0,serial=VM1,iothread=io0",
        "-netdev", "user,id=n0", "-device", "virtio-net-pci,netdev=n0,romfile=", "-device", "virtio-tablet-pci",
        "-kernel", str(image / "boot.kernel"), "-initrd", str(image / "boot.initrd"), "-append", " ".join(words), "-no-reboot",
        "-qmp", f"tcp:127.0.0.1:{port},server=on,wait=off"]
    t = time.time()
    vm = subprocess.Popen(args, env=env)
    text = lambda: serial.read_text("utf-8", "replace") if serial.exists() else ""
    while vm.poll() is None and time.time() - t < limit and not re.search("omarchy-xbox: (desktop after|FAILED)", text()): time.sleep(2)
    there = "omarchy-xbox: desktop after" in text()
    print(f"start {n}: {'the desktop is there' if there else 'NO DESKTOP'} after {time.time() - t:.0f} s", flush=True)
    if vm.poll() is None:
        m = Monitor(port)
        if there:
            time.sleep(60)
            m.press("meta_l", "ret")
            time.sleep(60)
            m.type("ls -la /usr/bin | tail -40\n")
            time.sleep(10)
            m.type("ps aux ; systemctl status | tail -40\n")
            time.sleep(20)
            # Not in the engine of the app. There the programs of the last minutes show that the terminal was open: foot, eza
            try: m("screendump", filename=str(pathlib.Path(f"train-omarchy-{n}.ppm").resolve())); time.sleep(3)
            except RuntimeError: print(f"start {n}: no picture", flush=True)
        try: m("quit")
        except (OSError, ValueError): pass
        try: vm.wait(600)
        except subprocess.TimeoutExpired: vm.kill(); vm.wait(); there = False; print("the engine did not end", flush=True)
    print("\n".join(l for l in text().splitlines() if "omarchy-xbox:" in l and "aquamarine" not in l))
    if out.exists(): print("\n".join(l for l in out.read_text("utf-8", "replace").splitlines() if l.startswith(("translations", "time, minute", "time, the programs", "direct", "memory table"))))
    print(f"start {n}: the engine ended with {vm.returncode}", flush=True)
    return there and vm.returncode == 0


ok = start(1)
ok = ok and start(2)
sys.exit(0 if ok else 1)
