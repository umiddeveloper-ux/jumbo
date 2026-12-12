// Makes the AVATAR frames of the books from the drawn book frames (Jumbo.Api/SeedData/Images/book-frames-png.zip), the same pictures as the award tiles
// (see gen-book-awards.mjs). For every book 1..14 two files, into the site (JumboWeb/JumboWeb/wwwroot/frames) and the app (Jumbo/Resources/Raw/frames):
//   frame-NN.svg  the whole frame. The clear middle is the avatar: its radius is 62 of 100 (as in the old files); the wings and the laurel stand out over it, so the
//                 square of the file is wider than 200 (viewBox 0 0 V V, V = 200 * k) - Jumbo.Shared/FrameGeometry.Scale(book) = k, and the clients draw the file k times
//                 bigger round the same centre.
//   ring-NN.svg   the plain ring for small avatars and the round book marks: the frame cut to a circle of 72 (the avatar clear circle is 60), always 0 0 200 200.
//
//   node tools/gen-book-frames.mjs [path/to/book-frames-png.zip]     prints the table of k for FrameGeometry
import { mkdirSync, mkdtempSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readBookFrames, webpOf } from './book-frames-lib.mjs';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const ZIP = process.argv[2] ?? join(ROOT, 'Jumbo.Api', 'SeedData', 'Images', 'book-frames-png.zip');
const OUTS = [join(ROOT, 'JumboWeb', 'JumboWeb', 'wwwroot', 'frames'), join(ROOT, 'Jumbo', 'Resources', 'Raw', 'frames')];
const HOLE = 62;            // the clear circle of the frame files (of 100)
const RING_HOLE = 60, RING_OUT = 74;    // the plain ring: the clear circle fills 60, the ring ends at 74
const UP = 1.6;
const MAX_K = 2;            // the file is at most twice as wide as the avatar box (the wings of the last books would grow over the whole row): a wider frame is drawn smaller
const f1 = x => (+x.toFixed(2)).toString();
const pad = n => String(n).padStart(2, '0');

const tmp = mkdtempSync(join(tmpdir(), 'bookframes-'));
try {
  const table = [];
  for (const fr of readBookFrames(ZIP, tmp)) {
    const { hole, box } = fr;
    const art = { x0: box.x0, y0: box.y0, x1: box.x1, y1: box.y1 };
    const b64 = webpOf(fr, tmp, art, UP);
    const cw = box.x1 - box.x0 + 1, ch = box.y1 - box.y0 + 1;

    // the whole frame: the clear circle (radius hole.r) becomes HOLE; the file is as wide as the art needs
    const holeR = Math.max(hole.r, 0.93 * hole.rArea);          // the clear middle is not always round: a little of the avatar may go under the ring
    let s = HOLE / holeR;
    const farthest = Math.max(hole.cx - box.x0, box.x1 + 1 - hole.cx, hole.cy - box.y0, box.y1 + 1 - hole.cy);
    s = Math.min(s, (MAX_K * 100 - 2) / farthest);
    const half = Math.max(hole.cx - box.x0, box.x1 + 1 - hole.cx, hole.cy - box.y0, box.y1 + 1 - hole.cy) * s;     // from the centre to the farthest edge of the art
    const V = Math.max(200, Math.ceil((2 * half + 4) / 4) * 4);
    const k = V / 200;
    const ix = V / 2 - (hole.cx - box.x0) * s, iy = V / 2 - (hole.cy - box.y0) * s;
    const frame = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 ${V} ${V}" width="${V}" height="${V}">`
      + `<image x="${f1(ix)}" y="${f1(iy)}" width="${f1(cw * s)}" height="${f1(ch * s)}" xlink:href="data:image/webp;base64,${b64}"/></svg>\n`;

    // the plain ring: the same picture cut to a circle round the clear middle
    const sr = RING_HOLE / (0.97 * hole.rArea);
    const rx = 100 - (hole.cx - box.x0) * sr, ry = 100 - (hole.cy - box.y0) * sr;
    const ring = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 200 200" width="200" height="200">`
      + `<defs><clipPath id="c"><circle cx="100" cy="100" r="${RING_OUT}"/></clipPath></defs>`
      + `<g clip-path="url(#c)"><image x="${f1(rx)}" y="${f1(ry)}" width="${f1(cw * sr)}" height="${f1(ch * sr)}" xlink:href="data:image/webp;base64,${b64}"/></g></svg>\n`;

    for (const dir of OUTS) {
      mkdirSync(dir, { recursive: true });
      writeFileSync(join(dir, `frame-${pad(fr.n)}.svg`), frame);
      writeFileSync(join(dir, `ring-${pad(fr.n)}.svg`), ring);
    }
    table.push([fr.n, k]);
    console.log(`book ${pad(fr.n)}: hole r=${holeR.toFixed(1)} (in ${hole.r.toFixed(1)}, area ${hole.rArea.toFixed(1)}) s=${s.toFixed(2)}  k=${k}  frame ${(frame.length / 1024).toFixed(0)} KB  ring ${(ring.length / 1024).toFixed(0)} KB`);
  }
  console.log('\nFrameGeometry scales: ' + table.map(([n, k]) => `${k}`).join(', '));
} finally { rmSync(tmp, { recursive: true, force: true }); }
