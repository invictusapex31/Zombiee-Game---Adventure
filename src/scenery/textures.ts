import * as THREE from 'three';
import { createRng, fbm2D } from '../core/noise';

export interface ProceduralTextureSet {
  pineBough: THREE.CanvasTexture;
  pineBoughSnowHeavy: THREE.CanvasTexture;
  bark: THREE.CanvasTexture;
  grassTuft: THREE.CanvasTexture;
  frostBush: THREE.CanvasTexture;
  winterFlower: THREE.CanvasTexture;
  brushGrain: THREE.DataTexture;
  logWall: THREE.CanvasTexture;
  logEnd: THREE.CanvasTexture;
  woodShingle: THREE.CanvasTexture;
  stoneWall: THREE.CanvasTexture;
  softGlow: THREE.CanvasTexture;
  smokePuff: THREE.CanvasTexture;
  windowInterior: THREE.CanvasTexture;
  cabinPaintings: [THREE.CanvasTexture, THREE.CanvasTexture, THREE.CanvasTexture];
  meadowPineBough: THREE.CanvasTexture;
  meadowGrassTuft: THREE.CanvasTexture;
  meadowBush: THREE.CanvasTexture;
  meadowFlower: THREE.CanvasTexture;
  dispose: () => void;
}

function makeCanvas(w: number, h: number): [HTMLCanvasElement, CanvasRenderingContext2D] {
  const c = document.createElement('canvas');
  c.width = w;
  c.height = h;
  const ctx = c.getContext('2d')!;
  return [c, ctx];
}

function configureColorTex(tex: THREE.CanvasTexture, maxAnisotropy: number, repeat = false): THREE.CanvasTexture {
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.anisotropy = Math.min(8, maxAnisotropy);
  if (repeat) {
    tex.wrapS = THREE.RepeatWrapping;
    tex.wrapT = THREE.RepeatWrapping;
  } else {
    tex.wrapS = THREE.ClampToEdgeWrapping;
    tex.wrapT = THREE.ClampToEdgeWrapping;
  }
  tex.needsUpdate = true;
  return tex;
}

/**
 * Hand-painted radiating spruce/pine bough tier sprite with layered dark needles
 * and soft pillowy snow caps perched along the upper slopes of each droop.
 */
