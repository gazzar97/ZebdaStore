// Generates the Zebda "mother mark" from one geometry source:
//   SVGs in this folder (butter finger, finger pyramid, logo mark and its export variants)
//   and the Dart drawing data the mobile app animates on the splash screen
//   (mobile/zebda_app/lib/core/ui/brand/zebda_mark_shapes.g.dart).
// Run from anywhere:  node design/brand/mother-mark/generate.mjs
// PNG exports (launcher icons, in-app logo, launch image): py design/brand/generate_launcher_icons.py
//
// Colours are Zebda design tokens only (design/tokens.json). The view angle of the
// butter-finger pyramid (YAW, DEPTH, LEN, LAYERS, plate) is owner-approved and final:
// change it only on an explicit owner request.
import { spawnSync } from "node:child_process";
import { writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const OUT = dirname(fileURLToPath(import.meta.url));
const DART_OUT = resolve(OUT, "../../../mobile/zebda_app/lib/core/ui/brand/zebda_mark_shapes.g.dart");
const T = {
  brand: "#F2B705",            // color.brand
  primary: "#775A0B",          // color.primary
  onPrimaryContainer: "#5B4300",
  primaryContainer: "#FFDF9D",
  primaryFixedDim: "#E9C16C",
  surface: "#FFF8F2",
};

const f = (n) => +n.toFixed(2);
const f4 = (n) => +n.toFixed(4);

// ---------------------------------------------------------------- affine matrices
// SVG matrix(a b c d e f): x' = a x + c y + e, y' = b x + d y + f.
const I = [1, 0, 0, 1, 0, 0];
const mul = (m, n) => [
  m[0] * n[0] + m[2] * n[1], m[1] * n[0] + m[3] * n[1],
  m[0] * n[2] + m[2] * n[3], m[1] * n[2] + m[3] * n[3],
  m[0] * n[4] + m[2] * n[5] + m[4], m[1] * n[4] + m[3] * n[5] + m[5],
];
const rotate = (deg, cx, cy) => {
  const a = (deg * Math.PI) / 180, c = Math.cos(a), s = Math.sin(a);
  return [c, s, -s, c, cx - c * cx + s * cy, cy - s * cx - c * cy];
};
const translateScale = (tx, ty, s) => [s, 0, 0, s, tx, ty];
const apply = (m, x, y) => [m[0] * x + m[2] * y + m[4], m[1] * x + m[3] * y + m[5]];
const isIdentity = (m) => m.every((v, i) => Math.abs(v - I[i]) < 1e-9);
const withMatrix = (els, m) => els.map((e) => ({ ...e, m: mul(m, e.m ?? I) }));

// ---------------------------------------------------------------- shape elements
// { kind: "path" | "ellipse" | "rrect", fill?, stroke?, sw?, op?, cap?, join?, m? }
const pathEl = (d, style) => ({ kind: "path", d, ...style });
const ellipseEl = (cx, cy, rx, ry, style) => ({ kind: "ellipse", cx, cy, rx, ry, ...style });

// Deterministic pseudo-random in [0,1) so every run draws the same "hand-made" wobble.
const rnd = (seed, k) => {
  const x = Math.sin(seed * 12.9898 + k * 78.233) * 43758.5453;
  return x - Math.floor(x);
};
// Small low-frequency wobble along a closed outline (s in [0,1)), in units of `amp`.
const wobble = (seed, s, amp) =>
  amp * (0.55 * Math.sin(6.283 * (3 * s + rnd(seed, 1))) +
         0.35 * Math.sin(6.283 * (5 * s + rnd(seed, 2))) +
         0.18 * Math.sin(6.283 * (9 * s + rnd(seed, 3))));

// Closed Catmull-Rom spline -> cubic Bezier path (smooth, ink-like outline).
function smooth(pts) {
  const n = pts.length, P = (j) => pts[(j + n) % n];
  let d = `M${f(pts[0][0])},${f(pts[0][1])}`;
  for (let i = 0; i < n; i++) {
    const p0 = P(i - 1), p1 = P(i), p2 = P(i + 1), p3 = P(i + 2);
    d += `C${f(p1[0] + (p2[0] - p0[0]) / 6)},${f(p1[1] + (p2[1] - p0[1]) / 6)} ` +
         `${f(p2[0] - (p3[0] - p1[0]) / 6)},${f(p2[1] - (p3[1] - p1[1]) / 6)} ${f(p2[0])},${f(p2[1])}`;
  }
  return d + "Z";
}

// Hand-rolled finger outline: a stadium (half-length L of the straight part, radius r)
// whose edge is pushed in/out along its normal by a gentle wobble. L = 0 gives the
// end-on view (a soft round).
function fingerPoints(cx, cy, L, r, seed, amp = r * (L > 0 ? 0.09 : 0.06)) {
  const per = 4 * L + 2 * Math.PI * r, n = 72, pts = [];
  for (let i = 0; i < n; i++) {
    let u = (i / n) * per, x, y, nx, ny;
    if (u < 2 * L) { x = -L + u; y = -r; nx = 0; ny = -1; }                       // top edge
    else if ((u -= 2 * L) < Math.PI * r) { const a = -Math.PI / 2 + u / r;        // end cap (right)
      nx = Math.cos(a); ny = Math.sin(a); x = L + r * nx; y = r * ny; }
    else if ((u -= Math.PI * r) < 2 * L) { x = L - u; y = r; nx = 0; ny = 1; }    // bottom edge
    else { u -= 2 * L; const a = Math.PI / 2 + u / r;                              // end cap (left)
      nx = Math.cos(a); ny = Math.sin(a); x = -L + r * nx; y = r * ny; }
    const w = wobble(seed, i / n, amp);
    pts.push([cx + x + nx * w, cy + y + ny * w]);
  }
  return pts;
}

// One butter finger: shaded base, lighter body offset toward the light (top-start),
// soft highlight, wobbly outline.
function finger(cx, cy, L, r, seed, stroke) {
  const out = smooth(fingerPoints(cx, cy, L, r, seed));
  const body = smooth(fingerPoints(cx - r * 0.08, cy - r * 0.14, L * 0.98, r * 0.82, seed + 0.3, r * 0.06));
  const shine = L > 0
    ? pathEl(`M${f(cx - L - r * 0.2)},${f(cy - r * 0.42)} L${f(cx + L - r * 0.1)},${f(cy - r * 0.48)}`,
        { stroke: "surface", sw: f(r * 0.3), cap: "round", op: 0.75 })
    : ellipseEl(f(cx - r * 0.3), f(cy - r * 0.35), f(r * 0.32), f(r * 0.22), { fill: "surface", op: 0.75 });
  return [
    pathEl(out, { fill: "primaryFixedDim" }),
    pathEl(body, { fill: "primaryContainer" }),
    shine,
    pathEl(out, { stroke: "onPrimaryContainer", sw: stroke, join: "round" }),
  ];
}

// The same finger lying along the depth axis of a three-quarter view: the capsule is
// drawn between its front-end centre (fx, fy) and back-end centre (fx+dx, fy-dy).
function fingerInDepth(fx, fy, dx, dy, r, seed, stroke) {
  const L = Math.hypot(dx, dy) / 2, cx = fx + dx / 2, cy = fy - dy / 2;
  const deg = f((Math.atan2(-dy, dx) * 180) / Math.PI);
  return [
    ...withMatrix(finger(cx, cy, L, r, seed, stroke), rotate(deg, f(cx), f(cy))),
    // Rounded front end facing the viewer, so each finger reads as a roll pointing at us.
    ...finger(fx, fy, 0, r * 0.96, seed + 1.1, stroke),
  ];
}

// Pyramid of fingers on a plate, seen from the front and above (local 200-wide frame,
// plate centre x=100): all fingers parallel, 4-3-2-1 from the base, each upper finger
// resting in the groove between two below it (like stacked logs).
// YAW turns the whole stack clockwise (seen from above) so its side shows, not just
// the finger ends: 0 = fingers point straight at the viewer.   (owner-approved: keep)
const R = 13, D = 2 * R + 1;                  // finger radius and side-by-side spacing
const LEN = 58;                                // finger length
const DEPTH = 0.3;                             // how much depth is squashed on screen (view from above)
const YAW = 40;                                // clockwise turn of the stack, degrees
const ROW = R * Math.sqrt(3) * 0.94;           // row height (soft fingers settle a little)
const LAYERS = [4, 3, 2, 1];
function pyramid(stroke = 3) {
  // Plate: a shallow bowl under an elliptical rim (round, so turning doesn't change it).
  const plate = [
    pathEl("M6,72 Q12,104 100,104 Q188,104 194,72 Z", { fill: "surface", stroke: "onPrimaryContainer", sw: stroke, join: "round" }),
    ellipseEl(100, 72, 94, 22, { fill: "surface", stroke: "onPrimaryContainer", sw: stroke }),
    ellipseEl(100, 72, 72, 15, { stroke: "primaryFixedDim", sw: f(stroke * 0.8) }),
  ];
  const t = (YAW * Math.PI) / 180;
  // On-screen vectors: along a finger (front end -> back end) and side-by-side across fingers.
  const ax = [LEN * Math.sin(t), -LEN * Math.cos(t) * DEPTH];
  const side = [D * Math.cos(t), D * Math.sin(t) * DEPTH];
  const midY = 68;                             // base row centres rest on the middle of the plate
  const fingers = [];
  let seed = 1;
  LAYERS.forEach((count, k) => {
    // Bottom to top, far to near: later (upper / nearer) fingers overlap earlier ones.
    for (let i = 0; i < count; i++) {
      const o = i - (count - 1) / 2;
      const mx = 100 + o * side[0], my = midY + o * side[1] - k * ROW;
      fingers.push({
        layer: k,
        els: fingerInDepth(mx - ax[0] / 2, my - ax[1] / 2, ax[0], -ax[1], R, seed++ * 3.7, stroke),
      });
    }
  });
  return { plate, fingers };
}

const mother = [
  ellipseEl(330, 448, 96, 7, { fill: "primaryFixedDim" }),
  pathEl("M266,250 Q252,340 240,436 Q239,446 250,446 H410 Q421,446 420,436 Q408,340 394,250 Z", { fill: "primary" }),
  pathEl("M282,150 C276,205 262,240 254,292 Q330,314 406,292 C398,240 384,205 378,150 Z", { fill: "onPrimaryContainer" }),
  ellipseEl(330, 142, 52, 52, { fill: "onPrimaryContainer" }),
  ellipseEl(330, 153, 31, 31, { fill: "primaryContainer" }),
  ellipseEl(330, 197, 7, 7, { fill: "brand", stroke: "primaryContainer", sw: 2.5 }),
  pathEl("M298,258 L262,320 L228,302", { stroke: "onPrimaryContainer", sw: 26, cap: "round", join: "round" }),
  ellipseEl(226, 304, 12, 12, { fill: "primaryContainer" }),
];

// The logo on its 512 grid: badge, mother, then the pyramid at the approved size and place.
const PLATE_IN_LOGO = translateScale(98.5, 223.5, 0.85);
const badge = [{ kind: "rrect", x: 0, y: 0, w: 512, h: 512, r: 112, fill: "brand" }]; // radius.xl x4
// The whole drawing (mother + plate + pile) is shifted to sit optically centred in the badge.
// Unshifted render bounds: x 102..426, y 90..455 (incl. floor shadow). The dark mother is
// on the right and the light plate on the left, so the visual mass centre lies ~41 px right
// of the box centre; the shift goes past box-centring by a third of that so the mark
// reads centred (rendered bounds after the shift: x 81..405, y 74..439).
const CENTRE_IN_BADGE = translateScale(-21, -16, 1);
const pile = pyramid();
const logo = {
  badge,
  mother: withMatrix(mother, CENTRE_IN_BADGE),
  plate: withMatrix(pile.plate, mul(CENTRE_IN_BADGE, PLATE_IN_LOGO)),
  fingers: pile.fingers.map((fg) => ({ ...fg, els: withMatrix(fg.els, mul(CENTRE_IN_BADGE, PLATE_IN_LOGO)) })),
};
const allFingers = (fingers) => fingers.flatMap((fg) => fg.els);

// Mother + plate + fingers without the badge, refit to `size` px centred on the grid
// The logo is already optically centred on (256, 256), so the refit keeps that centre;
// h = rendered content height (y 74..439 including the floor shadow).
const CONTENT = { cx: 256, cy: 256, h: 365 };
const refit = (els, size) => {
  const s = size / CONTENT.h;
  return withMatrix(els, [s, 0, 0, s, 256 - CONTENT.cx * s, 256 - CONTENT.cy * s]);
};
const content = () => [...logo.mother, ...logo.plate, ...allFingers(logo.fingers)];

// ---------------------------------------------------------------- SVG emitter
function svgEl(e) {
  const a = [];
  a.push(e.fill ? `fill="${T[e.fill]}"` : `fill="none"`);
  if (e.stroke) a.push(`stroke="${T[e.stroke]}" stroke-width="${e.sw}"`);
  if (e.cap) a.push(`stroke-linecap="${e.cap}"`);
  if (e.join) a.push(`stroke-linejoin="${e.join}"`);
  if (e.op != null) a.push(`opacity="${e.op}"`);
  if (e.m && !isIdentity(e.m)) a.push(`transform="matrix(${e.m.map(f4).join(" ")})"`);
  const attrs = a.join(" ");
  switch (e.kind) {
    case "path": return `<path d="${e.d}" ${attrs}/>`;
    case "ellipse": return `<ellipse cx="${e.cx}" cy="${e.cy}" rx="${e.rx}" ry="${e.ry}" ${attrs}/>`;
    case "rrect": return `<rect x="${e.x}" y="${e.y}" width="${e.w}" height="${e.h}" rx="${e.r}" ${attrs}/>`;
  }
  throw new Error(e.kind);
}
const svg = (viewBox, label, comment, els) =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${viewBox}" role="img" aria-label="${label}">
  <!-- ${comment} Generated by generate.mjs -->
  ${els.map(svgEl).join("\n  ")}
</svg>
`;

// ---------------------------------------------------------------- Dart emitter
// Path data becomes a flat op list in logo coordinates (matrices applied):
// 0 moveTo x y | 1 lineTo x y | 2 cubicTo x1 y1 x2 y2 x y | 3 quadTo x1 y1 x y | 4 close
// 5 oval l t r b | 6 rrect l t r b radius
function pathOps(d, m) {
  const ops = [], tok = d.match(/[MLHCQZ]|-?\d*\.?\d+(?:e-?\d+)?/g);
  let i = 0, cmd = null, cur = [0, 0];
  const num = () => parseFloat(tok[i++]);
  const pt = () => { const x = num(), y = num(); cur = [x, y]; return apply(m, x, y); };
  while (i < tok.length) {
    if (/[MLHCQZ]/.test(tok[i])) cmd = tok[i++];
    switch (cmd) {
      case "M": ops.push(0, ...pt()); cmd = "L"; break;
      case "L": ops.push(1, ...pt()); break;
      case "H": { const x = num(); cur = [x, cur[1]]; ops.push(1, ...apply(m, x, cur[1])); break; }
      case "C": ops.push(2, ...pt(), ...pt(), ...pt()); break;
      case "Q": ops.push(3, ...pt(), ...pt()); break;
      case "Z": ops.push(4); cmd = null; break;
      default: throw new Error(`unsupported path command ${cmd}`);
    }
  }
  return ops;
}
function dartOps(e) {
  const m = e.m ?? I;
  if (e.kind === "path") return pathOps(e.d, m);
  if (Math.abs(m[1]) > 1e-9 || Math.abs(m[2]) > 1e-9) throw new Error("rotated ellipse/rect not supported");
  if (e.kind === "ellipse") {
    const [l, t] = apply(m, e.cx - e.rx, e.cy - e.ry), [r, b] = apply(m, e.cx + e.rx, e.cy + e.ry);
    return [5, l, t, r, b];
  }
  const [l, t] = apply(m, e.x, e.y), [r, b] = apply(m, e.x + e.w, e.y + e.h);
  return [6, l, t, r, b, e.r * m[0]];
}
function dartShape(e, part, layer = -1, finger = -1) {
  const m = e.m ?? I, scale = Math.sqrt(Math.abs(m[0] * m[3] - m[1] * m[2]));
  const args = [
    `part: MarkPart.${part}`,
    ...(layer >= 0 ? [`layer: ${layer}`, `finger: ${finger}`] : []),
    `ops: [${dartOps(e).map(f).join(", ")}]`,
    ...(e.fill ? [`fill: AppColors.${e.fill}`] : []),
    ...(e.stroke ? [`stroke: AppColors.${e.stroke}`, `strokeWidth: ${f(e.sw * scale)}`] : []),
    ...(e.op != null ? [`opacity: ${e.op}`] : []),
    ...(e.cap === "round" ? ["roundCap: true"] : []),
  ];
  return `  MarkShape(${args.join(", ")}),`;
}
const dartShapes = [
  ...logo.badge.map((e) => dartShape(e, "badge")),
  ...logo.mother.map((e) => dartShape(e, "mother")),
  ...logo.plate.map((e) => dartShape(e, "plate")),
  ...logo.fingers.flatMap((fg, n) => fg.els.map((e) => dartShape(e, "finger", fg.layer, n))),
];
const dart = `// GENERATED by design/brand/mother-mark/generate.mjs. Do not edit by hand.
// ignore_for_file: lines_longer_than_80_chars

part of 'zebda_mark.dart';

/// Number of finger layers in the pyramid (base first) and fingers in total.
const markLayerCount = ${LAYERS.length};
const markFingerCount = ${logo.fingers.length};

/// The mother mark on its 512 x 512 grid, in paint order.
const markShapes = <MarkShape>[
${dartShapes.join("\n")}
];
`;

// ---------------------------------------------------------------- outputs
const files = {
  "butter-finger.svg": svg("0 0 200 64", "إصبع زبدة",
    "Abstract hand-rolled butter finger: side view and end-on view.",
    [...finger(72, 32, 44, 22, 3.7, 3.5), ...finger(170, 32, 0, 22, 7.4, 3.5)]),
  "butter-pyramid.svg": svg("0 -24 200 130", "طبق أصابع زبدة",
    "Butter fingers stacked 4-3-2-1 into a pyramid on a plate, three-quarter view.",
    [...pile.plate, ...allFingers(pile.fingers)]),
  "logo-mark.svg": svg("0 0 512 512", "زبدة الهانم",
    "Zebda mother mark: the mother offering a plate of butter fingers stacked as a pyramid. Design tokens only; badge corner = radius.xl (28) x4.",
    [...logo.badge, ...content()]),
  // Adaptive-icon foreground: content only, inside the 66/108 safe zone.
  "logo-foreground.svg": svg("0 0 512 512", "زبدة الهانم",
    "Adaptive launcher icon foreground (no badge; background = color.brand).",
    refit(content(), 300)),
  "logo-round.svg": svg("0 0 512 512", "زبدة الهانم",
    "Round launcher icon.",
    [ellipseEl(256, 256, 256, 256, { fill: "brand" }), ...refit(content(), 400)]),
};

for (const [name, text] of Object.entries(files)) writeFileSync(join(OUT, name), text);
writeFileSync(DART_OUT, dart);
// The Dart file is checked by CI ("Generated Dart is up to date", `dart format
// --set-exit-if-changed`), so it is written in `dart format` style. Formatting only:
// it never changes the drawing values.
// shell: true because `dart` is a .bat on Windows; quote the path for folders with spaces.
const fmt = spawnSync("dart", ["format", `"${DART_OUT}"`], { shell: true, encoding: "utf8" });
if (fmt.status !== 0) {
  console.error(
    `dart format failed (${fmt.error?.message || fmt.stderr?.trim() || "exit " + fmt.status}).\n` +
    `Put Flutter's bin folder on PATH and run: dart format "${DART_OUT}"`);
  process.exitCode = 1;
}
console.log("wrote", [...Object.keys(files), DART_OUT].join(", "));
