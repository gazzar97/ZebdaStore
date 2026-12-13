# Cairo (web subset)

- **Font:** Cairo, designed by Mohamed Gaber and the Accademia di Belle Arti di Urbino
  (Copyright 2009 The Cairo Project Authors, https://github.com/Gue3bara/Cairo).
- **Licence:** SIL Open Font License 1.1, see `OFL.txt` in this folder (identical copy of
  `mobile/zebda_app/assets/fonts/cairo/OFL.txt`). The subset is a Modified Version under the OFL;
  it keeps the original font name and copyright notices.
- **Source:** `mobile/zebda_app/assets/fonts/cairo/Cairo-Variable.ttf`, Cairo version **3.130**
  (name table: `Version 3.130;gftools[0.9.24]`), the same upstream file the mobile app bundles
  (provenance in `mobile/zebda_app/assets/fonts/cairo/README.md`).
- **File:** `Cairo-Variable.woff2`, 60036 bytes.
- **SHA-256:** `5c3d4deda10f6ead2001113d301040d5c6acc3e0c60a9bf6b97e1e34297fca5c`
- **Axes:** `wght` 200–1000 kept as a range (default 400); `slnt` pinned to 0 (axis removed).
- **Subset ranges (docs/13 §15):** Basic Latin + Latin-1 `U+0020-00FF`; Arabic `U+0600-06FF`,
  `U+0750-077F`, `U+08A0-08FF`, `U+FB50-FDFF`, `U+FE70-FEFF`; bidi/joiner controls `U+200C-200F`,
  `U+2066-2069`; general punctuation `U+2010-2027`. All OpenType layout features kept (Arabic shaping).
- **Tool:** fontTools 4.69.1 with brotli 1.2.1 (`pip install "fonttools[woff]"`), Python 3.12.5, run once
  on the developer machine in a virtual environment outside the repository. No tool or script is committed.
- **Date:** 2026-12-11.

## Conversion command

```sh
# 1. Pin slnt to 0, keep the wght range (partial instance of the variable font).
fonttools varLib.instancer Cairo-Variable.ttf slnt=0 wght=200:1000 -o Cairo-slnt0.ttf

# 2. Subset and compress to WOFF2.
pyftsubset Cairo-slnt0.ttf \
  --unicodes="U+0020-00FF,U+0600-06FF,U+0750-077F,U+08A0-08FF,U+FB50-FDFF,U+FE70-FEFF,U+200C-200F,U+2010-2027,U+2066-2069" \
  --layout-features='*' \
  --flavor=woff2 \
  --output-file=Cairo-Variable.woff2
```

`zebda-tokens.css` declares it with `font-weight: 200 1000`. When the font is regenerated, update the
size and SHA-256 above: `CairoFontTests` recomputes the checksum and fails on a mismatch, and fails when
the file exceeds 120 KB (docs/tasks/DS-design-system.md A10).
