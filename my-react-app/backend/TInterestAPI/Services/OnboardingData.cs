using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Services;

//
// Опция для вопроса анкеты (Onboarding).
// 
// name="Id" Уникальный идентификатор опции 
// name="Text" Текст опции 
public record OnboardingOption(int Id, string Text);

//
// Вопрос анкеты с набором опций.
// 
// name="Id">Уникальный идентификатор вопроса
// name="Text">Текст вопроса
// name="Options">Список доступных опций
public record OnboardingQuestion(int Id, string Text, OnboardingOption[] Options);

//
// Статический класс с данными анкеты и весами вопросов.
// 
public static class OnboardingData
{
    //Список всех вопросов анкеты с опциями.
    public static readonly List<OnboardingQuestion> Questions = new()
    {
        new OnboardingQuestion(1, "Какие интересы вам ближе?", new[]
        {
            new OnboardingOption(101, "Путешествия"),
            new OnboardingOption(102, "Кино и сериалы"),
            new OnboardingOption(103, "Музыка и концерты"),
            new OnboardingOption(104, "Чтение и литература"),
            new OnboardingOption(105, "Видеоигры и гейминг"),
            new OnboardingOption(106, "Спорт и активный отдых"),
            new OnboardingOption(107, "Кулинария и гастрономия"),
            new OnboardingOption(108, "Другое")
        }),
        new OnboardingQuestion(2, "Как предпочитаете проводить свободное время?", new[]
        {
            new OnboardingOption(201, "Посещение мероприятий (концерты, театр, выставки)"),
            new OnboardingOption(202, "Активно (походы и велосипеды)"),
            new OnboardingOption(203, "Спокойно (дом, книги, кино)"),
            new OnboardingOption(204, "Создание цифрового контента (фото, видео, монтаж)"),
            new OnboardingOption(205, "Встречи с друзьями"),
            new OnboardingOption(206, "Путешествия и экскурсии"),
            new OnboardingOption(207, "Другое")
        }),

        new OnboardingQuestion(3, "Какую атмосферу общения вы предпочитаете?", new[]
        {
            new OnboardingOption(301, "Лёгкий флирт"),
            new OnboardingOption(302, "Глубокие разговоры"),
            new OnboardingOption(303, "Обсуждение хобби"),
            new OnboardingOption(304, "Партнёрские отношения"),
            new OnboardingOption(305, "Философская беседа"),
            new OnboardingOption(306, "Непринуждённая"),
            new OnboardingOption(307, "Другое")
        }),

        new OnboardingQuestion(4, "Что для вас главное в жизни?", new[]
        {
            new OnboardingOption(401, "Саморазвитие и новые знания"),
            new OnboardingOption(402, "Успех и признание"),
            new OnboardingOption(403, "Помощь другим"),
            new OnboardingOption(404, "Семья и друзья"),
            new OnboardingOption(405, "Творчество"),
            new OnboardingOption(406, "Другое")
        }),

        new OnboardingQuestion(5, "Какой формат знакомства вам предпочтителен?", new[]
        {
            new OnboardingOption(501, "Онлайн-общение"),
            new OnboardingOption(502, "Встречи в живую"),
            new OnboardingOption(503, "Совместные занятия"),
            new OnboardingOption(504, "Групповые мероприятия"),
            new OnboardingOption(505, "Текстовые сообщения"),
            new OnboardingOption(506, "Случайная встреча"),
            new OnboardingOption(507, "Другое")
        }),

        new OnboardingQuestion(6, "Какие привычки вам ближе?", new[]
        {
            new OnboardingOption(601, "Чёткое планирование всего"),
            new OnboardingOption(602, "Импровизация и спонтанные решения"),
            new OnboardingOption(603, "Спорт и ЗОЖ"),
            new OnboardingOption(604, "Ранний подъём"),
            new OnboardingOption(605, "Ночная активность"),
            new OnboardingOption(606, "Постоянное изучение нового"),
            new OnboardingOption(607, "Сознательное время для отдыха"),
            new OnboardingOption(608, "Другое")
        }),

        new OnboardingQuestion(7, "Какие темы для разговора вам интересны?", new[]
        {
            new OnboardingOption(701, "Искусство и культура"),
            new OnboardingOption(702, "Наука и технологии"),
            new OnboardingOption(703, "Животные и природа"),
            new OnboardingOption(704, "Кино и музыка"),
            new OnboardingOption(705, "Психология и саморазвитие"),
            new OnboardingOption(706, "Дружеское общение"),
            new OnboardingOption(707, "Другое")
        }),
    };