function buildPineBoughTexture(seed: number, snowAmount: number): THREE.CanvasTexture {
  const size = 512;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(seed);
  ctx.clearRect(0, 0, size, size);

  const cx = size * 0.5;
  const topY = size * 0.14;

  // Draw several drooping sprays radiating from the center top downward.
  const sprays = 15;
  for (let pass = 0; pass < 3; pass++) {
    // pass 0: deep dark under-canopy, pass 1: mid spruce, pass 2: painted snow cushions
    for (let i = 0; i < sprays; i++) {
      const t = i / (sprays - 1);
      const fanAngle = (t - 0.5) * Math.PI * 0.88;
      const len = size * (0.48 + Math.sin(t * Math.PI) * 0.30 + (rng() - 0.5) * 0.08);
      const endX = cx + Math.sin(fanAngle) * len * 0.92;
      const endY = topY + Math.cos(fanAngle * 0.72) * len * 0.88;
      const ctrlX = cx + Math.sin(fanAngle) * len * 0.45;
      const ctrlY = topY + Math.cos(fanAngle) * len * 0.25 - size * 0.03;

      if (pass < 2) {
        const needleCount = pass === 0 ? 48 : 42;
        for (let n = 0; n < needleCount; n++) {
          const u = 0.08 + (n / needleCount) * 0.92;
          const inv = 1 - u;
          const bx = inv * inv * cx + 2 * inv * u * ctrlX + u * u * endX;
          const by = inv * inv * topY + 2 * inv * u * ctrlY + u * u * endY;
          const droop = 0.55 + u * 0.55;
          const nLen = size * (0.045 + (1 - Math.abs(u - 0.5)) * 0.055) * (0.7 + rng() * 0.55);

          for (let side = -1; side <= 1; side += 2) {
            const ang = fanAngle + side * (0.55 + rng() * 0.48) * droop + (rng() - 0.5) * 0.2;
            const nx = bx + Math.sin(ang) * nLen;
            const ny = by + Math.abs(Math.cos(ang * 0.65)) * nLen * 0.92;

            ctx.beginPath();
            ctx.moveTo(bx, by);
            ctx.quadraticCurveTo((bx + nx) * 0.5 + (rng() - 0.5) * 8, (by + ny) * 0.5 - 3, nx, ny);
            ctx.lineWidth = pass === 0 ? 11 + rng() * 8 : 6.5 + rng() * 5.5;
            ctx.lineCap = 'round';
            if (pass === 0) {
              const g = Math.floor(38 + rng() * 18);
              const b = Math.floor(39 + rng() * 16);
              const r = Math.floor(19 + rng() * 12);
              ctx.strokeStyle = `rgba(${r},${g},${b},0.94)`;
            } else {
              const g = Math.floor(66 + rng() * 34 + (1 - u) * 10);
              const b = Math.floor(60 + rng() * 28);
              const r = Math.floor(35 + rng() * 22);
              ctx.strokeStyle = `rgba(${r},${g},${b},0.90)`;
            }
            ctx.stroke();
          }
        }
      } else {
        // Soft painted snow cushions resting on top of the upper drooping sprays.
        const blobs = Math.floor((6 + rng() * 4) * snowAmount);
        for (let k = 0; k < blobs; k++) {
          const u = 0.08 + (k / Math.max(1, blobs)) * 0.78 + (rng() - 0.5) * 0.06;
          if (u < 0.05 || u > 0.95) continue;
          const inv = 1 - u;
          const bx = inv * inv * cx + 2 * inv * u * ctrlX + u * u * endX;
          const by = inv * inv * topY + 2 * inv * u * ctrlY + u * u * endY - size * 0.018;
          const radX = size * (0.042 + rng() * 0.036) * (0.65 + (1 - u * 0.35) * 0.55);
          const radY = radX * (0.45 + rng() * 0.25);

          // Cool shaded underside
          ctx.beginPath();
          ctx.ellipse(bx, by + radY * 0.36, radX * 1.02, radY * 0.85, fanAngle * 0.25, 0, Math.PI * 2);
          ctx.fillStyle = `rgba(148,169,196,${0.62 + rng() * 0.2})`;
          ctx.fill();

          // Warm cream snow pillow top
          ctx.beginPath();
          ctx.ellipse(bx, by, radX, radY * 0.78, fanAngle * 0.25, 0, Math.PI * 2);
          const bright = 228 + Math.floor(rng() * 22);
          ctx.fillStyle = `rgba(${bright},${bright - 5},${bright - 10},${0.86 + rng() * 0.12})`;
          ctx.fill();
        }
      }
    }
  }

  // Slight upper-center cap to keep crown seamless.
  const grad = ctx.createRadialGradient(cx, topY + 12, 4, cx, topY + 20, size * 0.18);
  grad.addColorStop(0, 'rgba(232,226,225,0.92)');
  grad.addColorStop(0.55, 'rgba(155,176,202,0.58)');
  grad.addColorStop(1, 'rgba(155,176,202,0.0)');
  ctx.fillStyle = grad;
  ctx.beginPath();
  ctx.arc(cx, topY + 20, size * 0.18, 0, Math.PI * 2);
  ctx.fill();

  return new THREE.CanvasTexture(c);
}

/** Painted vertical furrowed pine bark. */
function buildBarkTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(902);
  ctx.fillStyle = '#3c2e25';
  ctx.fillRect(0, 0, size, size);

  for (let i = 0; i < 160; i++) {
    const x = rng() * size;
    const w = 3 + rng() * 12;
    const shade = Math.floor(rng() * 34 - 16);
    ctx.fillStyle = `rgb(${56 + shade},${42 + shade},${34 + shade})`;
    ctx.fillRect(x, 0, w, size);
  }
  for (let i = 0; i < 240; i++) {
    const x = rng() * size;
    const y = rng() * size;
    const h = 18 + rng() * 64;
    ctx.strokeStyle = rng() > 0.35 ? 'rgba(25,18,14,0.45)' : 'rgba(98,74,56,0.28)';
    ctx.lineWidth = 1.5 + rng() * 2.5;
    ctx.beginPath();
    ctx.moveTo(x, y);
    ctx.lineTo(x + (rng() - 0.5) * 6, y + h);
    ctx.stroke();
  }
  return new THREE.CanvasTexture(c);
}

