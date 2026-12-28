#!/usr/bin/env python3
"""Starts the Omarchy image in QEMU with the devices of the Xbox app, and waits for a message on its serial port.

  boot.py --disk omarchy.img --kernel boot.kernel --initrd boot.initrd --cmdline text/boot.cmdline --until "login prompt"

Uses software emulation, as the Xbox does. --kvm is faster, but Linux hangs at its start with it on GitHub's machines."""
import argparse, json, os, pathlib, re, socket, subprocess, sys, tempfile, time

p = argparse.ArgumentParser()
p.add_argument("--disk", required=True)
p.add_argument("--kernel", required=True)
p.add_argument("--initrd", required=True)
p.add_argument("--cmdline", required=True, help="file with the kernel command line")
p.add_argument("--append", default="", help="more words for the command line")
p.add_argument("--without", action="append", default=[], help="words to leave out of the command line")
p.add_argument("--until", required=True, help="message to wait for (regular expression); 'off' waits until the machine is off")
p.add_argument("--timeout", type=int, default=1800)
p.add_argument("--settle", type=int, default=0, help="seconds to wait before the picture")
p.add_argument("--screenshot", help="PNG file")
p.add_argument("--keys", action="append", default=[], metavar="KEYS:SECONDS",
               help="before the picture: press these keys (QEMU's names, meta_l+ret), then wait")
p.add_argument("--serial", default="serial.txt")
p.add_argument("--memory", type=int, default=2816)
p.add_argument("--cpus", type=int, default=3)
p.add_argument("--write", action="store_true", help="keep what the machine writes to the disk")
p.add_argument("--kvm", action="store_true")
a = p.parse_args()

words = [w for w in pathlib.Path(a.cmdline).read_text().split() if w not in a.without] + a.append.split()
kvm = a.kvm
tmp = tempfile.mkdtemp()
qmp_path = tmp + "/qmp"
serial = pathlib.Path(a.serial)
serial.write_bytes(b"")
args = ["qemu-system-x86_64", "-M", "pc,usb=off",
        "-accel", "kvm" if kvm else "tcg,thread=multi,tb-size=768",
        "-cpu", "max" if kvm else "max,-erms,-fsrm,-la57,-pku",
        "-smp", str(a.cpus), "-m", str(a.memory), "-nodefaults", "-monitor", "none", "-display", "none",
        "-serial", "file:" + str(serial),
        "-device", "virtio-vga,edid=on,xres=1280,yres=720",
        "-drive", f"file={a.disk},format=raw,if=none,id=hd0,cache=unsafe,discard=unmap,snapshot={'off' if a.write else 'on'}",
        "-object", "iothread,id=io0", "-device", "virtio-blk-pci,drive=hd0,serial=VM1,iothread=io0",
        "-netdev", "user,id=n0", "-device", "virtio-net-pci,netdev=n0,romfile=", "-device", "virtio-tablet-pci",
        "-kernel", a.kernel, "-initrd", a.initrd, "-append", " ".join(words), "-no-reboot",
        "-qmp", f"unix:{qmp_path},server=on,wait=off"]
print("accelerator:", "KVM" if kvm else "software emulation", "| command line:", " ".join(words), flush=True)
t0 = time.time()
vm = subprocess.Popen(args)

def qmp(*commands):
    s = socket.socket(socket.AF_UNIX); s.settimeout(120); s.connect(qmp_path)
    f = s.makefile("rw")
    f.readline()
    for c in ({"execute": "qmp_capabilities"},) + commands:
        f.write(json.dumps(c) + "\n"); f.flush()
        while True:
            r = json.loads(f.readline())
            if "error" in r: raise RuntimeError(r["error"])
            if "return" in r: break
    s.close()

def text(): return serial.read_bytes().decode("utf-8", "replace")

shown = 0
def progress():
    global shown
    lines = [l for l in text().splitlines() if "omarchy-xbox:" in l or "Kernel panic" in l]
    for l in lines[shown:]: print(f"{time.time()-t0:7.0f} s  {l.strip()}", flush=True)
    shown = len(lines)

print(subprocess.run([args[0], "--version"], capture_output=True, text=True).stdout.splitlines()[0], flush=True)
ok, said = False, 0
while time.time() - t0 < a.timeout:
    time.sleep(1)
    # Nothing from the reporter yet: show every two minutes where Linux is
    if not shown and time.time() - t0 > said + 120:
        said = time.time() - t0
        print(f"{said:7.0f} s  no message yet; the end of the serial port ({serial.stat().st_size} bytes):\n{text()[-1500:]}", flush=True)
    off = vm.poll() is not None
    progress()
    if a.until == "off":
        if off: ok = vm.returncode == 0; break
    elif re.search(a.until, text()): ok = True; break
    if off or "Kernel panic" in text() or "omarchy-xbox: FAILED" in text(): break
if vm.poll() is None:
    if a.screenshot:
        if ok:
            time.sleep(a.settle)
            for k in a.keys:
                keys, wait = k.rsplit(":", 1)
                qmp({"execute": "send-key", "arguments": {"hold-time": 300, "keys": [{"type": "qcode", "data": q} for q in keys.split("+")]}})
                time.sleep(int(wait))
        try: qmp({"execute": "screendump", "arguments": {"filename": os.path.abspath(a.screenshot), "format": "png"}}); time.sleep(1)
        except Exception as e: print("no picture:", e)
    vm.terminate(); vm.wait()
print(("OK" if ok else "FAILED") + f" after {time.time()-t0:.0f} s")
if not ok: print("--- end of the serial port:\n" + text()[-4000:])
sys.exit(0 if ok else 1)
