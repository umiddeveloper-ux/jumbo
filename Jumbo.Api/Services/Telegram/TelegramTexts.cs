namespace Jumbo.Api.Services.Telegram;

// Messages of the bot in three languages (ru is the default). {0}.. are string.Format placeholders; values that come
// from users (school names) are HTML-escaped by the caller.
public static class TelegramTexts
{
    public static readonly string[] Languages = ["ru", "uz", "en"];

    private static readonly Dictionary<string, string[]> T = new()
    {
        // key: [ru, uz, en]
        ["welcome"] = [
            "Здравствуйте! Я бот Jumbo. Чтобы получать отчёты учебного заведения, откройте ссылку подключения из кабинета учителя на jumbo.uz (раздел «Telegram»).",
            "Assalomu alaykum! Men Jumbo botiman. Ta'lim muassasasi hisobotlarini olish uchun jumbo.uz saytidagi o'qituvchi kabinetidan («Telegram» bo'limi) ulanish havolasini oching.",
            "Hello! I am the Jumbo bot. To get your institution's reports, open the connection link from the teacher cabinet on jumbo.uz (the “Telegram” section)."],
        ["connected"] = [
            "✅ Готово! Учебное заведение «{0}» подключено.\n\nКаждый понедельник я буду присылать сводку и ссылку на отчёт. Вот первый отчёт:",
            "✅ Tayyor! «{0}» ta'lim muassasasi ulandi.\n\nHar dushanba kuni qisqa hisobot va to'liq hisobot havolasini yuboraman. Mana birinchi hisobot:",
            "✅ Done! The institution “{0}” is connected.\n\nEvery Monday I will send a summary and the report link. Here is the first report:"],
        ["badcode"] = [
            "Ссылка недействительна или уже использована. Попросите учителя создать новую в кабинете на jumbo.uz.",
            "Havola yaroqsiz yoki allaqachon ishlatilgan. O'qituvchidan jumbo.uz kabinetida yangisini yaratishni so'rang.",
            "This link is invalid or already used. Ask the teacher to create a new one in the cabinet on jumbo.uz."],
        ["notconnected"] = [
            "Этот чат ещё не подключён к учебному заведению. Откройте ссылку подключения из кабинета учителя на jumbo.uz.",
            "Bu chat hali ta'lim muassasasiga ulanmagan. jumbo.uz kabinetidagi ulanish havolasini oching.",
            "This chat is not connected to an institution yet. Open the connection link from the teacher cabinet on jumbo.uz."],
        ["stopped"] = [
            "Отключено: отчёты в этот чат больше не приходят. Чтобы подключить снова, откройте новую ссылку из кабинета.",
            "O'chirildi: bu chatga hisobotlar kelmaydi. Qayta ulash uchun kabinetdan yangi havolani oching.",
            "Disconnected: no more reports will come to this chat. To connect again, open a new link from the cabinet."],
        ["lang_ask"] = ["Выберите язык сообщений:", "Xabarlar tilini tanlang:", "Choose the language of the messages:"],
        ["lang_set"] = ["Язык: русский.", "Til: o'zbekcha.", "Language: English."],
        ["help"] = [
            "Команды:\n/report — прислать отчёт сейчас\n/lang — язык сообщений\n/stop — отключить уведомления",
            "Buyruqlar:\n/report — hisobotni hozir yuborish\n/lang — xabarlar tili\n/stop — bildirishnomalarni o'chirish",
            "Commands:\n/report — send the report now\n/lang — language\n/stop — turn the notifications off"],
        ["digest_title"] = [
            "📊 Отчёт учебного заведения «{0}» за неделю",
            "📊 «{0}» ta'lim muassasasining haftalik hisoboti",
            "📊 Weekly report of the institution “{0}”"],
        ["digest_students"] = ["Учеников в командах: {0}", "Jamoalardagi o'quvchilar: {0}", "Pupils in teams: {0}"],
        ["digest_active"] = ["Занимались на этой неделе: {0} (неделей раньше: {1})", "Shu hafta shug'ullanganlar: {0} (oldingi hafta: {1})", "Active this week: {0} (week before: {1})"],
        ["digest_words"] = ["Выучено слов: {0} (неделей раньше: {1})", "O'rganilgan so'zlar: {0} (oldingi hafta: {1})", "Words learned: {0} (week before: {1})"],
        ["digest_exams"] = ["Экзаменов: {0}, средний результат: {1}%", "Imtihonlar: {0}, o'rtacha natija: {1}%", "Exams: {0}, average score: {1}%"],
        ["digest_link"] = ["Подробный отчёт по командам:", "Jamoalar bo'yicha batafsil hisobot:", "Full report by team:"],
        ["connected_me"] = ["✅ Готово! Вы подключены как <b>{0}</b> ({1}).\n\nТеперь я буду присылать:\n• заявки учеников в ваши команды — с кнопками «Принять» и «Отклонить»;\n• напоминание, кто давно не занимался.\n\nКоманды: /team — ваши команды, /pending — заявки, /exams — результаты экзаменов, /absent — кто давно не занимался, /password — сброс пароля ученика, /report — отчёт учебного заведения, /lang — язык, /stop — отключить.", "✅ Tayyor! Siz <b>{0}</b> ({1}) sifatida ulandingiz.\n\nEndi men yuboraman:\n• jamoalaringizga kelgan o'quvchi arizalarini — «Qabul qilish» va «Rad etish» tugmalari bilan;\n• kim uzoq vaqt shug'ullanmaganini eslatib turaman.\n\nBuyruqlar: /team — jamoalaringiz, /pending — arizalar, /exams — imtihon natijalari, /absent — kim shug'ullanmagan, /password — o'quvchi parolini tiklash, /report — muassasa hisoboti, /lang — til, /stop — o'chirish.", "✅ Done! You are connected as <b>{0}</b> ({1}).\n\nI will now send you:\n• pupils' requests to join your teams, with Accept and Decline buttons;\n• a reminder of who has not practised for a while.\n\nCommands: /team — your teams, /pending — requests, /exams — exam results, /absent — who stopped practising, /password — reset a pupil's password, /report — institution report, /lang — language, /stop — disconnect."],
        ["role_teacher"] = ["учитель", "o'qituvchi", "teacher"],
        ["role_director"] = ["директор", "direktor", "director"],
        ["staff_only"] = ["Эта команда для учителей и директоров. Подключите свой аккаунт кнопкой «Подключить мой Telegram» в кабинете на jumbo.uz.", "Bu buyruq o'qituvchi va direktorlar uchun. jumbo.uz kabinetidagi «Mening Telegramim» tugmasi orqali hisobingizni ulang.", "This command is for teachers and directors. Connect your account with the “Connect my Telegram” button in the cabinet on jumbo.uz."],
        ["pending_new"] = ["🆕 <b>{0}</b> хочет вступить в команду <b>{1}</b>.", "🆕 <b>{0}</b> <b>{1}</b> jamoasiga qo'shilmoqchi.", "🆕 <b>{0}</b> wants to join the team <b>{1}</b>."],
        ["btn_approve"] = ["✅ Принять", "✅ Qabul qilish", "✅ Accept"],
        ["btn_reject"] = ["❌ Отклонить", "❌ Rad etish", "❌ Decline"],
        ["decided_ok"] = ["✅ <b>{0}</b> принят(а) в команду <b>{1}</b>.", "✅ <b>{0}</b> <b>{1}</b> jamoasiga qabul qilindi.", "✅ <b>{0}</b> was accepted into the team <b>{1}</b>."],
        ["decided_no"] = ["❌ Заявка <b>{0}</b> в команду <b>{1}</b> отклонена.", "❌ <b>{0}</b>ning <b>{1}</b> jamoasiga arizasi rad etildi.", "❌ The request of <b>{0}</b> to join <b>{1}</b> was declined."],
        ["decided_already"] = ["Эта заявка уже обработана.", "Bu ariza allaqachon ko'rib chiqilgan.", "This request has already been handled."],
        ["toast_ok"] = ["Принят(а)", "Qabul qilindi", "Accepted"],
        ["toast_no"] = ["Отклонено", "Rad etildi", "Declined"],
        ["toast_denied"] = ["Нет доступа к этой команде.", "Bu jamoaga ruxsat yo'q.", "No access to this team."],
        ["team_title"] = ["👥 <b>Ваши команды</b>", "👥 <b>Jamoalaringiz</b>", "👥 <b>Your teams</b>"],
        ["team_line"] = ["<b>{0}</b>: учеников {1}, занимались за неделю {2}", "<b>{0}</b>: o'quvchilar {1}, hafta davomida shug'ullanganlar {2}", "<b>{0}</b>: pupils {1}, active this week {2}"],
        ["team_pending"] = [" · заявок: {0}", " · arizalar: {0}", " · requests: {0}"],
        ["team_exam"] = [" · экзамен: {0}%", " · imtihon: {0}%", " · exam: {0}%"],
        ["team_none"] = ["У вас пока нет команд. Создайте первую в кабинете на jumbo.uz.", "Hozircha jamoalaringiz yo'q. Birinchisini jumbo.uz kabinetida yarating.", "You have no teams yet. Create the first one in the cabinet on jumbo.uz."],
        ["pending_none"] = ["Новых заявок нет. 👍", "Yangi arizalar yo'q. 👍", "No new requests. 👍"],
        ["pending_more"] = ["…и ещё {0}. Остальные — в кабинете на jumbo.uz.", "…va yana {0} ta. Qolganlari jumbo.uz kabinetida.", "…and {0} more. The rest are in the cabinet on jumbo.uz."],
        ["absent_title"] = ["😴 <b>Давно не занимались</b> (3+ дня)", "😴 <b>Uzoq vaqt shug'ullanmaganlar</b> (3+ kun)", "😴 <b>Not practising for a while</b> (3+ days)"],
        ["absent_line"] = ["<b>{0}</b>: {1}", "<b>{0}</b>: {1}", "<b>{0}</b>: {1}"],
        ["absent_never"] = ["ещё не занимался(ась)", "hali shug'ullanmagan", "has not practised yet"],
        ["absent_days"] = ["{0} дн.", "{0} kun", "{0} d"],
        ["absent_more"] = ["…и ещё {0}", "…va yana {0} ta", "…and {0} more"],
        ["exam_title"] = ["📝 <b>Результаты экзамена</b>", "📝 <b>Imtihon natijalari</b>", "📝 <b>Exam results</b>"],
        ["exam_entry"] = ["{0} — {1}/{2} ({3}%)", "{0} — {1}/{2} ({3}%)", "{0} — {1}/{2} ({3}%)"],
        ["exam_retries"] = [" ×{0}", " ×{0}", " ×{0}"],
        ["exam_missed"] = ["Чаще всего ошибались: {0}", "Eng ko'p xato qilingan so'zlar: {0}", "Most missed words: {0}"],
        ["exam_more"] = ["…и ещё {0}", "…va yana {0} ta", "…and {0} more"],
        ["tdigest_title"] = ["📊 <b>Ваши команды за неделю</b>", "📊 <b>Jamoalaringiz haftalik natijasi</b>", "📊 <b>Your teams this week</b>"],
        ["tdigest_team"] = ["<b>{0}</b>\nЗанимались: {1} из {2} (неделей раньше: {3})\nСлов выучено: {4} (было {5})", "<b>{0}</b>\nShug'ullanganlar: {1} / {2} (oldingi hafta: {3})\nO'rganilgan so'zlar: {4} (oldin: {5})", "<b>{0}</b>\nActive: {1} of {2} (week before: {3})\nWords learned: {4} (before: {5})"],
        ["tdigest_absent"] = ["Не занимались всю неделю: {0}", "Butun hafta shug'ullanmaganlar: {0}", "Did not practise all week: {0}"],
        ["tdigest_link"] = ["Подробнее в кабинете:", "Batafsil kabinetda:", "Details in the cabinet:"],
        ["team_cabinet"] = ["Кабинет:", "Kabinet:", "Cabinet:"],
        ["exam_none_week"] = ["За последние 7 дней экзаменов не было.", "So'nggi 7 kunda imtihonlar bo'lmagan.", "No exams in the last 7 days."],
        ["exam_period_note"] = ["(за последние 7 дней)", "(so'nggi 7 kun)", "(last 7 days)"],
        ["absent_none"] = ["Все ученики занимались за последние 3 дня. 👍", "Barcha o'quvchilar so'nggi 3 kunda shug'ullangan. 👍", "Every pupil has practised in the last 3 days. 👍"],
        ["director_only"] = ["Эта команда только для директора учебного заведения.", "Bu buyruq faqat ta'lim muassasasi direktori uchun.", "This command is for the institution's director only."],
        ["staff_new"] = ["🧑‍🏫 <b>{0}</b> просит доступ учителя в учебное заведение «{1}».{2}", "🧑‍🏫 <b>{0}</b> «{1}» ta'lim muassasasida o'qituvchi sifatida ruxsat so'ramoqda.{2}", "🧑‍🏫 <b>{0}</b> asks for teacher access to the institution “{1}”.{2}"],
        ["details_phone"] = ["\nТелефон: {0}", "\nTelefon: {0}", "\nPhone: {0}"],
        ["details_comment"] = ["\nКомментарий: {0}", "\nIzoh: {0}", "\nComment: {0}"],
        ["staff_ok"] = ["✅ <b>{0}</b> теперь учитель учебного заведения «{1}».", "✅ <b>{0}</b> endi «{1}» ta'lim muassasasining o'qituvchisi.", "✅ <b>{0}</b> is now a teacher of the institution “{1}”."],
        ["staff_no"] = ["❌ Заявка <b>{0}</b> отклонена.", "❌ <b>{0}</b>ning arizasi rad etildi.", "❌ The request of <b>{0}</b> was declined."],
        ["inactive_title"] = ["⚠️ <b>Команды без занятий за неделю</b>", "⚠️ <b>Bir hafta davomida shug'ullanmagan jamoalar</b>", "⚠️ <b>Teams with no activity this week</b>"],
        ["inactive_line"] = ["<b>{0}</b> — учитель: {1}, учеников: {2}", "<b>{0}</b> — o'qituvchi: {1}, o'quvchilar: {2}", "<b>{0}</b> — teacher: {1}, pupils: {2}"],
        ["teachers_title"] = ["👩‍🏫 <b>Учителя учебного заведения</b>", "👩‍🏫 <b>Muassasa o'qituvchilari</b>", "👩‍🏫 <b>Teachers of the institution</b>"],
        ["teachers_line"] = ["<b>{0}</b>: команд {1}, учеников {2}, занимались за неделю {3}", "<b>{0}</b>: jamoalar {1}, o'quvchilar {2}, hafta davomida shug'ullanganlar {3}", "<b>{0}</b>: teams {1}, pupils {2}, active this week {3}"],
        ["teachers_none"] = ["В учебном заведении пока нет команд.", "Ta'lim muassasasida hozircha jamoalar yo'q.", "The institution has no teams yet."],
        ["digest_title_month"] = ["📊 Отчёт учебного заведения «{0}» за месяц", "📊 «{0}» ta'lim muassasasining oylik hisoboti", "📊 Monthly report of the institution “{0}”"],
        ["digest_active_m"] = ["Занимались в этом месяце: {0} (месяцем раньше: {1})", "Shu oy shug'ullanganlar: {0} (oldingi oy: {1})", "Active this month: {0} (month before: {1})"],
        ["digest_words_m"] = ["Выучено слов: {0} (месяцем раньше: {1})", "O'rganilgan so'zlar: {0} (oldingi oy: {1})", "Words learned: {0} (month before: {1})"],
        ["connected_dir"] = ["✅ Готово! Вы подключены как <b>{0}</b> ({1}).\n\nТеперь я буду присылать:\n• заявки учителей на вступление в учебное заведение — с кнопками «Принять» и «Отклонить»;\n• предупреждение, если команда неделю не занималась;\n• недельный отчёт учебного заведения.\n\nКоманды: /team — команды учебного заведения, /teachers — учителя, /pending — заявки учеников, /exams — экзамены, /absent — кто давно не занимался, /password — сброс пароля ученика, /report — отчёт за неделю, /month — за месяц, /lang — язык, /stop — отключить.", "✅ Tayyor! Siz <b>{0}</b> ({1}) sifatida ulandingiz.\n\nEndi men yuboraman:\n• o'qituvchilarning ta'lim muassasasiga qo'shilish arizalarini — «Qabul qilish» va «Rad etish» tugmalari bilan;\n• jamoa bir hafta shug'ullanmasa — ogohlantirish;\n• ta'lim muassasasining haftalik hisobotini.\n\nBuyruqlar: /team — muassasa jamoalari, /teachers — o'qituvchilar, /pending — o'quvchi arizalari, /exams — imtihonlar, /absent — kim shug'ullanmagan, /password — o'quvchi parolini tiklash, /report — haftalik hisobot, /month — oylik, /lang — til, /stop — o'chirish.", "✅ Done! You are connected as <b>{0}</b> ({1}).\n\nI will now send you:\n• teachers' requests to join the institution, with Accept and Decline buttons;\n• a warning when a team has not practised for a week;\n• the weekly institution report.\n\nCommands: /team — institution teams, /teachers — teachers, /pending — pupil requests, /exams — exams, /absent — who stopped practising, /password — reset a pupil's password, /report — weekly report, /month — monthly, /lang — language, /stop — disconnect."],
        ["pupil_connected"] = ["🎉 Привет, <b>{0}</b>! Бот Jumbo подключён.\n\nЯ буду напоминать позаниматься, чтобы не потерять серию 🔥, и покажу твой прогресс.\n\n/me — мой прогресс\n/quiz — мини-викторина\n/goal — цель на день\n/top — рейтинг\n/play — открыть Jumbo\n/remind — напоминания вкл/выкл\n/lang — язык, /stop — отключить", "🎉 Salom, <b>{0}</b>! Jumbo boti ulandi.\n\nSeriyangni 🔥 yo'qotmaslik uchun shug'ullanishni eslatib turaman va natijalaringni ko'rsataman.\n\n/me — mening natijam\n/quiz — mini-viktorina\n/goal — kunlik maqsad\n/top — reyting\n/play — Jumboni ochish\n/remind — eslatmalarni yoqish/o'chirish\n/lang — til, /stop — o'chirish", "🎉 Hi, <b>{0}</b>! The Jumbo bot is connected.\n\nI will remind you to practise so you keep your streak 🔥, and show your progress.\n\n/me — my progress\n/quiz — mini quiz\n/goal — daily goal\n/top — rating\n/play — open Jumbo\n/remind — reminders on/off\n/lang — language, /stop — disconnect"],
        ["pupil_only"] = ["Эта команда для учеников. Подключи бота в настройках Jumbo (кнопка «Открыть бота»).", "Bu buyruq o'quvchilar uchun. Botni Jumbo sozlamalarida ulang («Botni ochish» tugmasi).", "This command is for pupils. Connect the bot in the Jumbo settings (the “Open the bot” button)."],
        ["scope_team"] = ["моя команда", "mening jamoam", "my team"],
        ["scope_school"] = ["моё учебное заведение", "mening muassasam", "my institution"],
        ["scope_region"] = ["мой регион", "mening viloyatim", "my region"],
        ["scope_all"] = ["вся страна", "butun mamlakat", "everyone"],
        ["me_title"] = ["🐘 <b>{0}</b>", "🐘 <b>{0}</b>", "🐘 <b>{0}</b>"],
        ["me_level"] = ["🎓 Уровень: {0}", "🎓 Daraja: {0}", "🎓 Level: {0}"],
        ["me_streak"] = ["🔥 Серия: {0} дн.", "🔥 Seriya: {0} kun", "🔥 Streak: {0} d"],
        ["me_today"] = ["📅 Сегодня: {0} из {1} слов{2}", "📅 Bugun: {0} / {1} so'z{2}", "📅 Today: {0} of {1} words{2}"],
        ["me_lp"] = ["💎 JO: {0}", "💎 JO: {0}", "💎 JO: {0}"],
        ["me_rank"] = ["🏆 Рейтинг недели ({0}): {1} место из {2}", "🏆 Haftalik reyting ({0}): {2} tadan {1}-o'rin", "🏆 Weekly rating ({0}): place {1} of {2}"],
        ["me_norank"] = ["🏆 Рейтинг недели: пока без места — позанимайся!", "🏆 Haftalik reyting: hozircha o'rin yo'q — shug'ullan!", "🏆 Weekly rating: no place yet — go practise!"],
        ["top_title"] = ["🏆 <b>Лучшие за неделю</b> ({0})", "🏆 <b>Hafta yetakchilari</b> ({0})", "🏆 <b>Top of the week</b> ({0})"],
        ["top_line"] = ["{0}. {1} — {2} слов", "{0}. {1} — {2} ta so'z", "{0}. {1} — {2} words"],
        ["top_me_tag"] = ["← ты", "← sen", "← you"],
        ["top_me_row"] = ["{0}. Ты — {1} слов", "{0}. Sen — {1} ta so'z", "{0}. You — {1} words"],
        ["top_hidden"] = ["Скрытый игрок", "Yashirin o'yinchi", "Hidden player"],
        ["top_empty"] = ["На этой неделе пока никого. Стань первым! 🚀", "Bu hafta hali hech kim yo'q. Birinchi bo'l! 🚀", "Nobody yet this week. Be the first! 🚀"],
        ["goal_ask"] = ["🎯 Цель на день сейчас: <b>{0}</b> слов. Выбери новую:", "🎯 Kunlik maqsad hozir: <b>{0}</b> ta so'z. Yangisini tanla:", "🎯 Your daily goal is <b>{0}</b> words. Pick a new one:"],
        ["goal_btn"] = ["{0} слов", "{0} ta so'z", "{0} words"],
        ["goal_set"] = ["🎯 Готово! Цель на день: <b>{0}</b> слов.", "🎯 Tayyor! Kunlik maqsad: <b>{0}</b> ta so'z.", "🎯 Done! Daily goal: <b>{0}</b> words."],
        ["goal_set_toast"] = ["Цель обновлена", "Maqsad yangilandi", "Goal updated"],
        ["play_text"] = ["Нажми, чтобы открыть Jumbo и войти без пароля:", "Jumboni parolsiz ochish uchun bosing:", "Tap to open Jumbo, no password needed:"],
        ["play_btn"] = ["▶️ Играть", "▶️ O'ynash", "▶️ Play"],
        ["quiz_btn"] = ["🧠 Викторина", "🧠 Viktorina", "🧠 Quiz"],
        ["quiz_again"] = ["🧠 Ещё раз", "🧠 Yana bir bor", "🧠 Once more"],
        ["remind_on"] = ["🔔 Напоминания включены. Буду писать вечером, если цель дня ещё не выполнена.", "🔔 Eslatmalar yoqildi. Kunlik maqsad bajarilmasa, kechqurun yozaman.", "🔔 Reminders are on. I will write in the evening if today's goal is not done."],
        ["remind_off"] = ["🔕 Напоминания выключены. Включить снова: /remind", "🔕 Eslatmalar o'chirildi. Qayta yoqish: /remind", "🔕 Reminders are off. Turn them on again: /remind"],
        ["quiz_q"] = ["🧠 <b>Вопрос {0}/{1}</b>\n\nКак переводится слово <b>{2}</b>?", "🧠 <b>Savol {0}/{1}</b>\n\n<b>{2}</b> so'zi qanday tarjima qilinadi?", "🧠 <b>Question {0}/{1}</b>\n\nHow do you translate <b>{2}</b>?"],
        ["quiz_ok"] = ["✅ Верно! <b>{0}</b> — {1}", "✅ To'g'ri! <b>{0}</b> — {1}", "✅ Correct! <b>{0}</b> — {1}"],
        ["quiz_bad"] = ["❌ Не совсем. <b>{0}</b> — это {1}", "❌ Unday emas. <b>{0}</b> — bu {1}", "❌ Not quite. <b>{0}</b> means {1}"],
        ["quiz_done"] = ["🏁 <b>Итог: {0} из {1}</b> {2}\nСлов засчитано: {3}\n📅 Сегодня: {4} из {5}", "🏁 <b>Natija: {1} dan {0}</b> {2}\nHisoblangan so'zlar: {3}\n📅 Bugun: {4} / {5}", "🏁 <b>Result: {0} of {1}</b> {2}\nWords counted: {3}\n📅 Today: {4} of {5}"],
        ["quiz_expired"] = ["Викторина устарела. Начни новую: /quiz", "Viktorina eskirdi. Yangisini boshla: /quiz", "This quiz has expired. Start a new one: /quiz"],
        ["quiz_nowords"] = ["Пока не нашёл слов для викторины.", "Viktorina uchun so'zlar topilmadi.", "I could not find words for a quiz yet."],
        ["quiz_already"] = ["Ты уже ответил на этот вопрос.", "Bu savolga allaqachon javob berding.", "You have already answered this question."],
        ["reminder_risk"] = ["🔥 Серия <b>{0}</b> дн. под угрозой! Сегодня {1} из {2} слов — осталось {3}.", "🔥 <b>{0}</b> kunlik seriya xavf ostida! Bugun {1} / {2} so'z — {3} ta qoldi.", "🔥 Your <b>{0}</b>-day streak is at risk! Today {1} of {2} words — {3} to go."],
        ["reminder_start"] = ["🐘 Привет! Сегодня ещё не занимались. Цель — {0} слов. Позанимаемся пять минут?", "🐘 Salom! Bugun hali shug'ullanmadingiz. Maqsad — {0} ta so'z. Besh daqiqa shug'ullanamizmi?", "🐘 Hi! You have not practised today. The goal is {0} words. Shall we do five minutes?"],
        ["reminder_left"] = ["🐘 Почти получилось! Сегодня {0} из {1} слов, осталось {2}.", "🐘 Deyarli bo'ldi! Bugun {0} / {1} so'z, {2} ta qoldi.", "🐘 Almost there! Today {0} of {1} words, {2} to go."],
        ["decision_ok"] = ["🎉 Учитель принял тебя в команду <b>{0}</b>!", "🎉 O'qituvchi seni <b>{0}</b> jamoasiga qabul qildi!", "🎉 Your teacher accepted you into the team <b>{0}</b>!"],
        ["decision_no"] = ["Заявка в команду <b>{0}</b> отклонена. Выбери другую команду в настройках Jumbo.", "<b>{0}</b> jamoasiga ariza rad etildi. Jumbo sozlamalarida boshqa jamoani tanla.", "Your request to join <b>{0}</b> was declined. Pick another team in the Jumbo settings."],
        ["decision_removed"] = ["Тебя убрали из команды <b>{0}</b>.", "Sen <b>{0}</b> jamoasidan chiqarilding.", "You were removed from the team <b>{0}</b>."],
        ["pw_pick_team"] = ["🔑 <b>Сброс пароля ученика</b>\n\nВыберите команду:", "🔑 <b>O'quvchi parolini tiklash</b>\n\nJamoani tanlang:", "🔑 <b>Reset a pupil's password</b>\n\nChoose a team:"],
        ["pw_pick_pupil"] = ["🔑 Команда <b>{0}</b>. Выберите ученика, которому нужно сбросить пароль:", "🔑 <b>{0}</b> jamoasi. Paroli tiklanadigan o'quvchini tanlang:", "🔑 Team <b>{0}</b>. Choose the pupil whose password to reset:"],
        ["pw_no_pupils"] = ["В команде <b>{0}</b> пока нет подтверждённых учеников.", "<b>{0}</b> jamoasida hozircha tasdiqlangan o'quvchilar yo'q.", "The team <b>{0}</b> has no approved pupils yet."],
        ["pw_confirm"] = ["Сбросить пароль ученика <b>{0}</b> (логин: <code>{1}</code>)?\n\nСтарый пароль перестанет работать, ученик выйдет из аккаунта на всех устройствах.", "<b>{0}</b> o'quvchisining (login: <code>{1}</code>) parolini tiklaysizmi?\n\nEski parol ishlamay qoladi, o'quvchi barcha qurilmalarda hisobdan chiqadi.", "Reset the password of <b>{0}</b> (login: <code>{1}</code>)?\n\nThe old password stops working and the pupil is signed out on every device."],
        ["pw_done"] = ["🔑 Новый пароль ученика <b>{0}</b> (логин: <code>{1}</code>, команда <b>{2}</b>):\n\n<code>{3}</code>\n\nПередайте его ученику. Старый пароль и вход на всех устройствах больше не действуют; ученик может сменить пароль в Настройках.", "🔑 <b>{0}</b> o'quvchisining (login: <code>{1}</code>, jamoa <b>{2}</b>) yangi paroli:\n\n<code>{3}</code>\n\nUni o'quvchiga bering. Eski parol va barcha qurilmalardagi kirish endi ishlamaydi; o'quvchi parolni Sozlamalarda almashtira oladi.", "🔑 The new password of <b>{0}</b> (login: <code>{1}</code>, team <b>{2}</b>):\n\n<code>{3}</code>\n\nGive it to the pupil. The old password and every sign-in no longer work; the pupil can change the password in Settings."],
        ["pw_missing"] = ["Ученик не найден: возможно, его уже убрали из команды.", "O'quvchi topilmadi: jamoadan chiqarilgan bo'lishi mumkin.", "The pupil was not found: maybe they were already removed from the team."],
        ["btn_pw_reset"] = ["🔑 Сбросить пароль", "🔑 Parolni tiklash", "🔑 Reset the password"],
        ["promo_info"] = ["🎟 <b>Промокод Silver для ученика</b>\n\nПодарите ученику месяц Silver: он вводит код на сайте jumbo.uz (страница «Версии», поле «Промокод») и получает Silver на 1 месяц без оплаты. Код одноразовый, действует {2} дней.\n\nВ этом месяце можно создать ещё <b>{0}</b> из <b>{1}</b> (столько, сколько у вас подтверждённых учеников в командах, не больше 30).", "🎟 <b>O'quvchi uchun Silver promokodi</b>\n\nO'quvchiga 1 oy Silver sovg'a qiling: u kodni jumbo.uz saytida («Versiyalar» sahifasi, «Promokod» maydoni) kiritadi va to'lovsiz 1 oylik Silver oladi. Kod bir martalik, {2} kun amal qiladi.\n\nBu oy yana <b>{0}</b> ta kod yaratish mumkin (jami <b>{1}</b> ta: jamoalaringizdagi tasdiqlangan o'quvchilar soni, ko'pi bilan 30).", "🎟 <b>Silver promo code for a pupil</b>\n\nGive a pupil a month of Silver: the pupil types the code on jumbo.uz (the “Versions” page, the “Promo code” field) and gets Silver for 1 month without paying. A code works once and is valid for {2} days.\n\nThis month you can still make <b>{0}</b> of <b>{1}</b> codes (as many as you have approved pupils in your teams, at most 30)."],
        ["promo_none_pupils"] = ["У вас пока нет подтверждённых учеников в командах: промокодов можно создать столько, сколько у вас учеников. Ученики вступают в команду на сайте, вы принимаете их командой /pending.", "Jamoalaringizda hali tasdiqlangan o'quvchilar yo'q: promokodlar soni o'quvchilar soniga teng. O'quvchilar saytda jamoaga qo'shiladi, siz ularni /pending orqali qabul qilasiz.", "You have no approved pupils in your teams yet: you can make as many codes as you have pupils. Pupils join a team on the site and you accept them with /pending."],
        ["promo_limit"] = ["В этом месяце вы уже создали все {0} промокодов. Новые можно будет создать с 1-го числа следующего месяца.", "Bu oy siz barcha {0} ta promokodni yaratdingiz. Yangilarini keyingi oyning 1-sanasidan yaratish mumkin.", "You have already made all {0} codes this month. New ones can be made from the 1st of next month."],
        ["btn_promo_new"] = ["🎟 Создать промокод", "🎟 Promokod yaratish", "🎟 Make a promo code"],
        ["promo_issued"] = ["🎟 Промокод Silver:\n\n<code>{0}</code>\n\nПередайте его ученику. Он вводит код на сайте jumbo.uz (страница «Версии», поле «Промокод») и получает Silver на 1 месяц. Код одноразовый, действует до {1}.\n\nОсталось кодов в этом месяце: <b>{2}</b>.", "🎟 Silver promokodi:\n\n<code>{0}</code>\n\nUni o'quvchiga bering. U kodni jumbo.uz saytida («Versiyalar» sahifasi, «Promokod» maydoni) kiritadi va 1 oylik Silver oladi. Kod bir martalik, {1} gacha amal qiladi.\n\nBu oy qolgan kodlar: <b>{2}</b>.", "🎟 Silver promo code:\n\n<code>{0}</code>\n\nGive it to the pupil. They type it on jumbo.uz (the “Versions” page, the “Promo code” field) and get Silver for 1 month. The code works once and is valid until {1}.\n\nCodes left this month: <b>{2}</b>."],
        ["btn_cancel"] = ["Отмена", "Bekor qilish", "Cancel"],
        ["btn_back"] = ["← Назад", "← Orqaga", "← Back"],
        ["toast_pw_done"] = ["Пароль сброшен", "Parol tiklandi", "Password reset"],
        // the director's exam report (/examreport): a summary and the buttons that open the page /r/<token>/exams
        ["examreport_title"] = ["📄 <b>Отчёт по экзаменам «{0}» {1}</b>", "📄 <b>«{0}» imtihonlar hisoboti, {1}</b>", "📄 <b>Exam report of “{0}” {1}</b>"],
        ["examreport_p_week"] = ["за неделю", "bir hafta uchun", "for the week"],
        ["examreport_p_month"] = ["за месяц", "bir oy uchun", "for the month"],
        ["examreport_p_term"] = ["за учебный год", "o'quv yili uchun", "for the school year"],
        ["examreport_none"] = [
            "В этом периоде экзаменов не было. Когда учителя проведут экзамены по коду, результаты появятся здесь.",
            "Bu davrda imtihonlar bo'lmagan. O'qituvchilar kod bilan imtihon o'tkazganda natijalar shu yerda ko'rinadi.",
            "There were no exams in this period. When teachers hold exams by code, the results will appear here."],
        ["examreport_totals"] = ["Проведено экзаменов: {0}, попыток: {1}", "O'tkazilgan imtihonlar: {0}, urinishlar: {1}", "Exams held: {0}, attempts: {1}"],
        ["examreport_part"] = ["Участвовали: {0} из {1} учеников", "Qatnashdi: {0} / {1} o'quvchi", "Took part: {0} of {1} pupils"],
        ["examreport_avg"] = ["Средний результат: {0}%", "O'rtacha natija: {0}%", "Average result: {0}%"],
        ["examreport_best"] = ["🏆 Лучшая команда: {0} — {1}%", "🏆 Eng yaxshi jamoa: {0} — {1}%", "🏆 Best team: {0} — {1}%"],
        ["examreport_weak"] = ["⚠️ Слабее всех: {0} — {1}%", "⚠️ Eng past natija: {0} — {1}%", "⚠️ Lowest: {0} — {1}%"],
        ["examreport_silent"] = ["Без экзаменов за период: {0}", "Davrda imtihonsiz: {0}", "No exams in the period: {0}"],
        ["examreport_btn"] = ["📄 Открыть отчёт", "📄 Hisobotni ochish", "📄 Open the report"],
        ["digest_examlink"] = [
            "Отчёт по экзаменам по командам (с именами учеников):",
            "Jamoalar bo'yicha imtihon hisoboti (o'quvchilar ismlari bilan):",
            "Exam report by team (with pupil names):"],
        ["digest_empty"] = ["Пока в командах нет подтверждённых учеников.", "Hozircha jamoalarda tasdiqlangan o'quvchilar yo'q.", "There are no approved pupils in the teams yet."],
        // ── the choice of the role at /start, curators and parents ──
        ["role_ask"] = [
            "Здравствуйте! Я бот Jumbo. 🐘\n\nКто вы? Выберите роль:",
            "Assalomu alaykum! Men Jumbo botiman. 🐘\n\nSiz kimsiz? Rolni tanlang:",
            "Hello! I am the Jumbo bot. 🐘\n\nWho are you? Choose your role:"],
        ["btn_role_teacher"] = ["👩‍🏫 Учитель", "👩‍🏫 O'qituvchi", "👩‍🏫 Teacher"],
        ["btn_role_director"] = ["🏫 Директор", "🏫 Direktor", "🏫 Director"],
        ["btn_role_pupil"] = ["🎒 Ученик", "🎒 O'quvchi", "🎒 Pupil"],
        ["btn_role_curator"] = ["🧑‍💼 Куратор", "🧑‍💼 Kurator", "🧑‍💼 Curator"],
        ["btn_role_parent"] = ["👪 Родитель", "👪 Ota-ona", "👪 Parent"],
        ["howto_teacher"] = [
            "👩‍🏫 <b>Учитель</b>\n\nОткройте на сайте jumbo.uz кабинет учителя → раздел «Telegram» → «Подключить мой Telegram». Нажмите на полученную ссылку и кнопку «Старт» — я пришлю заявки учеников и отчёты.",
            "👩‍🏫 <b>O'qituvchi</b>\n\njumbo.uz saytida o'qituvchi kabineti → «Telegram» bo'limi → «Telegramimni ulash». Hosil bo'lgan havolani bosing va «Start» tugmasini bosing — men o'quvchilar arizalari va hisobotlarni yuboraman.",
            "👩‍🏫 <b>Teacher</b>\n\nOpen the teacher cabinet on jumbo.uz → the “Telegram” section → “Connect my Telegram”. Tap the link you get and press “Start” — I will send you pupil requests and reports."],
        ["howto_director"] = [
            "🏫 <b>Директор</b>\n\nОткройте на сайте jumbo.uz кабинет → раздел «Telegram» → «Подключить мой Telegram». Нажмите на полученную ссылку и кнопку «Старт» — каждый понедельник я буду присылать сводку по школе.",
            "🏫 <b>Direktor</b>\n\njumbo.uz saytida kabinet → «Telegram» bo'limi → «Telegramimni ulash». Hosil bo'lgan havolani bosing va «Start» tugmasini bosing — har dushanba maktab bo'yicha hisobot yuboraman.",
            "🏫 <b>Director</b>\n\nOpen the cabinet on jumbo.uz → the “Telegram” section → “Connect my Telegram”. Tap the link you get and press “Start” — every Monday I will send the school summary."],
        ["howto_pupil"] = [
            "🎒 <b>Ученик</b>\n\nОткройте на сайте jumbo.uz (или в приложении) Настройки → «Telegram-бот» → «Подключить бота». Нажмите на ссылку и «Старт» — я напомню позаниматься и сыграю с вами в мини-викторину.",
            "🎒 <b>O'quvchi</b>\n\njumbo.uz saytida (yoki ilovada) Sozlamalar → «Telegram-bot» → «Botni ulash». Havolani bosing va «Start» tugmasini bosing — mashq qilishni eslataman va mini-viktorina o'ynaymiz.",
            "🎒 <b>Pupil</b>\n\nOpen Settings on jumbo.uz (or in the app) → “Telegram bot” → “Connect the bot”. Tap the link and press “Start” — I will remind you to practise and play a mini quiz with you."],
        ["curator_none"] = [
            "🧑‍💼 <b>Куратор</b>\n\nВаш Telegram ID: <code>{0}</code>\n\nОн пока не указан ни в одной команде. Передайте этот номер учителю: он вводит его на странице своей команды на jumbo.uz («Куратор команды»). Потом нажмите /start и выберите «Куратор» ещё раз.",
            "🧑‍💼 <b>Kurator</b>\n\nSizning Telegram ID raqamingiz: <code>{0}</code>\n\nU hali birorta jamoada ko'rsatilmagan. Bu raqamni o'qituvchiga bering: u jumbo.uz saytida jamoa sahifasida («Jamoa kuratori») kiritadi. Keyin /start ni bosib, yana «Kurator» ni tanlang.",
            "🧑‍💼 <b>Curator</b>\n\nYour Telegram ID: <code>{0}</code>\n\nIt is not set in any team yet. Give this number to the teacher: they enter it on the team page on jumbo.uz (“Team curator”). Then press /start and choose “Curator” again."],
        ["curator_ok"] = [
            "✅ Готово! Вы подключены как куратор.\n\nВаши команды: {0}.\n\n/class — достижения учеников\n/exams — последние данные экзаменов\n/stop — отключиться",
            "✅ Tayyor! Siz kurator sifatida ulandingiz.\n\nJamoalaringiz: {0}.\n\n/class — o'quvchilar yutuqlari\n/exams — oxirgi imtihon natijalari\n/stop — uzish",
            "✅ Done! You are connected as a curator.\n\nYour teams: {0}.\n\n/class — achievements of the pupils\n/exams — the latest exam data\n/stop — disconnect"],
        ["curator_only"] = [
            "Эта команда для кураторов. Нажмите /start и выберите роль «Куратор» (ваш Telegram ID должен быть указан в команде).",
            "Bu buyruq kuratorlar uchun. /start ni bosib, «Kurator» rolini tanlang (Telegram ID raqamingiz jamoada ko'rsatilgan bo'lishi kerak).",
            "This command is for curators. Press /start and choose the role “Curator” (your Telegram ID must be set in the team)."],
        ["curator_lost"] = [
            "Ваш Telegram ID больше не указан ни в одной команде. Обратитесь к учителю.",
            "Telegram ID raqamingiz endi hech bir jamoada ko'rsatilmagan. O'qituvchiga murojaat qiling.",
            "Your Telegram ID is not set in any team any more. Ask the teacher."],
        ["curator_legend"] = [
            "📖 книга сейчас · 🏆 пройдено книг · 🔥 дней подряд · 💎 JO",
            "📖 hozirgi kitob · 🏆 tugatilgan kitoblar · 🔥 ketma-ket kunlar · 💎 JO",
            "📖 current book · 🏆 books completed · 🔥 days in a row · 💎 JO"],
        ["curator_class_title"] = ["👥 <b>{0}</b> — учеников: {1}", "👥 <b>{0}</b> — o'quvchilar: {1}", "👥 <b>{0}</b> — pupils: {1}"],
        ["curator_pupil_line"] = ["• <b>{0}</b> — 📖 {1} · 🏆 {2} · 🔥 {3} · 💎 {4}", "• <b>{0}</b> — 📖 {1} · 🏆 {2} · 🔥 {3} · 💎 {4}", "• <b>{0}</b> — 📖 {1} · 🏆 {2} · 🔥 {3} · 💎 {4}"],
        ["curator_no_pupils"] = [
            "В команде «{0}» пока нет подтверждённых учеников.",
            "«{0}» jamoasida hozircha tasdiqlangan o'quvchilar yo'q.",
            "The team “{0}” has no approved pupils yet."],
        ["curator_exam_title"] = ["📝 <b>{0}</b> — последний экзамен каждого ученика", "📝 <b>{0}</b> — har bir o'quvchining oxirgi imtihoni", "📝 <b>{0}</b> — the latest exam of each pupil"],
        ["curator_exam_line"] = ["• <b>{0}</b> — {1}% · {2}", "• <b>{0}</b> — {1}% · {2}", "• <b>{0}</b> — {1}% · {2}"],
        ["curator_exam_without"] = ["Без экзамена: {0}", "Imtihonsiz: {0}", "No exam yet: {0}"],
        ["curator_exam_none"] = [
            "В команде «{0}» пока нет результатов экзаменов.",
            "«{0}» jamoasida hozircha imtihon natijalari yo'q.",
            "The team “{0}” has no exam results yet."],
        ["btn_share_phone"] = ["📱 Поделиться номером", "📱 Raqamni ulashish", "📱 Share my number"],
        ["parent_ask"] = [
            "👪 <b>Родитель</b>\n\nЧтобы найти ваших детей, нажмите кнопку «Поделиться номером» внизу. Я сравню ваш номер с номером телефона, который указан при регистрации ученика на jumbo.uz.",
            "👪 <b>Ota-ona</b>\n\nFarzandlaringizni topish uchun pastdagi «Raqamni ulashish» tugmasini bosing. Men raqamingizni jumbo.uz saytida o'quvchi ro'yxatdan o'tganda ko'rsatilgan telefon raqami bilan solishtiraman.",
            "👪 <b>Parent</b>\n\nTo find your children, press the “Share my number” button below. I will compare your number with the phone number given when the pupil registered on jumbo.uz."],
        ["parent_wrong_contact"] = [
            "Отправьте, пожалуйста, свой собственный номер — кнопкой «Поделиться номером».",
            "Iltimos, o'zingizning raqamingizni «Raqamni ulashish» tugmasi bilan yuboring.",
            "Please send your own number with the “Share my number” button."],
        ["parent_none"] = [
            "Ученики с этим номером не найдены. Номер телефона должен быть указан в профиле ученика на jumbo.uz (Настройки → Профиль). Когда его добавят, нажмите /start и выберите «Родитель» ещё раз.",
            "Bu raqam bilan o'quvchilar topilmadi. Telefon raqami o'quvchi profilida jumbo.uz saytida ko'rsatilgan bo'lishi kerak (Sozlamalar → Profil). Qo'shilgach, /start ni bosib, yana «Ota-ona» ni tanlang.",
            "No pupils with this number were found. The phone number must be set in the pupil's profile on jumbo.uz (Settings → Profile). When it is added, press /start and choose “Parent” again."],
        ["parent_ok"] = [
            "✅ Готово! Найдено детей: {0}.\n\nЯ буду присылать сообщения о новых наградах и результатах экзаменов.\n\n/children — как у них дела\n/awards — награды\n/stop — отключиться",
            "✅ Tayyor! Topilgan farzandlar: {0}.\n\nYangi mukofotlar va imtihon natijalari haqida xabar yuboraman.\n\n/children — ahvoli\n/awards — mukofotlar\n/stop — uzish",
            "✅ Done! Children found: {0}.\n\nI will send you a message about new awards and exam results.\n\n/children — how they are doing\n/awards — awards\n/stop — disconnect"],
        ["parent_only"] = [
            "Эта команда для родителей. Нажмите /start и выберите роль «Родитель».",
            "Bu buyruq ota-onalar uchun. /start ni bosib, «Ota-ona» rolini tanlang.",
            "This command is for parents. Press /start and choose the role “Parent”."],
        ["parent_nochildren_now"] = [
            "Сейчас по вашему номеру нет учеников. Проверьте номер телефона в профиле ученика на jumbo.uz.",
            "Hozir raqamingiz bo'yicha o'quvchilar yo'q. jumbo.uz saytida o'quvchi profilidagi telefon raqamini tekshiring.",
            "There are no pupils with your number right now. Check the phone number in the pupil's profile on jumbo.uz."],
        ["child_card"] = [
            "👤 <b>{0}</b>{1}\n📖 Сейчас: книга {2}\n🏆 Пройдено книг: {3}\n🔥 Дней подряд: {4}\n📅 Слов за неделю: {5}\n📝 Последний экзамен: {6}",
            "👤 <b>{0}</b>{1}\n📖 Hozir: {2}-kitob\n🏆 Tugatilgan kitoblar: {3}\n🔥 Ketma-ket kunlar: {4}\n📅 Haftalik so'zlar: {5}\n📝 Oxirgi imtihon: {6}",
            "👤 <b>{0}</b>{1}\n📖 Now: book {2}\n🏆 Books completed: {3}\n🔥 Days in a row: {4}\n📅 Words this week: {5}\n📝 Latest exam: {6}"],
        ["child_awards_title"] = ["🏆 <b>Награды: {0}</b>", "🏆 <b>Mukofotlar: {0}</b>", "🏆 <b>Awards: {0}</b>"],
        ["child_awards_none"] = ["Наград пока нет.", "Hozircha mukofotlar yo'q.", "No awards yet."],
        ["parent_award"] = [
            "🏆 <b>{0}</b> получает награду: «{1}»! Поздравляем!",
            "🏆 <b>{0}</b> mukofot oldi: «{1}»! Tabriklaymiz!",
            "🏆 <b>{0}</b> earned an award: “{1}”! Congratulations!"],
        ["parent_exam"] = [
            "📝 <b>{0}</b> сдал(а) экзамен: {1}% ({2} из {3}), книга {4}.",
            "📝 <b>{0}</b> imtihon topshirdi: {1}% ({2} / {3}), {4}-kitob.",
            "📝 <b>{0}</b> took an exam: {1}% ({2} of {3}), book {4}."],
    };

    public static string Get(string lang, string key, params object[] args)
    {
        if (lang == "uzn")      // Uzbek in the new alphabet: the Uzbek template converted (the arguments, names of people and schools, are NOT)
        {
            var converted = Jumbo.Shared.UzbekAlphabet.ToNew(T[key][1]);
            return args.Length == 0 ? converted : string.Format(converted, args);
        }
        var i = Array.IndexOf(Languages, lang);
        if (i < 0) i = 0;
        var text = T[key][i];
        return args.Length == 0 ? text : string.Format(text, args);
    }
}
