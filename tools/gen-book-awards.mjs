// Makes the pictures of the awards "Book N: Completed" from the drawn book frames (Jumbo.Api/SeedData/Images/book-frames-png.zip: book_01_bronze_frame.png ... book_14_jumbo_legend_frame.png,
// 268x172 with a transparent middle). Each frame is cleaned (the faint haze round the art is cut off), cropped to its art, made square and given the number of the
// book in the clear middle (in the colour of the frame). It is written as  award-01.svg ... award-14.svg  (an svg that holds the picture, so the site, the pop-up and the app
// draw it like the other award files) into the files of the site and of the app:
//   JumboWeb/JumboWeb/wwwroot/frames/award-NN.svg   and   Jumbo/Resources/Raw/frames/award-NN.svg
// The avatar frames of the same books are made by gen-book-frames.mjs.
//
//   node tools/gen-book-awards.mjs [path/to/book-frames-png.zip]
//
// Needs node, unzip and ffmpeg on the PATH.
import { mkdirSync, mkdtempSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readBookFrames, webpOf } from './book-frames-lib.mjs';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const ZIP = process.argv[2] ?? join(ROOT, 'Jumbo.Api', 'SeedData', 'Images', 'book-frames-png.zip');
const OUTS = [join(ROOT, 'JumboWeb', 'JumboWeb', 'wwwroot', 'frames'), join(ROOT, 'Jumbo', 'Resources', 'Raw', 'frames')];
const UP = 1.6;               // the frames are small (268 px wide): a smoother enlargement keeps the pop-up (150 px, 2x screens) from looking coarse
const NUMBER = {              // the colour of the number: [fill, outline] by the book
  1: ['#e8a868', '#6e3f19'], 2: ['#e6ebf5', '#626b7e'], 3: ['#ffd23f', '#8a5a00'], 4: ['#5ff0a0', '#06623a'], 5: ['#8dbbff', '#142f7a'],
  6: ['#ff7f90', '#7a0f22'], 7: ['#eef4ff', '#5b6da3'], 8: ['#cf8cff', '#42176f'], 9: ['#ffcb3a', '#b01c08'], 10: ['#d9f7ff', '#2f86c9'],
  11: ['#dccaff', '#5436a8'], 12: ['#ffd24d', '#c43a0c'], 13: ['#ffd23f', '#7a0f22'], 14: ['#ffe27a', '#341066'],
};

const tmp = mkdtempSync(join(tmpdir(), 'bookawards-'));
try {
  for (const fr of readBookFrames(ZIP, tmp)) {
    const { n, hole, box } = fr;
    const cw = box.x1 - box.x0 + 1, ch = box.y1 - box.y0 + 1;
    const b64 = webpOf(fr, tmp, box, UP);
    const ow = Math.round(cw * UP), oh = Math.round(ch * UP);

    // a square canvas: the art in the middle of it, the number in the middle of the clear circle
    const S = Math.max(ow, oh) + 8, ix = (S - ow) / 2, iy = (S - oh) / 2;
    const hx = ix + (hole.cx - box.x0) * UP, hy = iy + (hole.cy - box.y0) * UP;
    const r = hole.rArea * UP;
    const fs = Math.max(Math.round(r * (n >= 10 ? 1.05 : 1.3)), Math.round(S * 0.16));
    const [fill, line] = NUMBER[n] ?? NUMBER[3];
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 ${S} ${S}" width="${S}" height="${S}">`
      + `<image x="${ix}" y="${iy}" width="${ow}" height="${oh}" xlink:href="data:image/webp;base64,${b64}"/>`
      + `<text x="${hx.toFixed(1)}" y="${(hy + fs * 0.36).toFixed(1)}" text-anchor="middle" font-family="Nunito, 'Arial Black', Arial, sans-serif" font-weight="900" font-size="${fs}" fill="${fill}" stroke="${line}" stroke-width="${Math.max(3, Math.round(fs * 0.09))}" stroke-linejoin="round" paint-order="stroke">${n}</text></svg>\n`;
    for (const dir of OUTS) { mkdirSync(dir, { recursive: true }); writeFileSync(join(dir, `award-${String(n).padStart(2, '0')}.svg`), svg); }
    console.log(`award-${String(n).padStart(2, '0')}.svg  ${(svg.length / 1024).toFixed(0)} KB`);
  }
} finally { rmSync(tmp, { recursive: true, force: true }); }