/** Dry golden winter meadow sedge & frosted grass tuft. */
function buildGrassTuftTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(411);
  ctx.clearRect(0, 0, size, size);

  const blades = 36;
  for (let i = 0; i < blades; i++) {
    const startX = size * (0.2 + rng() * 0.6);
    const startY = size * 0.98;
    const h = size * (0.34 + rng() * 0.56);
    const sway = (startX / size - 0.5) * size * 0.62 + (rng() - 0.5) * 58;
    const tipX = startX + sway;
    const tipY = startY - h;
    const midX = startX + sway * 0.38;
    const midY = startY - h * 0.58;

    const palettePick = rng();
    const g = ctx.createLinearGradient(startX, startY, tipX, tipY);
    if (palettePick < 0.45) {
      // Warm golden ochre dry sedge
      g.addColorStop(0, 'rgba(66,58,44,0.95)');
      g.addColorStop(0.55, 'rgba(148,118,78,0.92)');
      g.addColorStop(1, 'rgba(218,196,158,0.85)');
    } else if (palettePick < 0.78) {
      // Dusty sage winter grass
      g.addColorStop(0, 'rgba(48,58,48,0.95)');
      g.addColorStop(0.55, 'rgba(98,108,86,0.92)');
      g.addColorStop(1, 'rgba(186,196,184,0.85)');
    } else {
      // Frost-rimed silvery blade
      g.addColorStop(0, 'rgba(78,90,104,0.9)');
      g.addColorStop(0.6, 'rgba(168,184,200,0.88)');
      g.addColorStop(1, 'rgba(232,235,240,0.88)');
    }

    ctx.beginPath();
    ctx.moveTo(startX - 2.2, startY);
    ctx.quadraticCurveTo(midX - 1.5, midY, tipX, tipY);
    ctx.quadraticCurveTo(midX + 2.4, midY, startX + 3.0, startY);
    ctx.closePath();
    ctx.fillStyle = g;
    ctx.fill();
  }

  return new THREE.CanvasTexture(c);
}

/** Frosted snow-dusted low evergreen / bramble bush. */
function buildFrostBushTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(733);
  ctx.clearRect(0, 0, size, size);

  const cx = size * 0.5;
  const cy = size * 0.62;

  for (let i = 0; i < 65; i++) {
    const a = -Math.PI + rng() * Math.PI;
    const r = rng() * size * 0.34;
    const x = cx + Math.cos(a) * r * 1.15;
    const y = cy + Math.sin(a) * r * 0.85 + size * 0.14;
    const rad = 14 + rng() * 24;
    const dark = rng() * 0.4;
    ctx.fillStyle = `rgba(${Math.floor(42 + dark * 48)},${Math.floor(58 + dark * 46)},${Math.floor(52 + dark * 36)},0.92)`;
    ctx.beginPath();
    ctx.ellipse(x, y, rad, rad * 0.72, (rng() - 0.5) * 0.8, 0, Math.PI * 2);
    ctx.fill();
  }

  // Subtle reddish winter twigs / rosehip specks
  for (let i = 0; i < 16; i++) {
    const x = cx + (rng() - 0.5) * size * 0.55;
    const y = cy + (rng() - 0.6) * size * 0.42;
    ctx.fillStyle = rng() > 0.4 ? 'rgba(148,74,64,0.88)' : 'rgba(176,102,78,0.82)';
    ctx.beginPath();
    ctx.arc(x, y, 2.8 + rng() * 2.5, 0, Math.PI * 2);
    ctx.fill();
  }

  // Snow dusting pillows along the crown
  for (let i = 0; i < 24; i++) {
    const t = i / 23;
    const x = cx + (t - 0.5) * size * 0.62 + (rng() - 0.5) * 14;
    const y = cy - size * 0.16 + Math.pow(t - 0.5, 2) * size * 0.48 + (rng() - 0.5) * 18;
    const rx = 14 + rng() * 18;
    const ry = rx * 0.48;
    ctx.fillStyle = 'rgba(164,180,204,0.68)';
    ctx.beginPath();
    ctx.ellipse(x, y + 5, rx, ry, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = 'rgba(232,228,226,0.9)';
    ctx.beginPath();
    ctx.ellipse(x, y, rx * 0.92, ry * 0.82, 0, 0, Math.PI * 2);
    ctx.fill();
  }

  return new THREE.CanvasTexture(c);
}