    //Вес каждого вопроса при расчете матчинга (сумма = 7.7).
    public static readonly Dictionary<int, double> QuestionWeights = new()
    {
        [1] = 1.0,  // интересы
        [2] = 1.0,  // активности / досуг
        [3] = 1.2,  // атмосфера общения
        [4] = 1.4,  // приоритеты / ценности
        [5] = 1.3,  // формат знакомства
        [6] = 0.7,  // привычки
        [7] = 1.1   // темы разговора
    };
    // Карта: QuestionId → OptionId для "Другое"
    public static readonly Dictionary<int, int> OtherOptionIds =
        Questions.ToDictionary(
            q => q.Id,
            q => q.Options.First(o => o.Text == "Другое").Id
        );

    //Суммарный вес всех вопросов.
    public const double TotalWeight = 7.7;

    //Порог совпадения для матчинга (50%).
    public const double MatchThreshold = 0.5;

    // Вес каждой опции (OptionId -> Weight). "Другое" = 0.30
    public static readonly IReadOnlyDictionary<int, double> OptionWeights =
        new Dictionary<int, double>
        {
            // Q1
            [101] = 1.05,
            [102] = 0.95,
            [103] = 0.95,
            [104] = 1.00,
            [105] = 1.00,
            [106] = 1.05,
            [107] = 0.95,
            [108] = 0.30,

            // Q2 activities
            [201] = 1.00, // Посещение мероприятий
            [202] = 1.05, // Активно (was 203)
            [203] = 1.00, // Спокойно (was 205)
            [204] = 1.00, // Создание цифрового контента (New)
            [205] = 0.90, // Встречи с друзьями (was 204)
            [206] = 1.05, // Путешествия (was 202)
            [207] = 0.30, // Другое (was 206)

            // Q3 atmospheres
            [301] = 0.95,
            [302] = 1.10,
            [303] = 0.95,
            [304] = 1.05,
            [305] = 1.00,
            [306] = 0.85,
            [307] = 0.30,

            // Q4 priorities
            [401] = 1.15,
            [402] = 0.95,
            [403] = 1.05,
            [404] = 1.10, // Семья и друзья (was 405)
            [405] = 1.05, // Творчество (was 404)
            [406] = 0.30,

            // Q5 formats
            [501] = 0.90,
            [502] = 1.00,
            [503] = 1.00,
            [504] = 0.90,
            [505] = 0.85,
            [506] = 1.00, // Случайная встреча (New)
            [507] = 0.30, // Другое (was 506)

            // Q6 habits
            [601] = 0.95, // Планирование (was 602)
            [602] = 0.95, // Импровизация (was 601)
            [603] = 0.85, // Спорт и ЗОЖ (was 604)
            [604] = 0.80, // Ранний подъём (was 605)
            [605] = 0.80, // Ночная активность (was 606)
            [606] = 1.00, // Постоянное изучение нового (was 607)
            [607] = 0.85, // Отдых (was 603)
            [608] = 0.30,

            // Q7 topics
            [701] = 1.00,
            [702] = 1.00, 
            [703] = 0.90,
            [704] = 0.85,
            [705] = 1.05,
            [706] = 0.85,
            [707] = 0.30  
        };

    public enum ClusterFamily
    {
        Leisure,
        Communication,
        Topics,
        Values,
        Rhythm
    }

    public sealed record ClusterRule(int OptionId, double WeightInCluster);

    public sealed record ClusterDefinition(
        int Id,                
        string Code,           
        ClusterFamily Family,  
        string Name,
        ClusterRule[] Rules
    );

    public sealed record UserClusterScore(
        int ClusterId,
        string Code,
        ClusterFamily Family,
        double Score,
        bool IsPrimary
    );


