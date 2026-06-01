using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Transactions;
using VkBotFramework;
using VkBotFramework.Models;
using VkNet.Enums;
using VkNet.Enums.SafetyEnums;
using VkNet.Model.Keyboard;
using VkNet.Model.RequestParams;

string accessToken = "vk1.a.tu38IAfwsavQPNL4fFCANA9fp0ndUwQjnWLPxRcth4cTA8lOgmHr9EOyH3iQGYG_zfJKUvE4F5PjxfLDmKhGJT4jrNMBiowP-hLcIHnun5Xc8wTF_VNIveEGctpv-9PUd64OEctaOHlXcMZqEF8g1JMlTFsLDTOyaT7bVT5qgM5K2LIbFm0lU6u7xI5TtEISx7Py9Mi_7baoXVXoamAcww";
string groupURL = "https://vk.com/club239162352";

VkBot bot = new VkBot(accessToken, groupURL);

ConcurrentDictionary<long, UserBudget> users = new ConcurrentDictionary<long, UserBudget>();

List<string> economyTips = new List<string>
{
    "Совет: Правило 50/30/20 — 50% на нужды, 30% на хотелки, 20% на сбережения.",
    "Совет: Откажись от ежедневного кофе на вынос — за месяц сэкономишь около 3-5 тысяч рублей.",
    "Совет: Никогда не ходи в магазин голодным — покупаешь лишнего на 15-20%.",
    "Совет: Веди учёт даже мелких трат. 100 рублей умножить на 30 дней = 3000 рублей в год.",
    "Совет: Давай себе 24 часа на раздумья перед покупкой дороже 1000 рублей.",
    "Совет: Сравнивай цену за единицу товара, а не общую стоимость упаковки.",
    "Совет: Автоматически переводи 10% дохода на сберегательный счёт в день зарплаты.",
    "Совет: Отпишись от маркетинговых рассылок — меньше соблазнов.",
    "Совет: Используй кэшбэк и бонусные программы, но только если планировал покупку.",
    "Совет: Инвестируй в себя — навыки повышают доход быстрее, чем урезание расходов."
};

Random random = new Random();

bot.OnMessageReceived += BotOnMessageReceived;

Console.WriteLine("VkBot (Бюджет-трекер) запущен. Ожидаю сообщений...");
bot.Start();

void BotOnMessageReceived(object? sender, MessageReceivedEventArgs e)
{
    var rawText = e.Message.Text?.Trim() ?? "";
    var peerId = e.Message.PeerId;

    if (string.IsNullOrEmpty(rawText) || peerId == null) return;

    var text = rawText;
    if (text.StartsWith("["))
    {
        var closeBracket = text.IndexOf(']');
        if (closeBracket >= 0)
        {
            text = text.Substring(closeBracket + 1).Trim();
        }
    }

    long userId = peerId.Value;

    if (!users.ContainsKey(userId))
        users[userId] = new UserBudget();

    var user = users[userId];
    var args = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    if (args.Length == 0) return;

    var command = args[0].ToLowerInvariant();

    string response = command switch
    {
        "помощь" or "help" or "команды" or "start" => GetHelp(),
        "доход" or "income" or "+" => AddIncome(user, args),
        "расход" or "expense" or "-" => AddExpense(user, args),
        "баланс" or "balance" => GetBalance(user),
        "история" or "history" => GetHistory(user, args),
        "статистика" or "stats" => GetStats(user),
        "совет" or "tip" or "советы" => GetRandomTip(),
        "сброс" or "reset" => ResetBudget(user),
        _ => "Неизвестная команда. Напиши \"помощь\" для списка команд."
    };


    try
    {
        bot.Api.Messages.Send(new MessagesSendParams
        {
            Message = response,
            PeerId = userId,
            RandomId = Environment.TickCount,
            Keyboard = GetMainKeyboard()
        });
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Ошибка отправки сообщения: {ex.Message}");
    }
}

MessageKeyboard GetMainKeyboard()
{
    var keyboard = new KeyboardBuilder(false);

    keyboard.AddButton("Доход", "add_income", KeyboardButtonColor.Positive);
    keyboard.AddButton("Расход", "add_expense", KeyboardButtonColor.Negative);
    keyboard.AddLine();
    keyboard.AddButton("Баланс", "balance", KeyboardButtonColor.Primary);
    keyboard.AddButton("История", "history", KeyboardButtonColor.Primary);
    keyboard.AddLine();
    keyboard.AddButton("Статистика", "stats", KeyboardButtonColor.Primary);
    keyboard.AddButton("Совет", "tip", KeyboardButtonColor.Default);
    keyboard.AddLine();
    keyboard.AddButton("Сброс", "reset", KeyboardButtonColor.Negative);
    keyboard.AddButton("Помощь", "help", KeyboardButtonColor.Default);

    return keyboard.Build();
}