/** Dried golden winter wildflowers / frosted seedheads catching evening light. */
function buildWinterFlowerTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(521);
  ctx.clearRect(0, 0, size, size);

  const stems = 9;
  for (let i = 0; i < stems; i++) {
    const sx = size * (0.25 + (i / (stems - 1)) * 0.5 + (rng() - 0.5) * 0.08);
    const sy = size * 0.98;
    const h = size * (0.45 + rng() * 0.4);
    const tx = sx + (rng() - 0.5) * 44;
    const ty = sy - h;
    ctx.strokeStyle = 'rgba(92,76,58,0.92)';
    ctx.lineWidth = 3 + rng() * 2;
    ctx.beginPath();
    ctx.moveTo(sx, sy);
    ctx.quadraticCurveTo((sx + tx) * 0.5 + (rng() - 0.5) * 20, (sy + ty) * 0.5, tx, ty);
    ctx.stroke();

    // Soft blossom/seed tuft
    const isWarm = rng() > 0.3;
    const petals = 5;
    for (let p = 0; p < petals; p++) {
      const a = (p / petals) * Math.PI * 2 + rng();
      const px = tx + Math.cos(a) * 7;
      const py = ty + Math.sin(a) * 6;
      ctx.fillStyle = isWarm ? 'rgba(232,202,164,0.92)' : 'rgba(218,176,170,0.9)';
      ctx.beginPath();
      ctx.arc(px, py, 5 + rng() * 3, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.fillStyle = 'rgba(246,232,208,0.95)';
    ctx.beginPath();
    ctx.arc(tx, ty, 4, 0, Math.PI * 2);
    ctx.fill();
  }
  return new THREE.CanvasTexture(c);
}

/**
 * Tileable painterly brush-stroke grain DataTexture (RGB: stroke noise + soft directional ridges).
 * Used in world-space terrain & water shaders for a hand-painted gouache texture feel.
 */
function buildBrushGrainTexture(): THREE.DataTexture {
  const size = 256;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      // Seamless periodic sampling blend
      const u = x / size;
      const v = y / size;
      const angle = 0.42;
      const ru = u * Math.cos(angle) - v * Math.sin(angle);
      const rv = u * Math.sin(angle) + v * Math.cos(angle);
      // Elongated brush strokes
      const s1 = fbm2D(ru * 14 + 3.1, rv * 3.8 + 1.7, 3, 409) * 0.5 + 0.5;
      const s2 = fbm2D(ru * 5.2 + 7.4, rv * 18.0 + 9.2, 3, 811) * 0.5 + 0.5;
      const s3 = fbm2D(u * 10.0, v * 10.0, 2, 1291) * 0.5 + 0.5;
      const idx = (y * size + x) * 4;
      data[idx] = Math.floor(Math.max(0, Math.min(255, s1 * 255)));
      data[idx + 1] = Math.floor(Math.max(0, Math.min(255, s2 * 255)));
      data[idx + 2] = Math.floor(Math.max(0, Math.min(255, s3 * 255)));
      data[idx + 3] = 255;
    }
  }
  const tex = new THREE.DataTexture(data, size, size, THREE.RGBAFormat);
  tex.wrapS = THREE.RepeatWrapping;
  tex.wrapT = THREE.RepeatWrapping;
  tex.magFilter = THREE.LinearFilter;
  tex.minFilter = THREE.LinearMipmapLinearFilter;
  tex.generateMipmaps = true;
  tex.needsUpdate = true;
  return tex;
}

/** Painted warm cedar log surface with grain and subtle chinking tint. */
function buildLogWallTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(1009);
  ctx.fillStyle = '#754c32';
  ctx.fillRect(0, 0, size, size);

  for (let i = 0; i < 180; i++) {
    const y = rng() * size;
    const h = 2 + rng() * 6;
    const s = Math.floor((rng() - 0.5) * 32);
    ctx.fillStyle = `rgba(${114 + s},${74 + Math.floor(s * 0.7)},${48 + Math.floor(s * 0.5)},0.55)`;
    ctx.fillRect(0, y, size, h);
  }
  // Soft darker crevice shading top/bottom of log cylinder
  const g = ctx.createLinearGradient(0, 0, 0, size);
  g.addColorStop(0, 'rgba(28,16,10,0.48)');
  g.addColorStop(0.22, 'rgba(195,134,88,0.12)');
  g.addColorStop(0.55, 'rgba(255,198,142,0.08)');
  g.addColorStop(1, 'rgba(28,16,10,0.52)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, size, size);

  // Subtle knots
  for (let k = 0; k < 5; k++) {
    const kx = 24 + rng() * (size - 48);
    const ky = 28 + rng() * (size - 56);
    ctx.fillStyle = 'rgba(54,32,20,0.58)';
    ctx.beginPath();
    ctx.ellipse(kx, ky, 10 + rng() * 8, 5 + rng() * 4, (rng() - 0.5) * 0.25, 0, Math.PI * 2);
    ctx.fill();
  }
  return new THREE.CanvasTexture(c);
}

/** End grain concentric rings for protruding saddle-notched log ends. */
function buildLogEndTexture(): THREE.CanvasTexture {
  const size = 128;
  const [c, ctx] = makeCanvas(size, size);
  const cx = size * 0.5;
  const cy = size * 0.5;
  ctx.fillStyle = '#9c6e49';
  ctx.fillRect(0, 0, size, size);

  for (let r = size * 0.48; r > 4; r -= 5.5) {
    ctx.strokeStyle = r % 11 < 5.5 ? 'rgba(68,42,26,0.55)' : 'rgba(182,134,90,0.35)';
    ctx.lineWidth = 2.6;
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.stroke();
  }
  return new THREE.CanvasTexture(c);
}