    public static readonly IReadOnlyList<ClusterDefinition> Clusters = new List<ClusterDefinition>
{
    // D01–D14 Leisure
    new( 1,"D01",ClusterFamily.Leisure,"Активный outdoor", new[]{
            new ClusterRule(106,1.0), new ClusterRule(202,1.0), new ClusterRule(604,0.7), new ClusterRule(603,0.7) // 203->202, 605->604, 604->603
        }),
        new( 2,"D02",ClusterFamily.Leisure,"Активный + социальный", new[]{
            new ClusterRule(202,1.0), new ClusterRule(205,1.0), new ClusterRule(106,0.7), new ClusterRule(306,0.4) // 203->202, 204->205
        }),
        new( 3,"D03",ClusterFamily.Leisure,"Домашний спокойный", new[]{
            new ClusterRule(203,1.0), new ClusterRule(607,0.7), new ClusterRule(102,0.7), new ClusterRule(104,0.4) // 205->203, 603->607
        }),
        new( 4,"D04",ClusterFamily.Leisure,"Домашний интеллектуальный", new[]{
            new ClusterRule(104,1.0), new ClusterRule(203,1.0), new ClusterRule(702,0.7), new ClusterRule(401,0.4) // 205->203
        }),
        new( 5,"D05",ClusterFamily.Leisure,"Ивенты и впечатления", new[]{
            new ClusterRule(201,1.0), new ClusterRule(103,0.7), new ClusterRule(701,0.7), new ClusterRule(704,0.4)
        }),
        new( 6,"D06",ClusterFamily.Leisure,"Культурный досуг", new[]{
            new ClusterRule(701,1.0), new ClusterRule(104,0.7), new ClusterRule(201,0.7), new ClusterRule(704,0.4)
        }),
        new( 7,"D07",ClusterFamily.Leisure,"Путешествия — эмоции", new[]{
            new ClusterRule(101,1.0), new ClusterRule(206,1.0), new ClusterRule(201,0.4), new ClusterRule(703,0.4) // 202->206
        }),
        new( 8,"D08",ClusterFamily.Leisure,"Путешествия — исследование", new[]{
            new ClusterRule(206,1.0), new ClusterRule(606,0.7), new ClusterRule(702,0.7), new ClusterRule(101,0.4) // 202->206, 607->606
        }),
        new( 9,"D09",ClusterFamily.Leisure,"Социальный досуг", new[]{
            new ClusterRule(205,1.0), new ClusterRule(306,0.7), new ClusterRule(504,0.4), new ClusterRule(303,0.4) // 204->205
        }),
        new(10,"D10",ClusterFamily.Leisure,"Гейминг", new[]{
            new ClusterRule(105,1.0), new ClusterRule(203,0.7), new ClusterRule(702,0.4), new ClusterRule(306,0.4) // 205->203
        }),
        new(11,"D11",ClusterFamily.Leisure,"Гастро-лайфстайл", new[]{
            new ClusterRule(107,1.0), new ClusterRule(205,0.4), new ClusterRule(503,0.4), new ClusterRule(306,0.4) // 204->205
        }),
        new(12,"D12",ClusterFamily.Leisure,"Музыкальный", new[]{
            new ClusterRule(103,1.0), new ClusterRule(201,0.7), new ClusterRule(704,0.7), new ClusterRule(301,0.4)
        }),
        new(13,"D13",ClusterFamily.Leisure,"Смешанный актив", new[]{
            new ClusterRule(202,0.7), new ClusterRule(201,0.7), new ClusterRule(101,0.4), new ClusterRule(103,0.4) // 203->202
        }),
        new(14,"D14",ClusterFamily.Leisure,"Гибкий досуг", new[]{
            new ClusterRule(108,1.0), new ClusterRule(207,0.7), new ClusterRule(707,0.7), new ClusterRule(608,0.4) // 206->207
        }),

        // C01–C09 Communication
        new(15,"C01",ClusterFamily.Communication,"Глубокое 1-на-1", new[]{
            new ClusterRule(302,1.0), new ClusterRule(705,0.7), new ClusterRule(503,0.4), new ClusterRule(401,0.4)
        }),
        new(16,"C02",ClusterFamily.Communication,"Дружеское лёгкое", new[]{
            new ClusterRule(306,1.0), new ClusterRule(205,0.7), new ClusterRule(303,0.7), new ClusterRule(504,0.4) // 204->205
        }),
        new(17,"C03",ClusterFamily.Communication,"Лёгкий флирт", new[]{
            new ClusterRule(301,1.0), new ClusterRule(704,0.4), new ClusterRule(103,0.4), new ClusterRule(502,0.4)
        }),
        new(18,"C04",ClusterFamily.Communication,"Партнёрский настрой", new[]{
            new ClusterRule(304,1.0), new ClusterRule(502,0.7), new ClusterRule(404,0.4), new ClusterRule(302,0.4) // 405->404 (Family&Friends)
        }),
        new(19,"C05",ClusterFamily.Communication,"Онлайн-комфорт", new[]{
            new ClusterRule(501,1.0), new ClusterRule(302,0.4), new ClusterRule(306,0.4), new ClusterRule(303,0.4)
        }),
        new(20,"C06",ClusterFamily.Communication,"Сразу оффлайн", new[]{
            new ClusterRule(502,1.0), new ClusterRule(503,0.7), new ClusterRule(205,0.4), new ClusterRule(304,0.4) // 204->205
        }),
        new(21,"C07",ClusterFamily.Communication,"Через совместные занятия", new[]{
            new ClusterRule(503,1.0), new ClusterRule(303,0.7), new ClusterRule(205,0.4), new ClusterRule(202,0.4) // 204->205, 203->202
        }),
        new(22,"C08",ClusterFamily.Communication,"Групповая динамика", new[]{
            new ClusterRule(504,1.0), new ClusterRule(205,0.7), new ClusterRule(306,0.4), new ClusterRule(201,0.4) // 204->205
        }),
        new(23,"C09",ClusterFamily.Communication,"Гибкий формат общения", new[]{
            new ClusterRule(307,1.0), new ClusterRule(507,0.7), new ClusterRule(207,0.4), new ClusterRule(707,0.4) // 506->507, 206->207
        }),

        // T01–T08 Topics
        new(24,"T01",ClusterFamily.Topics,"Культура и искусство", new[]{
            new ClusterRule(701,1.0), new ClusterRule(104,0.7), new ClusterRule(201,0.4), new ClusterRule(704,0.4)
        }),
        new(25,"T02",ClusterFamily.Topics,"Наука и технологии", new[]{
            new ClusterRule(702,1.0), new ClusterRule(105,0.4), new ClusterRule(606,0.4), new ClusterRule(401,0.4) // 607->606
        }),
        new(26,"T03",ClusterFamily.Topics,"Психология и саморазвитие", new[]{
            new ClusterRule(705,1.0), new ClusterRule(401,0.7), new ClusterRule(302,0.4), new ClusterRule(606,0.4) // 607->606
        }),
        new(27,"T04",ClusterFamily.Topics,"Природа и животные", new[]{
            new ClusterRule(703,1.0), new ClusterRule(206,0.7), new ClusterRule(202,0.4), new ClusterRule(101,0.4) // 202->206, 203->202
        }),
        new(28,"T05",ClusterFamily.Topics,"Спорт и здоровье (темы)", new[]{
            new ClusterRule(603,1.0), new ClusterRule(106,0.7), new ClusterRule(202,0.4), new ClusterRule(604,0.4) // 604->603, 203->202, 605->604
        }),
        new(29,"T06",ClusterFamily.Topics,"Кино и музыка (темы)", new[]{
            new ClusterRule(704,1.0), new ClusterRule(102,0.7), new ClusterRule(103,0.7), new ClusterRule(201,0.4)
        }),
        new(30,"T07",ClusterFamily.Topics,"Гуманитарный микс", new[]{
            new ClusterRule(701,0.7), new ClusterRule(705,0.7), new ClusterRule(104,0.4), new ClusterRule(302,0.4)
        }),
        new(31,"T08",ClusterFamily.Topics,"Рациональный микс", new[]{
            new ClusterRule(702,0.7), new ClusterRule(603,0.4), new ClusterRule(606,0.4), new ClusterRule(601,0.4) // 604->603, 607->606, 602->601
        }),

        // V01–V09 Values
        new(32,"V01",ClusterFamily.Values,"Саморазвитие", new[]{
            new ClusterRule(401,1.0), new ClusterRule(606,0.7), new ClusterRule(705,0.4), new ClusterRule(702,0.4) // 607->606
        }),
        new(33,"V02",ClusterFamily.Values,"Семья и друзья", new[]{
            new ClusterRule(404,1.0), new ClusterRule(205,0.7), new ClusterRule(306,0.4), new ClusterRule(502,0.4) // 405->404, 204->205
        }),
        new(34,"V03",ClusterFamily.Values,"Творчество", new[]{
            new ClusterRule(405,1.0), new ClusterRule(701,0.4), new ClusterRule(103,0.4), new ClusterRule(201,0.4) // 404->405
        }),
        new(35,"V04",ClusterFamily.Values,"Помощь другим", new[]{
            new ClusterRule(403,1.0), new ClusterRule(705,0.4), new ClusterRule(404,0.4), new ClusterRule(306,0.4) // 405->404
        }),
        new(36,"V05",ClusterFamily.Values,"Успех и признание", new[]{
            new ClusterRule(402,1.0), new ClusterRule(601,0.4), new ClusterRule(401,0.4), new ClusterRule(304,0.4) // 602->601
        }),
        new(37,"V06",ClusterFamily.Values,"Баланс: рост+близкие", new[]{
            new ClusterRule(401,0.7), new ClusterRule(404,0.7), new ClusterRule(607,0.4), new ClusterRule(503,0.4) // 405->404, 603->607
        }),
        new(38,"V07",ClusterFamily.Values,"Самореализация: творчество+рост", new[]{
            new ClusterRule(405,0.7), new ClusterRule(401,0.7), new ClusterRule(606,0.4), new ClusterRule(701,0.4) // 404->405, 607->606
        }),
        new(39,"V08",ClusterFamily.Values,"Социальная значимость", new[]{
            new ClusterRule(403,0.7), new ClusterRule(402,0.4), new ClusterRule(401,0.4), new ClusterRule(302,0.4)
        }),
        new(40,"V09",ClusterFamily.Values,"Гибкие ценности", new[]{
            new ClusterRule(406,1.0), new ClusterRule(608,0.4), new ClusterRule(707,0.4), new ClusterRule(507,0.4) // 506->507
        }),

        // R01–R08 Rhythm
        new(41,"R01",ClusterFamily.Rhythm,"Жаворонок", new[]{
            new ClusterRule(604,1.0), new ClusterRule(601,0.4), new ClusterRule(202,0.4), new ClusterRule(603,0.4) // 605->604, 602->601, 203->202, 604->603
        }),
        new(42,"R02",ClusterFamily.Rhythm,"Ночной", new[]{
            new ClusterRule(605,1.0), new ClusterRule(602,0.4), new ClusterRule(203,0.4), new ClusterRule(105,0.4) // 606->605, 601->602, 205->203
        }),
        new(43,"R03",ClusterFamily.Rhythm,"Структурный планировщик", new[]{
            new ClusterRule(601,1.0), new ClusterRule(604,0.4), new ClusterRule(401,0.4), new ClusterRule(502,0.4) // 602->601, 605->604
        }),
        new(44,"R04",ClusterFamily.Rhythm,"Спонтанный", new[]{
            new ClusterRule(602,1.0), new ClusterRule(206,0.4), new ClusterRule(301,0.4), new ClusterRule(101,0.4) // 601->602, 202->206
        }),
        new(45,"R05",ClusterFamily.Rhythm,"Постоянное обучение", new[]{
            new ClusterRule(606,1.0), new ClusterRule(401,0.7), new ClusterRule(702,0.4), new ClusterRule(705,0.4) // 607->606
        }),
        new(46,"R06",ClusterFamily.Rhythm,"Восстановление и баланс", new[]{
            new ClusterRule(607,1.0), new ClusterRule(203,0.4), new ClusterRule(404,0.4), new ClusterRule(601,0.4) // 603->607, 205->203, 405->404, 602->601
        }),
        new(47,"R07",ClusterFamily.Rhythm,"Спорт-режим", new[]{
            new ClusterRule(603,1.0), new ClusterRule(106,0.4), new ClusterRule(202,0.4), new ClusterRule(604,0.4) // 604->603, 203->202, 605->604
        }),
        new(48,"R08",ClusterFamily.Rhythm,"Гибкий ритм", new[]{
            new ClusterRule(608,1.0), new ClusterRule(607,0.4), new ClusterRule(602,0.4), new ClusterRule(601,0.4) // 603->607, 601->602, 602->601 
        }),
    };

