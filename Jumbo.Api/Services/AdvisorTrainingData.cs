using Jumbo.Shared.Dtos;

namespace Jumbo.Api.Services;

// The phrases the intent model learns from: a learner's question in Russian, English, Uzbek (latin) and Turkish, by what it asks for. A few
// off-topic phrases teach it to say "I do not understand" instead of guessing. More phrases = better understanding: add them here (the tests
// keep a separate list of questions that were never trained on).
public static class AdvisorTrainingData
{
    public static IReadOnlyList<(string Intent, string Text)> Rows { get; } = Build();

    private static List<(string, string)> Build()
    {
        var rows = new List<(string, string)>();
        void Add(string intent, string phrases)
        {
            foreach (var p in phrases.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) rows.Add((intent, p));
        }

        Add(AdvisorIntents.Greeting,
            "привет|здравствуй|добрый день|добрый вечер|доброе утро|хай|салам|привет джамбо|" +
            "hi|hello|hey|good morning|good evening|hi jumbo|hello there|" +
            "salom|assalomu alaykum|hayrli kun|hayrli tong|qalaysan|salom jumbo|hayrli kech|" +
            "merhaba|selam|günaydın|iyi akşamlar|nasılsın|merhaba jumbo|iyi günler");

        Add(AdvisorIntents.Thanks,
            "спасибо|благодарю|спс|большое спасибо|круто спасибо|отлично спасибо|пасиб|" +
            "thanks|thank you|thx|thank you so much|great thanks|cool thanks|many thanks|" +
            "rahmat|katta rahmat|rahmat jumbo|juda yaxshi rahmat|raxmat|tashakkur|rahmat senga|" +
            "teşekkürler|sağ ol|çok teşekkürler|teşekkür ederim|tamam sağ ol|eyvallah|sağ olasın");

        Add(AdvisorIntents.Plan,
            "что делать сегодня|план на сегодня|что мне сегодня учить|с чего начать|чем заняться сегодня|что мне делать|дай задание на сегодня|что на сегодня|" +
            "what should i do today|plan for today|what to learn today|where do i start|what now|give me a task for today|what is my plan|what should i study|" +
            "bugun nima qilaman|bugungi reja|bugun nimani o'rganay|nimadan boshlayman|menga bugun vazifa ber|hozir nima qilay|reja ber|nima o'rganay|" +
            "bugün ne yapmalıyım|bugünün planı|bugün ne öğreneyim|nereden başlayayım|şimdi ne yapayım|bana bugün için görev ver|planım ne|ne çalışayım|" +
            // the same wish in other forms (the endings change the look of the words, the model needs to see them)
            "что мне нужно сегодня сделать|какие у меня задачи на сегодня|чем мне заняться|что сейчас делать|" +
            "what do i need to do today|what are my tasks for today|what can i do now|what is there to do today|" +
            "bugun men nima qilishim lozim|bugun nima qilish kerak|bugun qanday vazifalar bor|bugun nimani qilsam bo'ladi|hozir men nima qilishim kerak edi|nimalarni qilishim kerak|" +
            "bugün ne yapmam lazım|bugün hangi görevler var|şimdi ne yapabilirim|bugün yapılacak ne var");

        Add(AdvisorIntents.Repeat,
            "что повторить|какие слова повторить|я забываю слова|повтори со мной слова|какие слова я плохо знаю|что я забыл|слова для повторения|хочу повторить|" +
            "what should i repeat|which words to review|i keep forgetting words|words to repeat|which words do i know badly|what did i forget|let me review|i want to practice old words|" +
            "nimani takrorlay|qaysi so'zlarni takrorlash kerak|so'zlarni unutaman|takrorlash uchun so'zlar|qaysi so'zlarni yomon bilaman|nimani unutdim|eski so'zlarni takrorlayman|takrorlamoqchiman|" +
            "neyi tekrar etmeliyim|hangi kelimeleri tekrar edeyim|kelimeleri unutuyorum|tekrar için kelimeler|hangi kelimeleri kötü biliyorum|neyi unuttum|eski kelimeleri tekrar etmek istiyorum|tekrar yapalım");

        Add(AdvisorIntents.Progress,
            "как мои дела|мой прогресс|сколько слов я выучил|как у меня успехи|покажи результаты|мои успехи|сколько я прошёл|как я учусь|" +
            "how am i doing|my progress|how many words have i learned|show my results|how far am i|my score|how is my learning|am i making progress|" +
            "ishlarim qanday|mening yutuqlarim|nechta so'z o'rgandim|natijalarimni ko'rsat|qanchalik oldinga ketdim|o'qishim qanday|yutuqlarim|natijalarim|" +
            "nasıl gidiyorum|ilerlemem|kaç kelime öğrendim|sonuçlarımı göster|ne kadar ilerledim|öğrenmem nasıl|başarılarım|sonuçlarım");

        Add(AdvisorIntents.Streak,
            "сколько дней подряд|моя серия|что с серией|серия дней|не потеряю ли я серию|мой огонь|сколько дней я занимаюсь подряд|серия|" +
            "my streak|how many days in a row|will i lose my streak|streak days|what about my streak|days in a row|my fire|streak|" +
            "ketma-ket necha kun|mening seriyam|seriyam nima bo'ldi|seriyani yo'qotmaymanmi|ketma-ket kunlar|olovim|seriya|necha kundan beri o'qiyapman|" +
            "arka arkaya kaç gün|serim|serim ne durumda|serimi kaybeder miyim|ardışık günler|ateşim|seri|kaç gündür çalışıyorum");

        Add(AdvisorIntents.Next,
            "какая следующая тема|что дальше|следующая тема|куда идти дальше|какая тема дальше|продолжить обучение|следующий урок|какую тему учить|" +
            "what is the next topic|what next|next topic|where to go next|which topic comes next|continue learning|next lesson|which topic should i learn|" +
            "keyingi mavzu qaysi|keyin nima|keyingi mavzu|keyin qayerga boray|qaysi mavzu keyin|o'qishni davom ettirish|keyingi dars|qaysi mavzuni o'rganay|" +
            "sonraki konu hangisi|sırada ne var|sonraki konu|şimdi nereye gideyim|hangi konu sırada|öğrenmeye devam|sonraki ders|hangi konuyu öğreneyim");

        Add(AdvisorIntents.Tips,
            "дай совет|как лучше учить|как учить быстрее|как запомнить слова|совет по обучению|как быстро выучить английский|посоветуй что-нибудь|как не забывать слова|" +
            "give me a tip|how to learn better|how to learn faster|how to remember words|study advice|how can i learn english quickly|advise me|how not to forget words|" +
            "maslahat ber|qanday yaxshiroq o'rganaman|tezroq o'rganish yo'li|so'zlarni qanday eslab qolaman|o'qish bo'yicha maslahat|ingliz tilini tez o'rganish|menga maslahat ber|so'zlarni unutmaslik uchun nima qilay|" +
            "tavsiye ver|nasıl daha iyi öğrenirim|nasıl daha hızlı öğrenirim|kelimeleri nasıl hatırlarım|öğrenme tavsiyesi|ingilizceyi hızlı öğrenme|bana tavsiye ver|kelimeleri unutmamak için ne yapayım");

        // Not about learning: the model must not stretch a nearby intent over these.
        Add(AdvisorIntents.Unknown,
            "какая погода сегодня|расскажи анекдот|кто президент|сколько будет два плюс два|где купить пиццу|" +
            "what is the weather today|tell me a joke|who is the president|what is two plus two|where to buy pizza|capital of france|" +
            "ob-havo qanday|latifa ayt|prezident kim|ikki ko'paytirish ikki nechta|pitsa qayerda sotiladi|" +
            "hava nasıl|fıkra anlat|cumhurbaşkanı kim|iki artı iki kaç|pizza nereden alınır|" +
            // words that also appear in real questions ("today", "next", "how many") inside questions that are about something else
            "сколько стоит доллар сегодня|какая сегодня дата|что сегодня по телевизору|сколько стоит хлеб|который час|какой сегодня праздник|" +
            "how much is a dollar today|what is the date today|what is on tv today|how much does bread cost|what time is it|which holiday is today|" +
            "bugun dollar narxi qancha|bugun sana nechi|bugun televizorda nima bor|non qancha turadi|soat nechi|bugun qanaqa bayram|" +
            "bugün dolar ne kadar|bugün tarih ne|bugün televizyonda ne var|ekmek kaç lira|saat kaç|bugün hangi bayram");

        return rows;
    }
}