/** Hand-painted weathered cedar shake roof shingles. */
function buildWoodShingleTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(1555);
  ctx.fillStyle = '#3d2e28';
  ctx.fillRect(0, 0, size, size);

  const rows = 8;
  const rowH = size / rows;
  for (let r = 0; r < rows; r++) {
    let x = -(rng() * 18);
    while (x < size) {
      const w = 24 + rng() * 22;
      const shade = Math.floor((rng() - 0.5) * 24);
      ctx.fillStyle = `rgb(${64 + shade},${48 + shade},${42 + shade})`;
      ctx.fillRect(x, r * rowH + 1, w - 2, rowH - 2);
      ctx.fillStyle = 'rgba(20,14,12,0.55)';
      ctx.fillRect(x, (r + 1) * rowH - 3, w, 3);
      x += w;
    }
  }
  return new THREE.CanvasTexture(c);
}

/** Hand-painted river cobble stone texture for chimney and foundation. */
function buildStoneWallTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(2111);
  ctx.fillStyle = '#373b42'; // mortar
  ctx.fillRect(0, 0, size, size);

  const rows = 6;
  const rowH = size / rows;
  for (let r = 0; r < rows; r++) {
    let x = (r % 2) * -22;
    while (x < size + 20) {
      const w = 36 + rng() * 34;
      const h = rowH - 6 + (rng() - 0.5) * 5;
      const cy = r * rowH + rowH * 0.5 + (rng() - 0.5) * 3;
      const shade = Math.floor((rng() - 0.4) * 36);
      const warm = Math.floor(rng() * 16);
      ctx.fillStyle = `rgb(${94 + shade + warm},${96 + shade + Math.floor(warm * 0.4)},${104 + shade})`;
      ctx.beginPath();
      ctx.roundRect(x + 3, cy - h * 0.5, w - 6, h, 8 + rng() * 6);
      ctx.fill();

      // Subtle snow/frost highlight edge
      ctx.fillStyle = 'rgba(182,190,204,0.22)';
      ctx.beginPath();
      ctx.roundRect(x + 6, cy - h * 0.44, w - 16, h * 0.25, 5);
      ctx.fill();
      x += w;
    }
  }
  return new THREE.CanvasTexture(c);
}

/** Soft radial glow sprite for cabin lantern halo, window bloom reinforcement, and sun sparkle. */
function buildSoftGlowTexture(): THREE.CanvasTexture {
  const size = 128;
  const [c, ctx] = makeCanvas(size, size);
  const g = ctx.createRadialGradient(size / 2, size / 2, 2, size / 2, size / 2, size / 2);
  g.addColorStop(0, 'rgba(255,244,212,1.0)');
  g.addColorStop(0.28, 'rgba(255,194,108,0.68)');
  g.addColorStop(0.65, 'rgba(255,148,68,0.18)');
  g.addColorStop(1, 'rgba(255,128,48,0.0)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, size, size);
  return new THREE.CanvasTexture(c);
}

/** Soft wispy smoke puff sprite. */
function buildSmokePuffTexture(): THREE.CanvasTexture {
  const size = 128;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(888);
  ctx.clearRect(0, 0, size, size);
  for (let i = 0; i < 6; i++) {
    const ox = (rng() - 0.5) * 26;
    const oy = (rng() - 0.5) * 26;
    const r = 34 + rng() * 20;
    const g = ctx.createRadialGradient(64 + ox, 64 + oy, 2, 64 + ox, 64 + oy, r);
    g.addColorStop(0, 'rgba(244,236,236,0.42)');
    g.addColorStop(0.55, 'rgba(218,214,224,0.2)');
    g.addColorStop(1, 'rgba(180,190,210,0.0)');
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.arc(64 + ox, 64 + oy, r, 0, Math.PI * 2);
    ctx.fill();
  }
  return new THREE.CanvasTexture(c);
}

/** Warm cozy painted cabin window interior pane with soft curtains and hearth glow gradient. */
function buildWindowInteriorTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const g = ctx.createRadialGradient(size * 0.5, size * 0.62, 10, size * 0.5, size * 0.52, size * 0.72);
  g.addColorStop(0, '#fff2c9');
  g.addColorStop(0.32, '#ffc970');
  g.addColorStop(0.68, '#f0943b');
  g.addColorStop(1, '#c46324');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, size, size);

  // Faint soft curtain silhouettes on left/right edges
  ctx.fillStyle = 'rgba(116,52,24,0.28)';
  ctx.beginPath();
  ctx.moveTo(0, 0);
  ctx.lineTo(size * 0.24, 0);
  ctx.quadraticCurveTo(size * 0.14, size * 0.5, size * 0.22, size);
  ctx.lineTo(0, size);
  ctx.closePath();
  ctx.fill();

  ctx.beginPath();
  ctx.moveTo(size, 0);
  ctx.lineTo(size * 0.76, 0);
  ctx.quadraticCurveTo(size * 0.86, size * 0.5, size * 0.78, size);
  ctx.lineTo(size, size);
  ctx.closePath();
  ctx.fill();

  // Warm frost vignette in corners
  ctx.strokeStyle = 'rgba(255,232,192,0.28)';
  ctx.lineWidth = 10;
  ctx.strokeRect(5, 5, size - 10, size - 10);

  return new THREE.CanvasTexture(c);
}