    public static IReadOnlyList<UserClusterScore> CalculateUserClusters(
   IEnumerable<int> selectedOptionIds,
   int topK = 5,
   double threshold = 0.35)
    {
        var selected = selectedOptionIds is HashSet<int> hs ? hs : selectedOptionIds.ToHashSet();

        var scored = new List<(ClusterDefinition def, double score)>(Clusters.Count);

        foreach (var cl in Clusters)
        {
            double matched = 0;
            double max = 0;

            foreach (var rule in cl.Rules)
            {
                max += rule.WeightInCluster;

                if (!selected.Contains(rule.OptionId)) continue;

                // matched учитывает OptionWeight, max — нет (стабильно и предсказуемо)
                var ow = OptionWeights.TryGetValue(rule.OptionId, out var w) ? w : 1.0;
                matched += rule.WeightInCluster * ow;
            }

            var raw = max <= 0 ? 0 : matched / max;
            var score = Math.Min(1.0, raw);

            if (score > 0) scored.Add((cl, score));
        }

        // Top-K с порогом
        var picked = scored
            .Where(x => x.score >= threshold)
            .OrderByDescending(x => x.score)
            .Take(topK)
            .ToList();

        // если выше порога мало — добираем до topK по убыванию
        if (picked.Count < topK)
        {
            picked = scored
                .OrderByDescending(x => x.score)
                .Take(topK)
                .ToList();
        }

        var primarySet = picked.Take(2).Select(x => x.def.Id).ToHashSet();

        return picked.Select(x => new UserClusterScore(
                x.def.Id,
                x.def.Code,
                x.def.Family,
                Math.Round(x.score, 4),
                primarySet.Contains(x.def.Id)
            ))
            .ToList();
    }
   
}
