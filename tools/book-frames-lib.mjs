// Shared by gen-book-awards.mjs and gen-book-frames.mjs: reads the drawn book frames (book-frames-png.zip: book_01_bronze_frame.png ... 268x172, a transparent middle),
// cuts off the faint haze round the art, finds the clear circle in the middle (where the avatar or the number goes) and the box of the art.
import { execFileSync } from 'node:child_process';
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

export const CUT_LO = 46, CUT_HI = 130;     // alpha below CUT_LO is haze and goes, from CUT_LO to CUT_HI it fades in

/** Unzips the frames into dir and returns [{ n, w, h, px (RGBA, cleaned), hole: { cx, cy, r }, box: { x0, y0, x1, y1 } }]. */
export function readBookFrames(zip, dir) {
  execFileSync('unzip', ['-oq', zip, '-d', dir]);
  const files = readdirSync(dir).filter(f => /^book_\d+_.*_frame\.png$/.test(f)).sort();
  return files.map(name => {
    const n = +name.match(/^book_(\d+)_/)[1];
    const src = join(dir, name);
    const head = readFileSync(src), w = head.readUInt32BE(16), h = head.readUInt32BE(20);
    const px = new Uint8Array(execFileSync('ffmpeg', ['-v', 'error', '-i', src, '-vf', 'format=rgba', '-f', 'rawvideo', '-'], { maxBuffer: 1 << 28 }));
    for (let i = 0; i < w * h; i++) {
      const a = px[i * 4 + 3];
      px[i * 4 + 3] = a <= CUT_LO ? 0 : a >= CUT_HI ? 255 : Math.round(255 * (a - CUT_LO) / (CUT_HI - CUT_LO));
    }
    const A = (x, y) => px[(y * w + x) * 4 + 3];
    const CLEAR = 16;       // a pixel this clear counts as the clear middle (the faint disc some frames have in the middle is not art)
    const seen = new Uint8Array(w * h);
    let hole = null;
    for (let y0 = 0; y0 < h; y0++) for (let x0 = 0; x0 < w; x0++) {
      if (seen[y0 * w + x0] || A(x0, y0) > CLEAR) continue;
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
          if (!seen[j] && A(xx, yy) <= CLEAR) { seen[j] = 1; st.push(j); }
        }
      }
      if (!touch && (!hole || cnt > hole.cnt)) hole = { cnt, sx, sy };
    }
    // the biggest circle round the centre of the clear middle that holds no art (the middle of some frames is wider than tall)
    const cx = hole.sx / hole.cnt, cy = hole.sy / hole.cnt;
    let rIn = Infinity;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) if (A(x, y) > CLEAR * 3) rIn = Math.min(rIn, Math.hypot(x + 0.5 - cx, y + 0.5 - cy));
    let x0 = w, x1 = 0, y0 = h, y1 = 0;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) if (A(x, y) > 0) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
    return { n, w, h, px, hole: { cx, cy, r: rIn, rArea: Math.sqrt(hole.cnt / Math.PI) }, box: { x0, y0, x1, y1 } };
  });
}

/** The pixels as a WebP (base64) after scaling by `scale` (a smoother enlargement keeps small frames from looking coarse); the part x0..x1, y0..y1 only. */
export function webpOf(frame, dir, region, scale, quality = 88) {
  const { x0, y0, x1, y1 } = region, cw = x1 - x0 + 1, ch = y1 - y0 + 1;
  const crop = new Uint8Array(cw * ch * 4);
  for (let y = 0; y < ch; y++) crop.set(frame.px.subarray(((y0 + y) * frame.w + x0) * 4, ((y0 + y) * frame.w + x0 + cw) * 4), y * cw * 4);
  const raw = join(dir, `${frame.n}.rgba`), out = join(dir, `${frame.n}-${x0}-${y0}.webp`);
  writeFileSync(raw, crop);
  execFileSync('ffmpeg', ['-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgba', '-s', `${cw}x${ch}`, '-i', raw,
    '-vf', `scale=${Math.round(cw * scale)}:${Math.round(ch * scale)}:flags=lanczos`, '-c:v', 'libwebp', '-quality', String(quality), '-compression_level', '6', out]);
  return readFileSync(out).toString('base64');
}
