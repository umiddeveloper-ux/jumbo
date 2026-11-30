// Adds the texts of the spotlight hints (Hint_*) to the four resx files of the website; the app gets them with tools/sync-mobile-strings.mjs.
// Safe to run twice: a key that exists gets its text replaced by the one here.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'JumboWeb', 'JumboWeb', 'Resources');
const T = {
  Hint_Ok: { ru: 'Понятно', en: 'Got it', uz: 'Tushunarli', tr: 'Anladım' },
  Hint_Help: { ru: 'Как играть', en: 'How to play', uz: 'Qanday o‘ynash', tr: 'Nasıl oynanır' },
  Hint_HomeBook: { ru: 'Привет! Начни здесь: нажми на Книгу 1', en: 'Hi! Start here: tap Book 1', uz: 'Salom! Shu yerdan boshla: 1-kitobni bos', tr: 'Merhaba! Buradan başla: 1. Kitap’a dokun' },
  Hint_BookTopic: { ru: 'Нажми на первую тему', en: 'Tap the first topic', uz: 'Birinchi mavzuni bos', tr: 'İlk konuya dokun' },
  Hint_TopicGame: { ru: 'Нажми на игру, чтобы начать', en: 'Tap a game to start', uz: 'Boshlash uchun o‘yinni bos', tr: 'Başlamak için bir oyuna dokun' },
  Hint_FindMeWord: { ru: 'Прочитай слово', en: 'Read the word', uz: 'So‘zni o‘qi', tr: 'Kelimeyi oku' },
  Hint_FindMeCards: { ru: 'Вот картинка к этому слову. Нажми на неё', en: 'This picture matches the word. Tap it', uz: 'Bu rasm so‘zga mos. Uni bos', tr: 'Bu resim kelimeye uyuyor. Ona dokun' },
  Hint_ListenSpeaker: { ru: 'Слово звучит. Нажми, чтобы услышать ещё раз', en: 'The word is spoken. Tap to hear it again', uz: 'So‘z aytiladi. Yana eshitish uchun bos', tr: 'Kelime okunur. Tekrar duymak için dokun' },
  Hint_ListenCards: { ru: 'Вот картинка, которую ты услышал. Нажми на неё', en: 'This is the picture you heard. Tap it', uz: 'Eshitgan rasming shu. Uni bos', tr: 'Duyduğun resim bu. Ona dokun' },
  Hint_PhraseWords: { ru: 'Нажимай на слова по порядку. Начни с этого', en: 'Tap the words in order. Start with this one', uz: 'So‘zlarni tartib bilan bos. Shundan boshla', tr: 'Kelimelere sırayla dokun. Bununla başla' },
  Hint_PhraseCheck: { ru: 'Потом нажми «Дальше»', en: 'Then tap “Next”', uz: 'Keyin «Keyingisi» ni bos', tr: 'Sonra «Sonraki»’ye dokun' },
  Hint_SeqWatch: { ru: 'Смотри и запоминай порядок слов', en: 'Watch and remember the order of the words', uz: 'So‘zlar tartibini kuzat va eslab qol', tr: 'Kelimelerin sırasını izle ve hatırla' },
  Hint_SeqCards: { ru: 'Нажми на эту картинку первой, потом на остальные в том же порядке', en: 'Tap this picture first, then the others in the same order', uz: 'Avval shu rasmni bos, keyin qolganlarini xuddi shu tartibda', tr: 'Önce bu resme dokun, sonra diğerlerine aynı sırayla' },
  Hint_StepsAnswers: { ru: 'Вот правильный ответ. Нажми на него', en: 'This is the right answer. Tap it', uz: 'To‘g‘ri javob shu. Uni bos', tr: 'Doğru cevap bu. Ona dokun' },
  Hint_StepsHelp: { ru: 'Подсказки: 50/50 убирает два лишних ответа, 👥 показывает мнение зала', en: 'Helps: 50/50 removes two wrong answers, 👥 shows the crowd’s vote', uz: 'Yordam: 50/50 ikkita ortiqcha javobni olib tashlaydi, 👥 zal fikrini ko‘rsatadi', tr: 'Yardımlar: 50/50 iki yanlış cevabı kaldırır, 👥 seyircilerin oyunu gösterir' },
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