/** Painted storybook landscape for the cabin interior walls (adapted from RoomPaint.Land(1..3)). */
function buildCabinLandscapeTexture(variant: 1 | 2 | 3): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(variant * 71);

  // Sky gradient: warm lavender/peach (1), twilight slate/peach (2), golden dawn (3)
  const skyGrad = ctx.createLinearGradient(0, 0, 0, size * 0.7);
  if (variant === 2) {
    skyGrad.addColorStop(0, 'rgb(86, 104, 150)');
    skyGrad.addColorStop(1, 'rgb(240, 180, 150)');
  } else if (variant === 3) {
    skyGrad.addColorStop(0, 'rgb(142, 128, 166)');
    skyGrad.addColorStop(1, 'rgb(246, 214, 160)');
  } else {
    skyGrad.addColorStop(0, 'rgb(150, 120, 160)');
    skyGrad.addColorStop(1, 'rgb(240, 180, 150)');
  }
  ctx.fillStyle = skyGrad;
  ctx.fillRect(0, 0, size, size);

  // Soft low sun or moon disc
  const sunX = 62 + rng() * 130;
  const sunY = 66 + rng() * 44;
  const halo = ctx.createRadialGradient(sunX, sunY, 6, sunX, sunY, 44);
  halo.addColorStop(0, 'rgba(255, 244, 216, 0.92)');
  halo.addColorStop(0.55, 'rgba(255, 224, 178, 0.35)');
  halo.addColorStop(1, 'rgba(255, 210, 160, 0)');
  ctx.fillStyle = halo;
  ctx.beginPath();
  ctx.arc(sunX, sunY, 44, 0, Math.PI * 2);
  ctx.fill();

  ctx.fillStyle = 'rgb(255, 238, 200)';
  ctx.beginPath();
  ctx.arc(sunX, sunY, 20, 0, Math.PI * 2);
  ctx.fill();

  // Three layered ridges + tiny painted pine silhouettes
  const lerp = (a: number, b: number, t: number) => Math.round(a + (b - a) * t);
  for (let hill = 0; hill < 3; hill++) {
    const t = hill / 2;
    const level = 128 + hill * 34;
    const phase = rng() * Math.PI * 2;
    ctx.fillStyle = `rgb(${lerp(140, 34, t)}, ${lerp(140, 66, t)}, ${lerp(170, 72, t)})`;
    ctx.beginPath();
    ctx.moveTo(0, size);
    for (let i = 0; i <= 16; i++) {
      ctx.lineTo(i * 16, level + Math.sin(i * 0.5 + phase) * 18);
    }
    ctx.lineTo(size, size);
    ctx.closePath();
    ctx.fill();

    // Subtle snow rim along upper ridge
    ctx.strokeStyle = `rgba(244, 232, 224, ${0.28 - t * 0.1})`;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    for (let i = 0; i <= 16; i++) {
      const px = i * 16;
      const py = level + Math.sin(i * 0.5 + phase) * 18;
      if (i === 0) ctx.moveTo(px, py);
      else ctx.lineTo(px, py);
    }
    ctx.stroke();

    // Pine silhouettes along the slope
    ctx.fillStyle = `rgb(${lerp(86, 18, t)}, ${lerp(100, 40, t)}, ${lerp(134, 54, t)})`;
    const treeCount = 10 - hill * 2;
    for (let i = 0; i < treeCount; i++) {
      const tx = rng() * size;
      const foot = level + Math.sin(tx / 32 + phase) * 18 + 8;
      const tall = 18 + hill * 16 + rng() * 12;
      ctx.beginPath();
      ctx.moveTo(tx - tall * 0.22, foot);
      ctx.lineTo(tx, foot - tall);
      ctx.lineTo(tx + tall * 0.22, foot);
      ctx.closePath();
      ctx.fill();
    }
  }

  // Painted winding meltwater river ribbon on variants 1 and 2
  if (variant !== 3) {
    ctx.fillStyle = 'rgb(110, 150, 170)';
    ctx.beginPath();
    ctx.moveTo(106, 192);
    ctx.lineTo(148, 192);
    ctx.lineTo(208, size);
    ctx.lineTo(44, size);
    ctx.closePath();
    ctx.fill();

    ctx.strokeStyle = 'rgba(232, 224, 214, 0.35)';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.moveTo(126, 198);
    ctx.quadraticCurveTo(132, 226, 118, size);
    ctx.stroke();
  }

  // Soft canvas grain & warm corner vignette
  ctx.strokeStyle = 'rgba(56, 40, 32, 0.16)';
  ctx.lineWidth = 8;
  ctx.strokeRect(4, 4, size - 8, size - 8);

  return new THREE.CanvasTexture(c);
}