string GetHelp() =>
@"Команды бюджет-трекера:

Доход: доход [сумма] [категория] [описание]
   Пример: доход 50000 Зарплата Август

Расход: расход [сумма] [категория] [описание]
   Пример: расход 1200 Продукты Пятёрочка

Баланс: баланс
История: история [N последних]
Статистика: статистика
Совет: совет
Сброс: сброс

Можно использовать короткие алиасы: +, -, +5000 Кафе";

string AddIncome(UserBudget user, string[] args)
{
    if (args.Length < 2 || !decimal.TryParse(args[1], out var amount) || amount <= 0)
        return "Укажи сумму дохода. Пример: доход 50000 Зарплата";

    var category = args.Length > 2 ? args[2] : "Без категории";
    var description = args.Length > 3 ? string.Join(" ", args.Skip(3)) : "-";

    user.Transactions.Add(new Transaction
    {
        Type = TransactionType.Income,
        Amount = amount,
        Category = category,
        Description = description,
        Date = DateTime.Now
    });

    return $"Доход +{amount:N2} рублей добавлен!\nКатегория: {category}\nОписание: {description}\nТекущий баланс: {user.Balance:N2} рублей";
}

string AddExpense(UserBudget user, string[] args)
{
    if (args.Length < 2 || !decimal.TryParse(args[1], out var amount) || amount <= 0)
        return "Укажи сумму расхода. Пример: расход 1200 Продукты";

    var category = args.Length > 2 ? args[2] : "Без категории";
    var description = args.Length > 3 ? string.Join(" ", args.Skip(3)) : "-";

    user.Transactions.Add(new Transaction
    {
        Type = TransactionType.Expense,
        Amount = amount,
        Category = category,
        Description = description,
        Date = DateTime.Now
    });

    string warning = user.Balance < 0 ? "\n\nВнимание: баланс ушёл в минус!" : "";
    return $"Расход -{amount:N2} рублей добавлен!\nКатегория: {category}\nОписание: {description}\nТекущий баланс: {user.Balance:N2} рублей{warning}";
}

string GetBalance(UserBudget user)
{
    var income = user.Transactions.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
    var expense = user.Transactions.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);

    return $"Текущий баланс: {user.Balance:N2} рублей\n\nДоходы: +{income:N2} рублей\nРасходы: -{expense:N2} рублей\nТранзакций: {user.Transactions.Count}";
}

string GetHistory(UserBudget user, string[] args)
{
    int count = 10;
    if (args.Length > 1 && int.TryParse(args[1], out var n) && n > 0)
        count = Math.Min(n, 50);

    var items = user.Transactions.OrderByDescending(t => t.Date).Take(count).ToList();
    if (!items.Any())
        return "История пуста. Добавь доход или расход.";

    var lines = items.Select(t =>
    {
        var sign = t.Type == TransactionType.Income ? "+" : "-";
        return $"{sign}{t.Amount:N2} рублей | {t.Category} | {t.Description}\n   Дата: {t.Date:dd.MM HH:mm}";
    });

    return $"Последние {items.Count} транзакций:\n\n" + string.Join("\n\n", lines);
}

string GetStats(UserBudget user)
{
    if (!user.Transactions.Any())
        return "Нет данных для статистики.";

    var expenses = user.Transactions.Where(t => t.Type == TransactionType.Expense);
    var grouped = expenses.GroupBy(t => t.Category)
                          .Select(g => new { Category = g.Key, Sum = g.Sum(t => t.Amount) })
                          .OrderByDescending(x => x.Sum)
                          .ToList();

    var totalExpenses = expenses.Sum(t => t.Amount);
    var lines = grouped.Select(g => $"- {g.Category}: {g.Sum:N2} рублей ({(g.Sum / totalExpenses * 100):F1}%)");

    return $"Статистика расходов\n\nВсего потрачено: {totalExpenses:N2} рублей\n\n" + string.Join("\n", lines);
}

string GetRandomTip()
{
    return economyTips[random.Next(economyTips.Count)];
}

string ResetBudget(UserBudget user)
{
    user.Transactions.Clear();
    return "Все данные сброшены. Баланс: 0 рублей";
}

enum TransactionType { Income, Expense }

class Transaction
{
    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime Date { get; set; }
}

class UserBudget
{
    public List<Transaction> Transactions { get; set; } = new List< Transaction > ();

    public decimal Balance =>
        Transactions.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount) -
        Transactions.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);
}