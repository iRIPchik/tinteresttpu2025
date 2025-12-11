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
        new OnboardingQuestion(1, "Какое направление досуга вам ближе?", new[]
        {
            new OnboardingOption(101, "Спорт и активный отдых"),
            new OnboardingOption(102, "Кино и сериалы"),
            new OnboardingOption(103, "Чтение и литература"),
            new OnboardingOption(104, "Путешествия"),
            new OnboardingOption(105, "Видеоигры и гейминг"),
            new OnboardingOption(106, "Кулинария, гастрономия"),
            new OnboardingOption(107, "Музыка и концерты"),
            new OnboardingOption(108, "Другое")
        }),
        new OnboardingQuestion(2, "Какую атмосферу общения вы предпочитаете?", new[]
        {
            new OnboardingOption(201, "Легкий флирт"),
            new OnboardingOption(202, "Дружеское общение"),
            new OnboardingOption(203, "Глубокие разговоры"),
            new OnboardingOption(204, "Обсуждение хобби"),
            new OnboardingOption(205, "Партнерские отношения"),
            new OnboardingOption(206, "Другое")
        }),
        new OnboardingQuestion(3, "Как предпочитаете проводить свободное время?", new[]
        {
            new OnboardingOption(301, "Активно (походы, велосипеды)"),
            new OnboardingOption(302, "Спокойно (дом, книги, кино)"),
            new OnboardingOption(303, "Путешествия и экскурсии"),
            new OnboardingOption(304, "Посещение мероприятий (концерты, театр, выставки)"),
            new OnboardingOption(305, "Встречи с друзьями"),
            new OnboardingOption(306, "Другое")
        }),
        new OnboardingQuestion(4, "Какие темы для разговора вам интересны?", new[]
        {
            new OnboardingOption(401, "Искусство и культура"),
            new OnboardingOption(402, "Наука и технологии"),
            new OnboardingOption(403, "Саморазвитие и психология"),
            new OnboardingOption(404, "Животные и природа"),
            new OnboardingOption(405, "Спорт и здоровье"),
            new OnboardingOption(406, "Кино и музыка"),
            new OnboardingOption(407, "Другое")
        }),
        new OnboardingQuestion(5, "Какой формат знакомства вам предпочтителен?", new[]
        {
            new OnboardingOption(501, "Онлайн-общение"),
            new OnboardingOption(502, "Встречи вживую"),
            new OnboardingOption(503, "Совместные занятия"),
            new OnboardingOption(504, "Групповые мероприятия"),
            new OnboardingOption(505, "Другое")
        }),
        new OnboardingQuestion(6, "Что для вас главное в жизни?", new[]
        {
            new OnboardingOption(601, "Помощь другим"),
            new OnboardingOption(602, "Саморазвитие и новые знания"),
            new OnboardingOption(603, "Творчество"),
            new OnboardingOption(604, "Семья и друзья"),
            new OnboardingOption(605, "Успех и признание"),
            new OnboardingOption(606, "Другое")
        }),
        new OnboardingQuestion(7, "Какие из этих привычек вам ближе", new[]
        {
            new OnboardingOption(701, "Ранний подъем"),
            new OnboardingOption(702, "Ночная активность"),
            new OnboardingOption(703, "Четкое планирование всего"),
            new OnboardingOption(704, "Импровизация и спонтанные решения"),
            new OnboardingOption(705, "Постоянное изучение нового"),
            new OnboardingOption(706, "Сознательное время для отдыха и \"перезагрузки\""),
            new OnboardingOption(707, "Спорт и ЗОЖ"),
            new OnboardingOption(708, "Другое")
        })
    };

    //Вес каждого вопроса при расчете матчинга (сумма = 7.7).
    public static readonly Dictionary<int, double> QuestionWeights = new()
    {
        [1] = 1.0,  // досуг
        [2] = 1.2,  // атмосфера общения
        [3] = 1.0,  // свободное время
        [4] = 1.1,  // темы разговора
        [5] = 1.3,  // формат знакомства 
        [6] = 1.4,  // главное в жизни 
        [7] = 0.7   // привычки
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
}
