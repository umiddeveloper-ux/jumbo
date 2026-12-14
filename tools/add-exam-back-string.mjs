// Text of the Back button of the typed exam (ExamQuiz) in the four resx files of the website.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'JumboWeb', 'JumboWeb', 'Resources');
const T = {
  ExamQuiz_Back: { en: '← Back', ru: '← Назад', uz: '← Orqaga', tr: '← Geri' },
};
const files = { en: 'AppResources.resx', ru: 'AppResources.ru.resx', uz: 'AppResources.uz.resx', tr: 'AppResources.tr.resx' };
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

for (const [lang, file] of Object.entries(files)) {
  const p = path.join(dir, file);
  let xml = fs.readFileSync(p, 'utf8');
  const crlf = xml.includes('\r\n');
  let added = 0, add = '', changed = false;
  for (const [key, v] of Object.entries(T)) {
    const re = new RegExp(`(<data name="${key}"[^>]*><value>)[^<]*(</value>)`);
    if (re.test(xml)) { const n = xml.replace(re, (_, a, b) => `${a}${esc(v[lang])}${b}`); if (n !== xml) { xml = n; changed = true; } continue; }
    add += `  <data name="${key}" xml:space="preserve"><value>${esc(v[lang])}</value></data>\n`;
    added++;
  }
  if (added || changed) {
    if (crlf) add = add.replace(/\n/g, '\r\n');
    xml = xml.replace(/<\/root>\s*$/, add + '</root>' + (crlf ? '\r\n' : '\n'));
    fs.writeFileSync(p, xml);
  }
  console.log(file, 'added', added, changed ? '(some changed)' : '');
}
