#!/bin/bash
# Draws the app's pictures: tiled windows, one with a prompt. Needs rsvg-convert (librsvg) and the font Menlo.
# Our own drawing: neither Omarchy's nor Microsoft's logo.
set -euo pipefail
cd "$(dirname "$0")"
mark='<rect x="9" y="13" width="46" height="74" rx="7" fill="none" stroke="#9ECE6A" stroke-width="6"/>
<path d="M21 34 L34 45 L21 56" fill="none" stroke="#9ECE6A" stroke-width="6.5" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M26 71 H43" stroke="#9ECE6A" stroke-width="6.5" stroke-linecap="round"/>
<rect x="64" y="10" width="28" height="37" rx="7" fill="#7AA2F7"/><rect x="64" y="55" width="28" height="35" rx="7" fill="#BB9AF7"/>'
draw() {   # file, width, height, what is in it
    local s f
    for s in 1 2 4; do
        f=$1; [ $s = 1 ] || f="$1.scale-${s}00"
        echo "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 $2 $3' width='$2' height='$3'>$4</svg>" | rsvg-convert -w $(($2 * s)) -h $(($3 * s)) -o "$f.png"
    done
}
at() { echo "<g transform='translate($1 $2) scale($3)'>$mark</g>"; }
card() { echo "<rect width='$1' height='$1' rx='$2' fill='#1A1B26'/>"; }
# The tile and the splash screen get their dark background from Package.appxmanifest
draw Square44x44Logo 44 44 "$(at 2 2 .4)"
draw Square150x150Logo 150 150 "$(at 30 22 .9)"
draw Wide310x150Logo 310 150 "$(at 105 22 1)"
draw StoreLogo 50 50 "$(card 50 8)$(at 5 5 .4)"
draw SplashScreen 620 300 "$(at 235 40 1.5)<text x='310' y='245' text-anchor='middle' font-family='Menlo' font-weight='bold' font-size='34' fill='#C0CAF5'>XboxOmarchy</text>"
echo "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'>$(card 100 16)$(at 13 13 .74)</svg>" | rsvg-convert -w 720 -h 720 -o Mark.png
