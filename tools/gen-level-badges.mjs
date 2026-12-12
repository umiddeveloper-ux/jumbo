// Makes the pictures of the LEVEL awards from the drawn badges (Jumbo.Api/SeedData/Images/level-badges.zip: a1 a2 b1 b2 c1 c2, 1024x1024 on a black background).
// Each badge gets a transparent background (the black that touches the border is removed, the dark parts inside the shield stay) and is scaled
// to SIZE px; it is written as  level-a1.svg ...  (an svg that holds the picture, so the site, the pop-up and the app draw it like the other
// award frames) into the files of the site and of the app:
//   JumboWeb/JumboWeb/wwwroot/frames/level-XX.svg   and   Jumbo/Resources/Raw/frames/level-XX.svg
//
//   node tools/gen-level-badges.mjs [path/to/level-badges.zip]
//
// Needs node, unzip and ffmpeg on the PATH.
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const ZIP = process.argv[2] ?? join(ROOT, 'Jumbo.Api', 'SeedData', 'Images', 'level-badges.zip');
const OUTS = [join(ROOT, 'JumboWeb', 'JumboWeb', 'wwwroot', 'frames'), join(ROOT, 'Jumbo', 'Resources', 'Raw', 'frames')];
const LEVELS = ['a1', 'a2', 'b1', 'b2', 'c1', 'c2'];
const SIZE = 320;
const BG = 34;          // the background is black: a pixel whose brightest channel is below this and that touches the border (through such pixels) is background
const SOFT = 110;       // from BG to SOFT the edge fades in (the glow around the shield stays soft)

const tmp = mkdtempSync(join(tmpdir(), 'badges-'));
try {
  execFileSync('unzip', ['-oq', ZIP, '-d', tmp]);
  for (const level of LEVELS) {
    const src = join(tmp, `${level}.png`);
    const raw = execFileSync('ffmpeg', ['-v', 'error', '-i', src, '-vf', `scale=${SIZE}:${SIZE}:flags=lanczos,format=rgba`, '-f', 'rawvideo', '-'], { maxBuffer: 1 << 28 });
    const px = new Uint8Array(raw);
    const n = SIZE * SIZE;
    const bright = i => Math.max(px[i * 4], px[i * 4 + 1], px[i * 4 + 2]);

    // flood fill of the background from the border
    const bg = new Uint8Array(n);
    const stack = [];
    const push = i => { if (!bg[i] && bright(i) < BG) { bg[i] = 1; stack.push(i); } };
    for (let k = 0; k < SIZE; k++) { push(k); push((SIZE - 1) * SIZE + k); push(k * SIZE); push(k * SIZE + SIZE - 1); }
    while (stack.length) {
      const i = stack.pop(), x = i % SIZE, y = (i / SIZE) | 0;
      if (x > 0) push(i - 1); if (x < SIZE - 1) push(i + 1); if (y > 0) push(i - SIZE); if (y < SIZE - 1) push(i + SIZE);
    }
    // the background is clear; the pixels next to it fade in by their brightness (no black fringe)
    for (let i = 0; i < n; i++) {
      if (bg[i]) { px[i * 4 + 3] = 0; continue; }
      const x = i % SIZE, y = (i / SIZE) | 0;
      let near = false;
      for (let dy = -3; dy <= 3 && !near; dy++) for (let dx = -3; dx <= 3; dx++) {
        const xx = x + dx, yy = y + dy;
        if (xx >= 0 && xx < SIZE && yy >= 0 && yy < SIZE && bg[yy * SIZE + xx]) { near = true; break; }
      }
      if (near) px[i * 4 + 3] = Math.round(255 * Math.min(1, Math.max(0, (bright(i) - BG) / (SOFT - BG))));
    }

    const rawFile = join(tmp, `${level}.rgba`), pngFile = join(tmp, `${level}-t.webp`);
    writeFileSync(rawFile, px);
    execFileSync('ffmpeg', ['-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgba', '-s', `${SIZE}x${SIZE}`, '-i', rawFile, '-c:v', 'libwebp', '-quality', '82', '-compression_level', '6', pngFile]);
    const b64 = readFileSync(pngFile).toString('base64');
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 ${SIZE} ${SIZE}" width="${SIZE}" height="${SIZE}"><image width="${SIZE}" height="${SIZE}" xlink:href="data:image/webp;base64,${b64}"/></svg>\n`;
    for (const dir of OUTS) { mkdirSync(dir, { recursive: true }); writeFileSync(join(dir, `level-${level}.svg`), svg); }
    console.log(`level-${level}.svg  ${(svg.length / 1024).toFixed(0)} KB`);
  }
} finally { rmSync(tmp, { recursive: true, force: true }); }
