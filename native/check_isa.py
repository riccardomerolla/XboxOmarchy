"""Lists the functions of a DLL that contain instructions an Xbox One (AMD Jaguar) does not have: AVX2, BMI2, FMA.

A function in the list is not always a mistake: libraries carry fast versions that they only use after asking the
processor (their names usually end in _avx2, _hsw, _bmi2 ...). Those are counted apart. Everything else would crash.
Usage: python check_isa.py qemu.dll      Exit code 1 when there are functions of the second kind.
"""
import re
import subprocess
import sys

BMI2 = r"(?:mulx|pdep|pext|bzhi|rorx|sarx|shlx|shrx)[lq]?"      # LLVM's objdump (macOS) adds the size: rorxl
FMA = r"vfn?m(?:add|sub|addsub|subadd)\d{3}[ps][sd]"
AVX2 = (r"vpbroadcast[bwdq]|vbroadcasti128|vextracti128|vinserti128|vperm2i128|vpermd|vpermq|vpermps|vpermpd|vpblendd|"
        r"vpsllv[dq]|vpsrlv[dq]|vpsravd|vpmaskmov[dq]|vp?gather[dq][dqps]+")
ALWAYS = re.compile(r"\t(?:%s)\s" % "|".join((BMI2, FMA, AVX2)))
# Whole-number work on 256-bit registers is AVX2 too. Moves, zeroing with vxorps and floating point are plain AVX.
WIDE = re.compile(r"\tvp\w+\s.*%ymm")
PLAIN_AVX = re.compile(r"\t(?:vptest|vpermilp[sd]|vperm2f128)\s")
CHOSEN_AT_RUN_TIME = re.compile(r"avx|_hsw|haswell|bmi2|fma|zen|_y?mm(?:32|512)?$|_v[34]$", re.I)
FUNCTION = re.compile(r"^[0-9a-f]+ <(.+)>:$")


def scan(lines):
    # nasm's own labels ("..@123.loop", in the video decoders) are places inside a function: count them for that function.
    found, name = {}, "?"
    for line in lines:
        m = FUNCTION.match(line)
        if m:
            if not m[1].startswith("..@"):
                name = m[1]
        elif ALWAYS.search(line) or (WIDE.search(line) and not PLAIN_AVX.search(line)):
            hit = found.setdefault(name, [0, line.split("\t")[-1].strip()])
            hit[0] += 1
    return found


def main(path):
    p = subprocess.Popen(["objdump", "-d", "--no-show-raw-insn", path], stdout=subprocess.PIPE, text=True, errors="replace")
    found = scan(p.stdout)
    if p.wait():
        print("objdump could not read", path)
        return 2
    chosen = {n: h for n, h in found.items() if CHOSEN_AT_RUN_TIME.search(n)}
    rest = {n: h for n, h in found.items() if n not in chosen}
    print(f"{len(chosen)} functions with newer instructions that are chosen at run time (fine by their names)")
    print(f"{len(rest)} other functions with instructions that an Xbox One does not have")
    for n, (count, example) in sorted(rest.items(), key=lambda i: -i[1][0])[:60]:
        print(f"  {n}: {count}, for example {example}")
    return 1 if rest else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
