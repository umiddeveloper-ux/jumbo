// Loads the CONFIRMED Russian and Uzbek translations (the printed books, one .docx per book, zipped by language) into the project:
//   Jumbo.Api/SeedData/Books/ru/*.zip   -> English words/examples (the English of the Russian book is the English of the database) + Russian
//   Jumbo.Api/SeedData/Books/uz/*.zip   -> Uzbek words/examples. The Uzbek books are written in the NEW alphabet (ö ğ ş ç); the old Uzbek (language 3)
//                                          gets the same text turned back (ö→o‘ ğ→g‘ ş→sh ç→ch), the new Uzbek (language 5) gets the text as it is.
// Writes:
//   1. the book files book_NN_*.json (en, ru, uz, example_en, example_ru, example_uz) - for a fresh database and for the tests;
//   2. SeedData/Books/uzbek-new-fixes.json - the words where the automatic conversion old→new gives another text than the book (so a database made
//      from the files has exactly the text of the book in language 5 too);
//   3. an SQL file that changes the TEXT of the existing rows in place (languages 1, 2, 3, 5; matched by the word number): nobody's progress is
//      touched (rows keep their ids, unlike a book reload). Default: .local-test/translations.sql
// Turkish is not touched. Run:  node tools/apply-translations.mjs [out.sql]
// Apply:  docker exec -i jumbo-postgres psql -U littlepolyglot -d littlepolyglot -v ON_ERROR_STOP=1 < .local-test/translations.sql
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execFileSync } from 'node:child_process';

const root = path.resolve(import.meta.dirname, '..');
const booksDir = path.join(root, 'Jumbo.Api/SeedData/Books');
const outSql = path.resolve(process.argv[2] ?? path.join(root, '.local-test/translations.sql'));
const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'jumbo-tr-'));

// ───────────── docx ─────────────
const unesc = s => s.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&apos;/g, "'").replace(/&amp;/g, '&');
const textOf = frag => unesc([...frag.matchAll(/<w:t(?: [^>]*)?>([^<]*)<\/w:t>/g)].map(m => m[1]).join('')).replace(/\s+/g, ' ').trim();
const sysTar = path.join(process.env.SystemRoot ?? 'C:\\Windows', 'System32', 'tar.exe');
const tar = fs.existsSync(sysTar) ? sysTar : 'tar';          // bsdtar reads zip (a GNU tar would take "D:" for a host name)

function documentXml(file) {
  const dir = fs.mkdtempSync(path.join(tmp, 'd-'));
  execFileSync(tar, ['-xf', file, '-C', dir, 'word/document.xml']);
  return fs.readFileSync(path.join(dir, 'word/document.xml'), 'utf8');
}

// rows of the word tables: [☐, №, word, sentence, ☐, №, translation, translated sentence]
function parseBook(file) {
  const xml = documentXml(file);
  const words = [];
  for (const t of xml.matchAll(/<w:tbl>[\s\S]*?<\/w:tbl>/g)) {
    const rows = [...t[0].matchAll(/<w:tr[ >][\s\S]*?<\/w:tr>/g)].map(r => [...r[0].matchAll(/<w:tc>[\s\S]*?<\/w:tc>/g)].map(c => textOf(c[0])));
    for (const r of rows.filter(r => r.length >= 8 && /^\d+$/.test(r[1]) && /^\d+$/.test(r[5]))) {
      if (r[1] !== r[5]) throw new Error(`${path.basename(file)}: row ${r[1]} / ${r[5]} - the numbers differ`);
      words.push({ id: +r[1], en: r[2], example_en: r[3], tr: r[6], example_tr: r[7] });
    }
  }
  return words;
}

function loadZip(zip) {
  const dir = fs.mkdtempSync(path.join(tmp, 'z-'));
  execFileSync(tar, ['-xf', zip, '-C', dir]);
  const out = new Map();                                   // word number -> row
  for (const f of fs.readdirSync(dir, { recursive: true }).filter(f => /\.docx$/i.test(f) && !path.basename(f).startsWith('~$'))) {
    for (const w of parseBook(path.join(dir, f))) {
      if (out.has(w.id)) throw new Error(`${zip}: word ${w.id} twice`);
      out.set(w.id, w);
    }
  }
  return out;
}

const zipOf = lang => {
  const dir = path.join(booksDir, lang);
  const z = fs.readdirSync(dir).filter(f => /\.zip$/i.test(f));
  if (z.length !== 1) throw new Error(`${dir}: expected exactly one zip, found ${z.length}`);
  return path.join(dir, z[0]);
};
const ru = loadZip(zipOf('ru'));
const uzNew = loadZip(zipOf('uz'));