/** Lush golden-green & teal-tipped meadow grass tuft (no frost/snow). */
function buildMeadowGrassTuftTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(1411);
  ctx.clearRect(0, 0, size, size);

  const blades = 46;
  for (let i = 0; i < blades; i++) {
    const startX = size * (0.16 + rng() * 0.68);
    const startY = size * 0.99;
    const h = size * (0.36 + rng() * 0.56);
    const sway = (startX / size - 0.5) * size * 0.58 + (rng() - 0.5) * 52;
    const tipX = startX + sway;
    const tipY = startY - h;
    const midX = startX + sway * 0.36;
    const midY = startY - h * 0.58;

    const palettePick = rng();
    const g = ctx.createLinearGradient(startX, startY, tipX, tipY);
    if (palettePick < 0.42) {
      // Sunlit golden meadow blade
      g.addColorStop(0, 'rgba(30,52,44,0.96)');
      g.addColorStop(0.55, 'rgba(104,126,64,0.95)');
      g.addColorStop(1, 'rgba(206,184,104,0.92)');
    } else if (palettePick < 0.78) {
      // Lush evergreen-sage blade
      g.addColorStop(0, 'rgba(22,48,52,0.96)');
      g.addColorStop(0.55, 'rgba(62,102,76,0.94)');
      g.addColorStop(1, 'rgba(138,166,112,0.9)');
    } else {
      // Cool teal-blue shaded blade matching reference foreground
      g.addColorStop(0, 'rgba(24,42,66,0.94)');
      g.addColorStop(0.6, 'rgba(46,84,96,0.92)');
      g.addColorStop(1, 'rgba(98,144,142,0.9)');
    }

    ctx.beginPath();
    ctx.moveTo(startX - 2.6, startY);
    ctx.quadraticCurveTo(midX - 1.6, midY, tipX, tipY);
    ctx.quadraticCurveTo(midX + 2.6, midY, startX + 3.2, startY);
    ctx.closePath();
    ctx.fillStyle = g;
    ctx.fill();
  }
  return new THREE.CanvasTexture(c);
}

/** Crimson/russet autumn shrub inspired by the red accent bushes in approved-look.jpg. */
function buildMeadowBushTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(1733);
  ctx.clearRect(0, 0, size, size);

  const cx = size * 0.5;
  const cy = size * 0.62;

  for (let i = 0; i < 68; i++) {
    const a = -Math.PI + rng() * Math.PI;
    const r = rng() * size * 0.36;
    const x = cx + Math.cos(a) * r * 1.15;
    const y = cy + Math.sin(a) * r * 0.85 + size * 0.14;
    const rad = 14 + rng() * 24;
    const warmPick = rng();
    if (warmPick < 0.58) {
      // Deep crimson / rosewood foliage
      ctx.fillStyle = `rgba(${Math.floor(148 + rng() * 44)},${Math.floor(42 + rng() * 24)},${Math.floor(54 + rng() * 24)},0.92)`;
    } else if (warmPick < 0.82) {
      // Warm coral highlight leaf
      ctx.fillStyle = `rgba(${Math.floor(188 + rng() * 34)},${Math.floor(72 + rng() * 28)},${Math.floor(66 + rng() * 24)},0.9)`;
    } else {
      // Deep dark green-teal under-branch
      ctx.fillStyle = `rgba(${Math.floor(30 + rng() * 22)},${Math.floor(52 + rng() * 26)},${Math.floor(56 + rng() * 22)},0.9)`;
    }
    ctx.beginPath();
    ctx.ellipse(x, y, rad, rad * 0.7, (rng() - 0.5) * 0.8, 0, Math.PI * 2);
    ctx.fill();
  }
  return new THREE.CanvasTexture(c);
}

