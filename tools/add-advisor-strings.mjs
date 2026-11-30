// Adds the texts of the adviser (Advisor_*, the Gold version) to the four resx files of the website; the app gets them with tools/sync-mobile-strings.mjs
// (or: node tools/add-advisor-strings.mjs <dir with AppResources*.resx> to write straight into another folder). Safe to run twice: a key that exists
// gets its text replaced by the one here. The sentences of the advice are put together by Jumbo.Shared/AdvisorTexts.cs ({0}, {1} = the numbers there).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = process.argv[2] ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'JumboWeb', 'JumboWeb', 'Resources');
const T = {
  // the card and the chat
  Advisor_Title: { ru: 'Совет от Jumbo', en: 'Jumbo’s advice', uz: 'Jumbodan maslahat', tr: 'Jumbo’dan tavsiye' },
  Advisor_Ask: { ru: 'Спросить Jumbo', en: 'Ask Jumbo', uz: 'Jumbodan so‘rash', tr: 'Jumbo’ya sor' },
  Advisor_Placeholder: { ru: 'Напиши вопрос…', en: 'Type a question…', uz: 'Savol yozing…', tr: 'Bir soru yaz…' },
  Advisor_Send: { ru: 'Отправить', en: 'Send', uz: 'Yuborish', tr: 'Gönder' },
  Advisor_Close: { ru: 'Закрыть', en: 'Close', uz: 'Yopish', tr: 'Kapat' },
  Advisor_Error: { ru: 'Не получилось связаться с Jumbo. Попробуй ещё раз.', en: 'Could not reach Jumbo. Please try again.', uz: 'Jumbo bilan bog‘lanib bo‘lmadi. Yana urinib ko‘ring.', tr: 'Jumbo’ya ulaşılamadı. Lütfen tekrar dene.' },
  Advisor_Teaser: { ru: 'Советчик Jumbo: личные советы по твоей учёбе в золотой версии', en: 'Jumbo’s adviser: personal tips on your learning in the Gold version', uz: 'Jumbo maslahatchisi: o‘qishingiz bo‘yicha shaxsiy maslahatlar oltin versiyada', tr: 'Jumbo danışmanı: öğrenmene özel tavsiyeler altın sürümde' },
  Advisor_TeaserLink: { ru: 'Узнать больше', en: 'Learn more', uz: 'Batafsil', tr: 'Daha fazla bilgi' },
  // what Jumbo says around the advice
  Advisor_Greeting: { ru: 'Привет! Вот что я советую.', en: 'Hi! Here is what I advise.', uz: 'Salom! Mana mening maslahatim.', tr: 'Merhaba! İşte tavsiyem.' },
  Advisor_Thanks: { ru: 'Пожалуйста! Я всегда рядом.', en: 'You are welcome! I am always here.', uz: 'Marhamat! Men doim yoningizdaman.', tr: 'Rica ederim! Her zaman yanındayım.' },
  Advisor_Unknown: { ru: 'Я пока понимаю вопросы только об учёбе. Нажми на кнопку:', en: 'I only understand questions about learning so far. Tap a button:', uz: 'Men hozircha faqat o‘qish haqidagi savollarni tushunaman. Tugmani bosing:', tr: 'Şimdilik sadece öğrenmeyle ilgili soruları anlıyorum. Bir düğmeye dokun:' },
  // the buttons of the chat
  Advisor_Intent_plan: { ru: 'Что делать сегодня?', en: 'What to do today?', uz: 'Bugun nima qilaman?', tr: 'Bugün ne yapayım?' },
  Advisor_Intent_repeat: { ru: 'Что повторить?', en: 'What to repeat?', uz: 'Nimani takrorlay?', tr: 'Neyi tekrar edeyim?' },
  Advisor_Intent_progress: { ru: 'Как мои успехи?', en: 'How am I doing?', uz: 'Natijalarim qanday?', tr: 'Nasıl gidiyorum?' },
  Advisor_Intent_next: { ru: 'Следующая тема', en: 'Next topic', uz: 'Keyingi mavzu', tr: 'Sonraki konu' },
  Advisor_Intent_tips: { ru: 'Дай совет', en: 'Give me a tip', uz: 'Maslahat bering', tr: 'Tavsiye ver' },
  // the advice (see AdvisorTexts.Format for the numbers)
  Advisor_welcome: { ru: 'Давай начнём! Первая тема уже ждёт тебя.', en: 'Let us start! The first topic is waiting for you.', uz: 'Boshlaymiz! Birinchi mavzu sizni kutmoqda.', tr: 'Hadi başlayalım! İlk konu seni bekliyor.' },
  Advisor_welcome_topic: { ru: 'Давай начнём! Открой книгу {0}, тема {1}.', en: 'Let us start! Open book {0}, topic {1}.', uz: 'Boshlaymiz! {0}-kitob, {1}-mavzuni oching.', tr: 'Hadi başlayalım! {0}. kitap, {1}. konuyu aç.' },
  Advisor_goal_done: { ru: 'Цель на сегодня выполнена. Молодец!', en: 'Today’s goal is done. Well done!', uz: 'Bugungi maqsad bajarildi. Barakalla!', tr: 'Bugünkü hedef tamam. Aferin!' },
  Advisor_goal_done_streak: { ru: 'Цель на сегодня выполнена, серия: {0} дн. Молодец!', en: 'Today’s goal is done, streak: {0} days. Well done!', uz: 'Bugungi maqsad bajarildi, seriya: {0} kun. Barakalla!', tr: 'Bugünkü hedef tamam, seri: {0} gün. Aferin!' },
  Advisor_goal_close: { ru: 'До цели на сегодня осталось слов: {0}. Совсем чуть-чуть!', en: 'Words left for today’s goal: {0}. Almost there!', uz: 'Bugungi maqsadgacha so‘zlar qoldi: {0}. Oz qoldi!', tr: 'Bugünkü hedefe kalan kelime: {0}. Çok az kaldı!' },
  Advisor_goal_start: { ru: 'Сегодня ещё ничего не выучено. Цель дня: слов — {0}. Начнём?', en: 'Nothing learned today yet. Today’s goal: {0} words. Shall we start?', uz: 'Bugun hali hech narsa o‘rganilmadi. Kun maqsadi: {0} ta so‘z. Boshlaymizmi?', tr: 'Bugün henüz bir şey öğrenilmedi. Günün hedefi: {0} kelime. Başlayalım mı?' },
  Advisor_streak_risk: { ru: 'Твоя серия ({0} дн.) прервётся сегодня! Выучи несколько слов, чтобы сохранить её.', en: 'Your streak ({0} days) ends today! Learn a few words to keep it.', uz: 'Seriyangiz ({0} kun) bugun uziladi! Uni saqlash uchun bir nechta so‘z o‘rganing.', tr: 'Serin ({0} gün) bugün bitiyor! Korumak için birkaç kelime öğren.' },
  Advisor_comeback: { ru: 'Тебя не было {0} дн. Давай вернёмся с лёгкого: выучи несколько слов.', en: 'You have been away for {0} days. Let us start easy: learn a few words.', uz: 'Siz {0} kun yo‘q edingiz. Oson boshlaymiz: bir nechta so‘z o‘rganing.', tr: '{0} gündür yoktun. Kolay başlayalım: birkaç kelime öğren.' },
  Advisor_repeat_words: { ru: 'Эти слова ты повторял реже всего: {0}. Сыграй в них ещё раз.', en: 'These are the words you practised least: {0}. Play them once more.', uz: 'Bu so‘zlarni eng kam takrorlagansiz: {0}. Ularni yana o‘ynang.', tr: 'En az çalıştığın kelimeler: {0}. Onları bir kez daha oyna.' },
  Advisor_mistake_words: { ru: 'В этих словах ты чаще всего ошибался: {0}. Попробуй их ещё раз.', en: 'You made the most mistakes in these words: {0}. Try them once more.', uz: 'Eng ko‘p xato qilgan so‘zlaringiz: {0}. Ularni yana bir bor sinab ko‘ring.', tr: 'En çok hata yaptığın kelimeler: {0}. Onları bir kez daha dene.' },
  Advisor_next_topic: { ru: 'Дальше: книга {0}, тема {1}.', en: 'Up next: book {0}, topic {1}.', uz: 'Keyingisi: {0}-kitob, {1}-mavzu.', tr: 'Sırada: {0}. kitap, {1}. konu.' },
  Advisor_book_almost: { ru: 'Книга {1} почти пройдена: {0}%. Ещё немного!', en: 'Book {1} is almost done: {0}%. A little more!', uz: '{1}-kitob deyarli tugadi: {0}%. Yana ozgina!', tr: '{1}. kitap neredeyse bitti: %{0}. Biraz daha!' },
  Advisor_week_up: { ru: 'На этой неделе слов больше, чем на прошлой: {0} против {1}. Так держать!', en: 'More words than last week: {0} against {1}. Keep it up!', uz: 'Bu hafta o‘tgan haftadan ko‘proq so‘z: {0} ga qarshi {1}. Shunday davom eting!', tr: 'Bu hafta geçen haftadan fazla kelime: {1} yerine {0}. Böyle devam!' },
  Advisor_week_down: { ru: 'На этой неделе слов меньше, чем на прошлой: {0} против {1}. Попробуй вернуть темп.', en: 'Fewer words than last week: {0} against {1}. Try to get your pace back.', uz: 'Bu hafta o‘tgan haftadan kamroq so‘z: {0} ga qarshi {1}. Sur’atni qaytarishga harakat qiling.', tr: 'Bu hafta geçen haftadan az kelime: {1} yerine {0}. Temponu geri kazanmaya çalış.' },
  Advisor_raise_goal: { ru: 'Цель выполнена дней за неделю: {0}. Может, поставишь цель побольше: {1} слов?', en: 'Goal met on {0} days this week. Maybe try a bigger goal: {1} words?', uz: 'Bu hafta maqsad {0} kun bajarildi. Balki kattaroq maqsad qo‘yarsiz: {1} ta so‘z?', tr: 'Bu hafta {0} gün hedefi tamamladın. Belki daha büyük bir hedef koyarsın: {1} kelime?' },
  Advisor_level_test: { ru: 'Пройди тест уровня, и я точнее подберу, с чего тебе учиться.', en: 'Take the level test and I can pick better where you should learn.', uz: 'Daraja testini topshiring, men nimadan o‘rganishni aniqroq tanlayman.', tr: 'Seviye testini çöz, nereden öğrenmen gerektiğini daha iyi seçeyim.' },
  Advisor_placement_book: { ru: 'Тест уровня советует книгу {0}, а ты сейчас в книге {1}. Загляни в неё.', en: 'The level test suggests book {0}, and you are in book {1}. Take a look at it.', uz: 'Daraja testi {0}-kitobni tavsiya qiladi, siz esa {1}-kitobdasiz. Unga qarab ko‘ring.', tr: 'Seviye testi {0}. kitabı öneriyor, sen ise {1}. kitaptasın. Ona bir göz at.' },
  Advisor_praise: { ru: 'Выучено слов: {0}. Всё идёт хорошо, так держать!', en: 'Words learned: {0}. All is going well, keep it up!', uz: 'O‘rganilgan so‘zlar: {0}. Hammasi yaxshi, shunday davom eting!', tr: 'Öğrenilen kelime: {0}. Her şey yolunda, böyle devam!' },
  Advisor_progress: { ru: 'Выучено слов: {0}, это {1}% курса.', en: 'Words learned: {0}, that is {1}% of the course.', uz: 'O‘rganilgan so‘zlar: {0}, bu kursning {1}% i.', tr: 'Öğrenilen kelime: {0}, bu kursun %{1}’i.' },
  Advisor_streak: { ru: 'Серия: {0} дн. подряд. Не останавливайся!', en: 'Streak: {0} days in a row. Do not stop!', uz: 'Seriya: ketma-ket {0} kun. To‘xtamang!', tr: 'Seri: art arda {0} gün. Durma!' },
  Advisor_tip_1: { ru: 'Лучше понемногу каждый день, чем много раз в неделю: так слова остаются в памяти.', en: 'A little every day beats a lot once a week: that is how words stay in memory.', uz: 'Haftada bir marta ko‘p emas, har kuni ozgina yaxshi: shunda so‘zlar xotirada qoladi.', tr: 'Haftada bir çok değil, her gün biraz daha iyi: kelimeler böyle akılda kalır.' },
  Advisor_tip_2: { ru: 'Произноси слово вслух и слушай его. В этом помогает игра «Слушай и найди».', en: 'Say the word aloud and listen to it. The game “Listen and find” helps with that.', uz: 'So‘zni ovoz chiqarib ayting va tinglang. Buning uchun «Eshit va top» o‘yini yordam beradi.', tr: 'Kelimeyi yüksek sesle söyle ve dinle. «Dinle ve bul» oyunu bunda yardımcı olur.' },
  Advisor_tip_3: { ru: 'Перед новыми словами повтори вчерашние: так они запоминаются надолго.', en: 'Repeat yesterday’s words before the new ones: that makes them stick for long.', uz: 'Yangi so‘zlardan oldin kechagilarini takrorlang: shunda ular uzoq eslab qolinadi.', tr: 'Yeni kelimelerden önce dünkü kelimeleri tekrar et: böylece uzun süre akılda kalırlar.' },
  Advisor_tip_4: { ru: 'Игра «Запомни порядок» тренирует память. Попробуй её, когда слова уже знакомы.', en: 'The game “Remember the order” trains your memory. Try it when the words are already familiar.', uz: '«Tartibni eslab qol» o‘yini xotirani mashq qildiradi. So‘zlar tanish bo‘lganda sinab ko‘ring.', tr: '«Sırayı hatırla» oyunu hafızanı çalıştırır. Kelimeler tanıdık olunca dene.' },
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
