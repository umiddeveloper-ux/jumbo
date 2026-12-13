// Adds the texts of the new level test (CEFR, 5 parts) to the four resx files of the website (the app has no level test).
// Safe to run twice: a key that exists gets its text replaced by the one here.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dir = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'JumboWeb', 'JumboWeb', 'Resources');
const T = {
  Placement_Intro: {
    en: 'An English test like a CEFR exam: 35 questions in 5 parts, reading only. It takes about 40 minutes and needs no registration. At the end you will see your level and the book to start with.',
    ru: 'Тест по английскому в формате экзамена CEFR: 35 вопросов в 5 частях, только чтение. Занимает около 40 минут, регистрация не нужна. В конце ты увидишь свой уровень и книгу, с которой начать.',
    uz: 'CEFR imtihoni formatidagi ingliz tili testi: 5 qismda 35 ta savol, faqat o‘qish. Taxminan 40 daqiqa davom etadi, ro‘yxatdan o‘tish shart emas. Oxirida darajangni va qaysi kitobdan boshlashni ko‘rasan.',
    tr: 'CEFR sınavı biçiminde bir İngilizce testi: 5 bölümde 35 soru, yalnızca okuma. Yaklaşık 40 dakika sürer, kayıt gerekmez. Sonunda seviyeni ve hangi kitapla başlayacağını göreceksin.' },
  Placement_HowTo: {
    en: 'Do the questions of a part, then press “Next part”. You can go back to any part. There is no time limit, and a question you do not know can be left: just choose the answer that seems best.',
    ru: 'Выполни вопросы части и нажми «Следующая часть». Можно вернуться к любой части. Времени не ограничено, а если не знаешь ответ, выбери тот, что кажется лучшим.',
    uz: 'Qismdagi savollarga javob ber va «Keyingi qism» ni bos. Istalgan qismga qaytish mumkin. Vaqt cheklanmagan; javobni bilmasang, eng mos ko‘ringanini tanla.',
    tr: 'Bir bölümün sorularını yanıtla, sonra “Sonraki bölüm”e bas. İstediğin bölüme geri dönebilirsin. Süre sınırı yok; cevabı bilmiyorsan en uygun görüneni seç.' },
  Placement_C_Part1: { en: 'Part 1: gaps, one word in each', ru: 'Часть 1: пропуски, по одному слову', uz: '1-qism: bo‘sh joylar, har biriga bitta so‘z', tr: 'Bölüm 1: boşluklar, her birine tek kelime' },
  Placement_C_Part2: { en: 'Part 2: match notices with statements', ru: 'Часть 2: объявления и утверждения', uz: '2-qism: e’lonlar va gaplar', tr: 'Bölüm 2: ilanlar ve ifadeler' },
  Placement_C_Part3: { en: 'Part 3: match headings with paragraphs', ru: 'Часть 3: заголовки к абзацам', uz: '3-qism: abzaslarga sarlavhalar', tr: 'Bölüm 3: paragraflara başlıklar' },
  Placement_C_Part4: { en: 'Part 4: a long text, A–D and true / false', ru: 'Часть 4: длинный текст, A–D и верно / неверно', uz: '4-qism: uzun matn, A–D va to‘g‘ri / noto‘g‘ri', tr: 'Bölüm 4: uzun bir metin, A–D ve doğru / yanlış' },
  Placement_C_Part5: { en: 'Part 5: a text, gaps and A–D', ru: 'Часть 5: текст, пропуски и A–D', uz: '5-qism: matn, bo‘sh joylar va A–D', tr: 'Bölüm 5: bir metin, boşluklar ve A–D' },
  Placement_C_PartOf: { en: 'Part {0} of {1}', ru: 'Часть {0} из {1}', uz: '{1} dan {0}-qism', tr: 'Bölüm {0} / {1}' },
  Placement_C_Qs: { en: 'Questions {0}–{1}', ru: 'Вопросы {0}–{1}', uz: '{0}–{1}-savollar', tr: '{0}–{1}. sorular' },
  Placement_C_Prev: { en: '← Previous part', ru: '← Предыдущая часть', uz: '← Oldingi qism', tr: '← Önceki bölüm' },
  Placement_C_Next: { en: 'Next part →', ru: 'Следующая часть →', uz: 'Keyingi qism →', tr: 'Sonraki bölüm →' },
  Placement_C_Finish: { en: 'Finish the test', ru: 'Завершить тест', uz: 'Testni yakunlash', tr: 'Testi bitir' },
  Placement_C_Answered: { en: '{0} of {1} answered', ru: 'отвечено {0} из {1}', uz: '{1} tadan {0} ta javob', tr: '{1} sorudan {0} yanıtlandı' },
  Placement_C_Unanswered: { en: '{0} questions have no answer yet.', ru: 'Без ответа пока: {0}.', uz: 'Hali javobsiz: {0} ta.', tr: 'Henüz yanıtsız: {0}.' },
  Placement_C_Score: { en: '{0} / {1}', ru: '{0} / {1}', uz: '{0} / {1}', tr: '{0} / {1}' },
  Placement_C_ByPart: { en: 'Your result by part', ru: 'Твой результат по частям', uz: 'Qismlar bo‘yicha natijang', tr: 'Bölümlere göre sonucun' },
  CT_Hint: {
    en: 'The tests of the level test “CEFR”: each is 5 parts and 35 questions (gaps, notices, headings, two reading texts). A test is a text in JSON: edit it here, it is checked when you save (numbers 1–35, answers, counts). A new test: open one, write a new code and press “Save as new test”. A visitor gets one of the switched-on tests at random. Changes work at once.',
    ru: 'Тесты «CEFR»: каждый — 5 частей и 35 вопросов (пропуски, объявления, заголовки, два текста для чтения). Тест — это текст в формате JSON: правь его здесь, при сохранении он проверяется (номера 1–35, ответы, количество). Новый тест: открой любой, впиши новый код и нажми «Сохранить как новый». Посетителю достаётся случайный из включённых тестов. Изменения действуют сразу.',
    uz: '«CEFR» testlari: har biri 5 qism va 35 savol (bo‘sh joylar, e’lonlar, sarlavhalar, ikkita o‘qish matni). Test — JSON matni: shu yerda tahrirlang, saqlashda tekshiriladi (1–35 raqamlar, javoblar, soni). Yangi test: birortasini oching, yangi kod yozing va «Yangi test sifatida saqlash» ni bosing. Tashrifchiga yoqilgan testlardan tasodifiysi beriladi. O‘zgarishlar darhol ishlaydi.',
    tr: '“CEFR” testleri: her biri 5 bölüm ve 35 soru (boşluklar, ilanlar, başlıklar, iki okuma metni). Test JSON metnidir: burada düzenle, kaydederken kontrol edilir (1–35 numaraları, cevaplar, sayılar). Yeni test: birini aç, yeni bir kod yaz ve “Yeni test olarak kaydet”e bas. Ziyaretçiye açık testlerden biri rastgele verilir. Değişiklikler hemen geçerli olur.' },
  CT_Code: { en: 'Code', ru: 'Код', uz: 'Kod', tr: 'Kod' },
  CT_Title: { en: 'Title', ru: 'Название', uz: 'Nomi', tr: 'Başlık' },
  CT_Updated: { en: 'Changed', ru: 'Изменён', uz: 'O‘zgargan', tr: 'Değişti' },
  CT_On: { en: 'on', ru: 'включён', uz: 'yoqilgan', tr: 'açık' },
  CT_Off: { en: 'off', ru: 'выключен', uz: 'o‘chirilgan', tr: 'kapalı' },
  CT_Edit: { en: 'Edit', ru: 'Править', uz: 'Tahrirlash', tr: 'Düzenle' },
  CT_SwitchOn: { en: 'Switch on', ru: 'Включить', uz: 'Yoqish', tr: 'Aç' },
  CT_SwitchOff: { en: 'Switch off', ru: 'Выключить', uz: 'O‘chirish', tr: 'Kapat' },
  CT_Try: { en: 'Try it', ru: 'Пройти', uz: 'Sinab ko‘rish', tr: 'Dene' },
  CT_Save: { en: 'Save', ru: 'Сохранить', uz: 'Saqlash', tr: 'Kaydet' },
  CT_Saved: { en: 'Saved', ru: 'Сохранено', uz: 'Saqlandi', tr: 'Kaydedildi' },
  CT_NewCode: { en: 'New code, e.g. cefr-2', ru: 'Новый код, например cefr-2', uz: 'Yangi kod, masalan cefr-2', tr: 'Yeni kod, örn. cefr-2' },
  CT_SaveAsNew: { en: 'Save as new test', ru: 'Сохранить как новый', uz: 'Yangi test sifatida saqlash', tr: 'Yeni test olarak kaydet' },
  CT_Close: { en: 'Close', ru: 'Закрыть', uz: 'Yopish', tr: 'Kapat' },
  CT_LastTest: { en: 'This is the only test that is switched on: switch another one on first.', ru: 'Это единственный включённый тест: сначала включи другой.', uz: 'Bu yoqilgan yagona test: avval boshqasini yoqing.', tr: 'Bu açık olan tek test: önce başka birini aç.' },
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
