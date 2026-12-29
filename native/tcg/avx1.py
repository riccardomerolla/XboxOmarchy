#!/usr/bin/env python3
"""
Vector instructions on CPUs with AVX, but without AVX2, FMA or F16C: the Xbox One (AMD Jaguar).

simd.py lets the host CPU execute the guest's SSE and AVX instructions, and x87.py those of the x87 unit, only if it has
all of AVX2, FMA and F16C.  But the 128 bit forms of all SSE instructions need no more than AVX, and x87 needs nothing.
Here only the guest's instructions that are encoded with VEX (AVX, AVX2, FMA, F16C) still need the newer CPU; without it
they go to QEMU's helpers, as before.

UWP_SIMD=0 turns all of it off, UWP_SIMD=128 leaves out the VEX instructions on every CPU (to test this way anywhere).
"""
import sys

ROOT = sys.argv[1].rstrip("/") + "/" if len(sys.argv) > 1 else ""


def sub(path, pairs):
    s = open(ROOT + path).read()
    for a, b, n in pairs:
        assert s.count(a) == n, (path, s.count(a), a)
        s = s.replace(a, b)
    open(ROOT + path, "w").write(s)
    print("avx1: %s OK" % path)


sub("include/tcg/x86-simd.h", [(
"""/* Does this host have AVX2, FMA and F16C (and nobody switched it off)? */
extern bool tcg_x86_simd_ok;
""",
"""/* Can the host execute SSE instructions (it has AVX, and nobody switched it off)? */
extern bool tcg_x86_simd_ok;
/* And those encoded with VEX (AVX2, FMA and F16C)? */
extern bool tcg_x86_simd_vex_ok;
""", 1)])

sub("tcg/tcg-op-vec.c", [
("""    const char *e = getenv("UWP_SIMD");
""", """#ifdef _WIN32
    /* getenv() does not see what the program has set after its start. */
    wchar_t e[8] = L"";

    GetEnvironmentVariableW(L"UWP_SIMD", e, ARRAY_SIZE(e));
#else
    const char *e = getenv("UWP_SIMD");
#endif
""", 1),
("""bool tcg_x86_simd_ok;
""", """bool tcg_x86_simd_ok;
bool tcg_x86_simd_vex_ok;
""", 1),
("""    tcg_x86_simd_ok = (cpuinfo & CPUINFO_AVX2) &&
                      __builtin_cpu_supports("fma") &&
                      __builtin_cpu_supports("f16c") &&
                      !(e && e[0] == '0');
""", """    tcg_x86_simd_ok = (cpuinfo & CPUINFO_AVX1) && !(e && e[0] == '0');
    tcg_x86_simd_vex_ok = tcg_x86_simd_ok && (cpuinfo & CPUINFO_AVX2) &&
                          __builtin_cpu_supports("fma") &&
                          __builtin_cpu_supports("f16c") &&
                          !(e && e[0] == '1');
""", 1)])

sub("target/i386/tcg/simd-host.c.inc", [(
"""    if (!s->opmap || !tcg_x86_simd_ok ||
""", """    if (!s->opmap || !(vex ? tcg_x86_simd_vex_ok : tcg_x86_simd_ok) ||
""", 1)])

# MXCSR of the guest in the prologue, and back in the epilogue
sub("tcg/i386/tcg-target.c.inc", [
("""        if (have_avx2) {
            /* ldmxcsr:""", """        if (have_avx1) {
            /* ldmxcsr:""", 1),
("""    if (have_avx2) {
        /* stmxcsr, ldmxcsr */
""", """    if (have_avx1) {
        /* stmxcsr, ldmxcsr */
""", 1)])

# Saved code from another setting must not be used.
sub("tcg/store.c.inc", [
("""#include "host/cpuinfo.h"
""", """#include "host/cpuinfo.h"
#include "tcg/x86-simd.h"
""", 1),
("""{ id, cpuinfo, sizeof(TranslationBlock)""",
"""{ id, cpuinfo | (uint64_t)tcg_x86_simd_ok << 40 | (uint64_t)tcg_x86_simd_vex_ok << 41, sizeof(TranslationBlock)""", 1)])
