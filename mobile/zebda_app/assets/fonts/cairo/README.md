# Cairo font

- **Font:** Cairo, designed by Mohamed Gaber and the Accademia di Belle Arti di Urbino
  (Copyright 2009 The Cairo Project Authors, https://github.com/Gue3bara/Cairo).
- **Licence:** SIL Open Font License 1.1, see `OFL.txt` in this folder (shipped with the font).
- **Source:** Google Fonts repository, `ofl/cairo/`
  - Font: https://raw.githubusercontent.com/google/fonts/main/ofl/cairo/Cairo%5Bslnt%2Cwght%5D.ttf
  - Licence: https://raw.githubusercontent.com/google/fonts/main/ofl/cairo/OFL.txt
  - google/fonts last commit for `ofl/cairo`: `1bd51da0cd8eb178b9877b3440089fcc4151a983` (2026-12-02);
    upstream https://github.com/googlefonts/Cairo commit `73d16933c6a0f341c27a69e401da83dcb0d53114`.
- **Version:** 3.130 (name table: `Version 3.130;gftools[0.9.24]`).
- **Downloaded:** 2026-12-10.

Upstream publishes only the **variable** font (axes `wght` 200-1000, `slnt` -11..11); there are no
static Regular/SemiBold/Bold files in the official source. The single variable file is bundled
unmodified (only the file name changed from `Cairo[slnt,wght].ttf` to `Cairo-Variable.ttf` to keep
the asset path free of brackets) and declared once as family `Cairo` in `pubspec.yaml`.