/** Lush cluster of dainty cream & blush-pink meadow wildflowers (approved-look.jpg hillside). */
function buildMeadowFlowerTexture(): THREE.CanvasTexture {
  const size = 256;
  const [c, ctx] = makeCanvas(size, size);
  const rng = createRng(1521);
  ctx.clearRect(0, 0, size, size);

  const stems = 14;
  for (let i = 0; i < stems; i++) {
    const sx = size * (0.18 + (i / (stems - 1)) * 0.64 + (rng() - 0.5) * 0.08);
    const sy = size * 0.99;
    const h = size * (0.42 + rng() * 0.44);
    const tx = sx + (rng() - 0.5) * 48;
    const ty = sy - h;
    ctx.strokeStyle = rng() > 0.4 ? 'rgba(64,96,62,0.92)' : 'rgba(48,82,66,0.92)';
    ctx.lineWidth = 3 + rng() * 2;
    ctx.beginPath();
    ctx.moveTo(sx, sy);
    ctx.quadraticCurveTo((sx + tx) * 0.5 + (rng() - 0.5) * 20, (sy + ty) * 0.5, tx, ty);
    ctx.stroke();

    // Cream or blush-pink daisy cluster
    const isBlush = rng() > 0.52;
    const petals = 6;
    for (let p = 0; p < petals; p++) {
      const a = (p / petals) * Math.PI * 2 + rng() * 0.4;
      const px = tx + Math.cos(a) * 8;
      const py = ty + Math.sin(a) * 7;
      ctx.fillStyle = isBlush ? 'rgba(244,198,194,0.95)' : 'rgba(252,244,228,0.96)';
      ctx.beginPath();
      ctx.arc(px, py, 5.2 + rng() * 2.5, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.fillStyle = isBlush ? 'rgba(252,232,202,0.98)' : 'rgba(238,198,128,0.96)';
    ctx.beginPath();
    ctx.arc(tx, ty, 3.8, 0, Math.PI * 2);
    ctx.fill();
  }
  return new THREE.CanvasTexture(c);
}

export function createProceduralTextures(renderer: THREE.WebGLRenderer): ProceduralTextureSet {
  const maxAniso = renderer.capabilities.getMaxAnisotropy();

  const pineBough = configureColorTex(buildPineBoughTexture(101, 0.85), maxAniso);
  const pineBoughSnowHeavy = configureColorTex(buildPineBoughTexture(207, 1.3), maxAniso);
  const meadowPineBough = configureColorTex(buildPineBoughTexture(313, 0.0), maxAniso);
  const bark = configureColorTex(buildBarkTexture(), maxAniso, true);
  bark.repeat.set(1, 2);
  const grassTuft = configureColorTex(buildGrassTuftTexture(), maxAniso);
  const frostBush = configureColorTex(buildFrostBushTexture(), maxAniso);
  const winterFlower = configureColorTex(buildWinterFlowerTexture(), maxAniso);
  const meadowGrassTuft = configureColorTex(buildMeadowGrassTuftTexture(), maxAniso);
  const meadowBush = configureColorTex(buildMeadowBushTexture(), maxAniso);
  const meadowFlower = configureColorTex(buildMeadowFlowerTexture(), maxAniso);
  const brushGrain = buildBrushGrainTexture();
  const logWall = configureColorTex(buildLogWallTexture(), maxAniso, true);
  const logEnd = configureColorTex(buildLogEndTexture(), maxAniso);
  const woodShingle = configureColorTex(buildWoodShingleTexture(), maxAniso, true);
  woodShingle.repeat.set(3, 2);
  const stoneWall = configureColorTex(buildStoneWallTexture(), maxAniso, true);
  stoneWall.repeat.set(2, 2);
  const softGlow = configureColorTex(buildSoftGlowTexture(), maxAniso);
  const smokePuff = configureColorTex(buildSmokePuffTexture(), maxAniso);
  const windowInterior = configureColorTex(buildWindowInteriorTexture(), maxAniso);
  const cabinPaintings: [THREE.CanvasTexture, THREE.CanvasTexture, THREE.CanvasTexture] = [
    configureColorTex(buildCabinLandscapeTexture(1), maxAniso),
    configureColorTex(buildCabinLandscapeTexture(2), maxAniso),
    configureColorTex(buildCabinLandscapeTexture(3), maxAniso),
  ];

  const list: THREE.Texture[] = [
    pineBough,
    pineBoughSnowHeavy,
    meadowPineBough,
    bark,
    grassTuft,
    frostBush,
    winterFlower,
    meadowGrassTuft,
    meadowBush,
    meadowFlower,
    brushGrain,
    logWall,
    logEnd,
    woodShingle,
    stoneWall,
    softGlow,
    smokePuff,
    windowInterior,
    ...cabinPaintings,
  ];

  return {
    pineBough,
    pineBoughSnowHeavy,
    meadowPineBough,
    bark,
    grassTuft,
    frostBush,
    winterFlower,
    meadowGrassTuft,
    meadowBush,
    meadowFlower,
    brushGrain,
    logWall,
    logEnd,
    woodShingle,
    stoneWall,
    softGlow,
    smokePuff,
    windowInterior,
    cabinPaintings,
    dispose: () => {
      list.forEach((t) => t.dispose());
    },
  };
}