// ───────────── the Uzbek alphabets (the same rules as Jumbo.Shared/UzbekAlphabet.cs) ─────────────
const toOld = s => s.replace(/ö/g, 'o‘').replace(/Ö/g, 'O‘').replace(/ğ/g, 'g‘').replace(/Ğ/g, 'G‘').replace(/ş/g, 'sh').replace(/Ş/g, 'Sh').replace(/ç/g, 'ch').replace(/Ç/g, 'Ch');
const PROTECTED = /<[^>]*>|&#?\w+;|https?:\/\/\S+|www\.\S+|\S+@\S+|\{[^}]*\}|\b(?:Chrome|Chromebook|Cloudflare|Shazam|WhatsApp|Dashboard)\b/g;
const turned = c => c === '‘' || c === 'ʻ' || c === '`' || c === "'";
function convertPart(s) {
  let o = '';
  for (let i = 0; i < s.length; i++) {
    const c = s[i], n = s[i + 1] ?? '\0';
    if ('oOgG'.includes(c) && turned(n)) { o += { o: 'ö', O: 'Ö', g: 'ğ', G: 'Ğ' }[c]; i++; }
    else if ((c === 's' || c === 'S') && (n === 'h' || n === 'H')) { o += c === 's' ? 'ş' : 'Ş'; i++; }
    else if ((c === 'c' || c === 'C') && (n === 'h' || n === 'H')) { o += c === 'c' ? 'ç' : 'Ç'; i++; }
    else o += c;
  }
  return o;
}
function toNew(text) {
  if (!text) return text ?? '';
  let out = '', from = 0;
  for (const m of text.matchAll(PROTECTED)) { out += convertPart(text.slice(from, m.index)) + m[0]; from = m.index + m[0].length; }
  return out + convertPart(text.slice(from));
}

// ───────────── the book files ─────────────
const problems = [];
const files = fs.readdirSync(booksDir).filter(f => /^book_\d+_.*\.json$/.test(f)).sort();
const ids = new Set();
const changed = { en: 0, ru: 0, uz: 0, example_en: 0, example_ru: 0, example_uz: 0 };
const fixes = [];
const sql = ['-- generated by tools/apply-translations.mjs: the confirmed Russian and Uzbek books (text only, ids and progress stay)', 'BEGIN;'];
const q = s => { if (s.includes('$q$')) throw new Error('$q$ in text: ' + s); return `$q$${s}$q$`; };
const firstSymbol = w => (w ? w[0].toUpperCase() : '');
const upd = (lang, id, name, example) =>
  `UPDATE words SET word_name = ${q(name)}, first_symbol = ${q(firstSymbol(name))}, example = ${example ? q(example) : 'NULL'} WHERE language_id = ${lang} AND word_number = ${id} AND (word_name IS DISTINCT FROM ${q(name)} OR example IS DISTINCT FROM ${example ? q(example) : 'NULL'});`;

for (const f of files) {
  const p = path.join(booksDir, f);
  const j = JSON.parse(fs.readFileSync(p, 'utf8'));
  for (const w of j.words) {
    ids.add(w.id);
    const r = ru.get(w.id), u = uzNew.get(w.id);
    if (!r) { problems.push(`word ${w.id}: not in the Russian book`); continue; }
    if (!u) { problems.push(`word ${w.id}: not in the Uzbek book`); continue; }
    for (const [what, v] of [['en', r.en], ['ru', r.tr], ['uz', u.tr]]) if (!v) problems.push(`word ${w.id}: empty ${what}`);
    for (const [what, v] of [['example_en', r.example_en], ['example_ru', r.example_tr], ['example_uz', u.example_tr]]) if (!v) problems.push(`word ${w.id}: empty ${what}`);

    const uzOld = toOld(u.tr), exOld = toOld(u.example_tr);
    const next = { en: r.en, ru: r.tr, uz: uzOld, example_en: r.example_en, example_ru: r.example_tr, example_uz: exOld };
    for (const k of Object.keys(next)) if (w[k] !== next[k]) { changed[k]++; w[k] = next[k]; }

    // the new alphabet: the book's own text; a fix is needed only where the conversion of the old text gives something else
    const fix = { id: w.id };
    if (toNew(uzOld) !== u.tr) fix.uz = u.tr;
    if (toNew(exOld) !== u.example_tr) fix.example_uz = u.example_tr;
    if (Object.keys(fix).length > 1) fixes.push(fix);

    sql.push(upd(1, w.id, r.en, r.example_en), upd(2, w.id, r.tr, r.example_tr), upd(3, w.id, uzOld, exOld), upd(5, w.id, u.tr, u.example_tr));
  }
  fs.writeFileSync(p, JSON.stringify(j, null, 2) + '\n');
}
for (const id of ru.keys()) if (!ids.has(id)) problems.push(`word ${id}: in the Russian book, not in the files`);
for (const id of uzNew.keys()) if (!ids.has(id)) problems.push(`word ${id}: in the Uzbek book, not in the files`);
if (problems.length) { console.error('PROBLEMS (' + problems.length + '):\n' + problems.slice(0, 40).join('\n')); }

sql.push('COMMIT;');
fs.mkdirSync(path.dirname(outSql), { recursive: true });
fs.writeFileSync(outSql, sql.join('\n') + '\n');
fixes.sort((a, b) => a.id - b.id);
const fixesFile = path.join(booksDir, 'uzbek-new-fixes.json');
if (fixes.length) fs.writeFileSync(fixesFile, JSON.stringify(fixes, null, 1) + '\n');
else fs.rmSync(fixesFile, { force: true });      // nothing to fix: the conversion gives exactly the text of the book
console.log('changed in the files:', changed);
console.log(`uzbek-new-fixes.json: ${fixes.length} words; SQL: ${outSql} (${(fs.statSync(outSql).size / 1e6).toFixed(1)} MB)`);
fs.rmSync(tmp, { recursive: true, force: true });
if (problems.length) process.exitCode = 1;
