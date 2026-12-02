// Adds the texts of the window that explains the JO (JoIntro_*) to the four resx files of the website; the app gets them with tools/sync-mobile-strings.mjs.
// Safe to run twice: a key that exists gets its text replaced by the one here. The list of games with their JO is built in the clients (Jumbo.Shared/JoIntro.cs).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = process.argv[2] ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'JumboWeb', 'JumboWeb', 'Resources');
const T = {
  JoIntro_Title: { ru: 'Jumbo olmoslari (JO)', en: 'Jumbo olmoslari (JO)', uz: 'Jumbo olmoslari (JO)', tr: 'Jumbo olmoslari (JO)' },
  JoIntro_Intro: {
    ru: 'JO — это очки Jumbo. Ты зарабатываешь их за каждую выигранную игру:',
    en: 'JO are Jumbo’s points. You earn them for every game you win:',
    uz: 'JO — Jumbo ballari. Har bir yutgan o‘yining uchun ularni olasan:',
    tr: 'JO, Jumbo’nun puanlarıdır. Kazandığın her oyun için onları alırsın:' },
  JoIntro_Line: { ru: '{0}: +{1} JO', en: '{0}: +{1} JO', uz: '{0}: +{1} JO', tr: '{0}: +{1} JO' },
  JoIntro_Spend: {
    ru: 'Копи JO и трать их в магазине: на жизни, рамки и другие награды.',
    en: 'Collect JO and spend them in the market: lives, frames and other rewards.',
    uz: 'JO to‘pla va do‘konda sarfla: jonlar, ramkalar va boshqa mukofotlar.',
    tr: 'JO biriktir ve markette harca: canlar, çerçeveler ve diğer ödüller.' },
  Strip_StudyLang: { ru: 'Изучаемый язык: {0}', en: 'Studying: {0}', uz: 'O‘rganilayotgan til: {0}', tr: 'Öğrenilen dil: {0}' },
  JoIntro_Lives: {
    ru: 'Жизней: {0}. Ошибка стоит одну жизнь. Когда они закончатся, нужно подождать {1} ч или купить жизнь за JO.',
    en: 'Lives: {0}. A mistake costs one life. When they are gone, wait {1} h or buy a life with JO.',
    uz: 'Jonlar: {0} ta. Xato bitta jonni oladi. Ular tugasa, {1} soat kutasan yoki jonni JO evaziga sotib olasan.',
    tr: 'Can: {0}. Hata bir can götürür. Bitince {1} saat bekle ya da JO ile can satın al.' },
};
const files = { en: 'AppResources.resx', ru: 'AppResources.ru.resx', uz: 'AppResources.uz.resx', tr: 'AppResources.tr.resx' };
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

for (const [lang, file] of Object.entries(files)) {
  const p = path.join(dir, file);
  let xml = fs.readFileSync(p, 'utf8');
  const crlf = xml.includes('\r\n');
  let added = 0, add = '', changed = false;
  for (const [key, v] of Object.entries(T)) {
    const re = new RegExp(`(<data name="${key}"[^>]*>\s*<value>)[^<]*(</value>)`);
    if (re.test(xml)) { const n = xml.replace(re, `$1${esc(v[lang])}$2`); if (n !== xml) { xml = n; changed = true; } continue; }
    add += `  <data name="${key}" xml:space="preserve"><value>${esc(v[lang])}</value></data>\n`;
    added++;
  }
  if (added || changed) {
    if (crlf) add = add.replace(/\n/g, '\r\n');
    xml = xml.replace(/<\/root>\s*$/, add + '</root>' + (crlf ? '\r\n' : '\n'));
    fs.writeFileSync(p, xml, 'utf8');
  }
  console.log(file, 'added', added);
}
