// Adds the texts of the spotlight hints (Hint_*) to the four resx files of the website; the app gets them with tools/sync-mobile-strings.mjs.
// Safe to run twice: a key that exists is left alone.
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
  Hint_FindMeCards: { ru: 'Нажми на картинку, которая подходит к слову', en: 'Tap the picture that matches the word', uz: 'So‘zga mos rasmni bos', tr: 'Kelimeye uyan resme dokun' },
  Hint_ListenSpeaker: { ru: 'Слово звучит. Нажми, чтобы услышать ещё раз', en: 'The word is spoken. Tap to hear it again', uz: 'So‘z aytiladi. Yana eshitish uchun bos', tr: 'Kelime okunur. Tekrar duymak için dokun' },
  Hint_ListenCards: { ru: 'Нажми на картинку, которую услышал', en: 'Tap the picture you heard', uz: 'Eshitgan rasmingni bos', tr: 'Duyduğun resme dokun' },
  Hint_PhraseWords: { ru: 'Нажимай на слова по порядку, чтобы собрать фразу', en: 'Tap the words in order to build the phrase', uz: 'Gapni yig‘ish uchun so‘zlarni tartib bilan bos', tr: 'Cümleyi kurmak için kelimelere sırayla dokun' },
  Hint_PhraseCheck: { ru: 'Потом нажми «Проверить»', en: 'Then tap “Check”', uz: 'Keyin «Tekshirish» ni bos', tr: 'Sonra «Kontrol et»’e dokun' },
  Hint_SeqWatch: { ru: 'Смотри и запоминай порядок слов', en: 'Watch and remember the order of the words', uz: 'So‘zlar tartibini kuzat va eslab qol', tr: 'Kelimelerin sırasını izle ve hatırla' },
  Hint_SeqCards: { ru: 'Теперь нажимай на картинки в том же порядке', en: 'Now tap the pictures in the same order', uz: 'Endi rasmlarni xuddi shu tartibda bos', tr: 'Şimdi resimlere aynı sırayla dokun' },
  Hint_StepsAnswers: { ru: 'Выбери слово, которое подходит к картинке', en: 'Pick the word that matches the picture', uz: 'Rasmga mos so‘zni tanla', tr: 'Resme uyan kelimeyi seç' },
  Hint_StepsHelp: { ru: 'Подсказки: 50/50 убирает два лишних ответа, «Зал» показывает мнение зала', en: 'Helps: 50/50 removes two wrong answers, “Audience” shows the crowd’s vote', uz: 'Yordam: 50/50 ikkita ortiqcha javobni olib tashlaydi, «Zal» zal fikrini ko‘rsatadi', tr: 'Yardımlar: 50/50 iki yanlış cevabı kaldırır, «Seyirci» seyircinin oyunu gösterir' },
};
const files = { en: 'AppResources.resx', ru: 'AppResources.ru.resx', uz: 'AppResources.uz.resx', tr: 'AppResources.tr.resx' };
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

for (const [lang, file] of Object.entries(files)) {
  const p = path.join(dir, file);
  let xml = fs.readFileSync(p, 'utf8');
  const crlf = xml.includes('\r\n');
  let added = 0, add = '';
  for (const [key, v] of Object.entries(T)) {
    if (xml.includes(`name="${key}"`)) continue;
    add += `  <data name="${key}" xml:space="preserve"><value>${esc(v[lang])}</value></data>\n`;
    added++;
  }
  if (added) {
    if (crlf) add = add.replace(/\n/g, '\r\n');
    xml = xml.replace(/<\/root>\s*$/, add + '</root>' + (crlf ? '\r\n' : '\n'));
    fs.writeFileSync(p, xml, 'utf8');
  }
  console.log(file, 'added', added);
}
