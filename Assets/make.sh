#!/bin/bash
# Makes the app's pictures from Omarchy's own icon and logo (omarchy/). Needs rsvg-convert (librsvg) and magick (ImageMagick).
set -euo pipefail
cd "$(dirname "$0")"
accent='#A8CD76' ; dark='#1A1B26'          # splash_accent and background in omarchy/colors.toml
tmp=$(mktemp -d); trap 'rm -r "$tmp"' EXIT
sed "s/fill=\"#000\"/fill=\"$accent\"/" omarchy/logo.svg > "$tmp/logo.svg"
make() {   # file, width, height, background, picture, its width
    local s f
    for s in 1 2 4; do
        f=$1; [ $s = 1 ] || f="$1.scale-${s}00"
        if [ "$5" = logo ]; then rsvg-convert -w $(($6 * s)) "$tmp/logo.svg" -o "$tmp/p.png"
        else magick omarchy/icon.png -filter box -resize $(($6 * s))x "$tmp/p.png"; fi
        magick -size $(($2 * s))x$(($3 * s)) "xc:$4" "$tmp/p.png" -gravity center -composite -strip "PNG32:$f.png"
    done
}
# The tile and the splash screen get their dark background from Package.appxmanifest
make Square44x44Logo 44 44 none icon 30
make Square150x150Logo 150 150 none icon 75
make Wide310x150Logo 310 150 none logo 230
make StoreLogo 50 50 "$dark" icon 30
make SplashScreen 620 300 none logo 420
rsvg-convert -w 1215 "$tmp/logo.svg" -o Logo.png
