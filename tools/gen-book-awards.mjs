// Makes the pictures of the awards "Book N: Completed" from the drawn book frames (Jumbo.Api/SeedData/Images/book-frames-png.zip: book_01_bronze_frame.png ... book_14_jumbo_legend_frame.png,
// 268x172 with a transparent middle). Each frame is cleaned (the faint haze round the art is cut off), cropped to its art, made square and given the number of the
// book in the clear middle (in the colour of the frame). It is written as  award-01.svg ... award-14.svg  (an svg that holds the picture, so the site, the pop-up and the app
// draw it like the other award files) into the files of the site and of the app:
//   JumboWeb/JumboWeb/wwwroot/frames/award-NN.svg   and   Jumbo/Resources/Raw/frames/award-NN.svg
//
//   node tools/gen-book-awards.mjs [path/to/book-frames-png.zip]
//
// Needs node, unzip and ffmpeg on the PATH.
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readdirSync, readFileSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const ZIP = process.argv[2] ?? join(ROOT, 'Jumbo.Api', 'SeedData', 'Images', 'book-frames-png.zip');
const OUTS = [join(ROOT, 'JumboWeb', 'JumboWeb', 'wwwroot', 'frames'), join(ROOT, 'Jumbo', 'Resources', 'Raw', 'frames')];
const UP = 1.6;               // the frames are small (268 px wide): a smoother enlargement keeps the pop-up (150 px, 2x screens) from looking coarse
const CUT_LO = 34, CUT_HI = 120;     // alpha below CUT_LO is haze and goes, from CUT_LO to CUT_HI it fades in
const NUMBER = {              // the colour of the number: [fill, outline] by the book
  1: ['#e8a868', '#6e3f19'], 2: ['#e6ebf5', '#626b7e'], 3: ['#ffd23f', '#8a5a00'], 4: ['#5ff0a0', '#06623a'], 5: ['#8dbbff', '#142f7a'],
  6: ['#ff7f90', '#7a0f22'], 7: ['#eef4ff', '#5b6da3'], 8: ['#cf8cff', '#42176f'], 9: ['#ffcb3a', '#b01c08'], 10: ['#d9f7ff', '#2f86c9'],
  11: ['#dccaff', '#5436a8'], 12: ['#ffd24d', '#c43a0c'], 13: ['#ffd23f', '#7a0f22'], 14: ['#ffe27a', '#341066'],
};

const tmp = mkdtempSync(join(tmpdir(), 'bookawards-'));
try {
  execFileSync('unzip', ['-oq', ZIP, '-d', tmp]);
  const files = readdirSync(tmp).filter(f => /^book_\d+_.*_frame\.png$/.test(f)).sort();
  for (const name of files) {
    const n = +name.match(/^book_(\d+)_/)[1];
    const src = join(tmp, name);
    const head = readFileSync(src), w = head.readUInt32BE(16), h = head.readUInt32BE(20);
    const px = new Uint8Array(execFileSync('ffmpeg', ['-v', 'error', '-i', src, '-vf', 'format=rgba', '-f', 'rawvideo', '-'], { maxBuffer: 1 << 28 }));

    // the haze goes
    for (let i = 0; i < w * h; i++) {
      const a = px[i * 4 + 3];
      px[i * 4 + 3] = a <= CUT_LO ? 0 : a >= CUT_HI ? 255 : Math.round(255 * (a - CUT_LO) / (CUT_HI - CUT_LO));
    }
    // the clear middle: the biggest transparent area that does not touch the border (its centre is where the number goes)
    const A = (x, y) => px[(y * w + x) * 4 + 3];
    const seen = new Uint8Array(w * h);
    let hole = null;
    for (let y0 = 0; y0 < h; y0++) for (let x0 = 0; x0 < w; x0++) {
      if (seen[y0 * w + x0] || A(x0, y0) > 0) continue;
      const st = [y0 * w + x0]; seen[y0 * w + x0] = 1;
      let cnt = 0, sx = 0, sy = 0, touch = false;
      while (st.length) {
        const i = st.pop(), x = i % w, y = (i / w) | 0;
        cnt++; sx += x; sy += y;
        if (x === 0 || y === 0 || x === w - 1 || y === h - 1) touch = true;
        for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
          const xx = x + dx, yy = y + dy;
          if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
          const j = yy * w + xx;
          if (!seen[j] && A(xx, yy) === 0) { seen[j] = 1; st.push(j); }
        }
      }
      if (!touch && (!hole || cnt > hole.cnt)) hole = { cnt, cx: sx / cnt, cy: sy / cnt };
    }
    // the art: its bounding box
    let x0 = w, x1 = 0, y0 = h, y1 = 0;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) if (A(x, y) > 0) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
    const cw = x1 - x0 + 1, ch = y1 - y0 + 1;
    const crop = new Uint8Array(cw * ch * 4);
    for (let y = 0; y < ch; y++) crop.set(px.subarray(((y0 + y) * w + x0) * 4, ((y0 + y) * w + x0 + cw) * 4), y * cw * 4);

    const ow = Math.round(cw * UP), oh = Math.round(ch * UP);
    writeFileSync(join(tmp, `${n}.rgba`), crop);
    execFileSync('ffmpeg', ['-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgba', '-s', `${cw}x${ch}`, '-i', join(tmp, `${n}.rgba`),
      '-vf', `scale=${ow}:${oh}:flags=lanczos`, '-c:v', 'libwebp', '-quality', '88', '-compression_level', '6', join(tmp, `${n}.webp`)]);
    const b64 = readFileSync(join(tmp, `${n}.webp`)).toString('base64');

    // a square canvas: the art in the middle of it, the number in the middle of the clear circle
    const S = Math.max(ow, oh) + 8, ix = (S - ow) / 2, iy = (S - oh) / 2;
    const hx = ix + (hole.cx - x0) * UP, hy = iy + (hole.cy - y0) * UP;
    const r = Math.sqrt(hole.cnt / Math.PI) * UP;                       // the radius of the clear middle
    const fs = Math.max(Math.round(r * (n >= 10 ? 1.05 : 1.3)), Math.round(S * 0.16));
    const [fill, line] = NUMBER[n] ?? NUMBER[3];
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 ${S} ${S}" width="${S}" height="${S}">`
      + `<image x="${ix}" y="${iy}" width="${ow}" height="${oh}" xlink:href="data:image/webp;base64,${b64}"/>`
      + `<text x="${hx.toFixed(1)}" y="${(hy + fs * 0.36).toFixed(1)}" text-anchor="middle" font-family="Nunito, 'Arial Black', Arial, sans-serif" font-weight="900" font-size="${fs}" fill="${fill}" stroke="${line}" stroke-width="${Math.max(3, Math.round(fs * 0.09))}" stroke-linejoin="round" paint-order="stroke">${n}</text></svg>\n`;
    for (const dir of OUTS) { mkdirSync(dir, { recursive: true }); writeFileSync(join(dir, `award-${String(n).padStart(2, '0')}.svg`), svg); }
    console.log(`award-${String(n).padStart(2, '0')}.svg  ${(svg.length / 1024).toFixed(0)} KB  hole r=${r.toFixed(0)} at ${hx.toFixed(0)},${hy.toFixed(0)} of ${S}`);
  }
} finally { rmSync(tmp, { recursive: true, force: true }); }
