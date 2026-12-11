using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

record Parcel(string TrackingNumber, string Carrier, string City, string Status, double WeightKg, int DaysInTransit);

record Order(string OrderId, string Customer, string TrackingNumber);

// Замовлення разом зі статусом і містом його посилки
record OrderInfo(string OrderId, string Customer, string TrackingNumber, string Status, string City);

class Program
{
    const string InTransit = "В дорозі";
    const string AtBranch = "У відділенні";
    const string Received = "Отримано";
    const string ReportFile = "report.json";

    static List<Parcel> _parcels = new();

    static readonly List<Order> _orders = new()
    {
        new("A-101", "Олена Коваль", "SP-1001"),
        new("A-102", "Іван Мельник", "SP-1004"),
        new("A-103", "Марія Бондар", "ED-2002"),
        new("A-104", "Олена Коваль", "ED-2005"),
        new("A-105", "Петро Шевчук", "P24-3001"),
        new("A-106", "Анна Ткачук", "P24-3004"),
        new("A-107", "Іван Мельник", "SP-9999"),  // такого номера немає в жодній службі
        new("A-108", "Марія Бондар", "SP-1007"),
        new("A-109", "Олена Коваль", "ED-0000"),  // такого номера немає в жодній службі
        new("A-110", "Петро Шевчук", "ED-2007"),
        new("A-111", "Анна Ткачук", "P24-3006"),
    };

    static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (OperatingSystem.IsWindows())
        {
            Console.InputEncoding = Encoding.Unicode;
        }

        bool isRunning = true;

        while (isRunning)
        {
            Console.WriteLine("\n=== Відстеження посилок ===");
            Console.WriteLine("0. Вихід");
            Console.WriteLine("1. Завантажити дані (одночасно)");
            Console.WriteLine("2. Завантажити дані (послідовно)");
            Console.WriteLine("3. Статистика за службами");
            Console.WriteLine("4. Середній термін доставки");
            Console.WriteLine("5. Затримані посилки");
            Console.WriteLine("6. Замовлення клієнта");
            Console.WriteLine("7. Зберегти звіт у файл");

            int choice = ReadInt("Ваш вибір: ", 0, 7);

            isRunning = choice switch
            {
                1 => await HandleLoadAsync(parallel: true),
                2 => await HandleLoadAsync(parallel: false),
                3 => HandleCarrierStats(),
                4 => HandleDeliveryTime(),
                5 => HandleDelayed(),
                6 => HandleCustomerOrders(),
                7 => await HandleSaveReportAsync(),
                0 => false,
                _ => true
            };
        }

        Console.WriteLine("Роботу завершено.");
    }

    // Асинхронні джерела даних (імітація звернення до серверів служб доставки)

    static async Task<List<Parcel>> LoadSwiftPostAsync()
    {
        await Task.Delay(2000);
        const string carrier = "ШвидкоПошта";

        return new List<Parcel>
        {
            new("SP-1001", carrier, "Вінниця", Received, 1.2, 2),
            new("SP-1002", carrier, "Київ", InTransit, 3.5, 6),
            new("SP-1003", carrier, "Львів", AtBranch, 0.8, 3),
            new("SP-1004", carrier, "Одеса", InTransit, 5.0, 4),
            new("SP-1005", carrier, "Харків", Received, 2.3, 4),
            new("SP-1006", carrier, "Дніпро", InTransit, 1.7, 1),
            new("SP-1007", carrier, "Вінниця", AtBranch, 4.1, 5),
            new("SP-1008", carrier, "Житомир", Received, 0.5, 3),
            new("SP-1009", carrier, "Київ", InTransit, 7.4, 8),
        };
    }

    static async Task<List<Parcel>> LoadExpressAsync()
    {
        await Task.Delay(1500);
        const string carrier = "ЕкспресДоставка";

        return new List<Parcel>
        {
            new("ED-2001", carrier, "Київ", Received, 2.0, 1),
            new("ED-2002", carrier, "Хмельницький", InTransit, 1.4, 5),
            new("ED-2003", carrier, "Вінниця", Received, 6.2, 2),
            new("ED-2004", carrier, "Чернівці", AtBranch, 0.9, 2),
            new("ED-2005", carrier, "Львів", Received, 3.3, 2),
            new("ED-2006", carrier, "Одеса", InTransit, 2.8, 7),
            new("ED-2007", carrier, "Полтава", AtBranch, 1.1, 3),
            new("ED-2008", carrier, "Київ", InTransit, 0.6, 2),
        };
    }

    static async Task<List<Parcel>> LoadParcel24Async()
    {
        await Task.Delay(1000);
        const string carrier = "Посилка24";

        return new List<Parcel>
        {
            new("P24-3001", carrier, "Вінниця", InTransit, 2.5, 9),
            new("P24-3002", carrier, "Суми", Received, 1.0, 5),
            new("P24-3003", carrier, "Черкаси", Received, 4.6, 6),
            new("P24-3004", carrier, "Рівне", AtBranch, 0.4, 4),
            new("P24-3005", carrier, "Київ", InTransit, 8.2, 6),
            new("P24-3006", carrier, "Тернопіль", Received, 1.9, 4),
            new("P24-3007", carrier, "Луцьк", InTransit, 3.0, 3),
            new("P24-3008", carrier, "Ужгород", AtBranch, 2.2, 7),
        };
    }

    // Методи пунктів меню

    static async Task<bool> HandleLoadAsync(bool parallel)
    {
        Console.WriteLine("Завантаження...");
        var sw = Stopwatch.StartNew();
        List<Parcel>[] parts;

        if (parallel)
        {
            parts = await Task.WhenAll(LoadSwiftPostAsync(), LoadExpressAsync(), LoadParcel24Async());
        }
        else
        {
            parts = new[] { await LoadSwiftPostAsync(), await LoadExpressAsync(), await LoadParcel24Async() };
        }

        sw.Stop();
        _parcels = parts.SelectMany(p => p).ToList();

        string mode = parallel ? "Одночасно" : "Послідовно";
        Console.WriteLine($"{mode}: завантажено {_parcels.Count} посилок за {sw.ElapsedMilliseconds} мс.");
        return true;
    }

    static bool HandleCarrierStats()
    {
        if (!HasData())
        {
            return true;
        }

        var stats = _parcels
            .GroupBy(p => p.Carrier)
            .Select(g => new
            {
                Carrier = g.Key,
                InTransitCount = g.Count(p => p.Status == InTransit),
                AtBranchCount = g.Count(p => p.Status == AtBranch),
                ReceivedCount = g.Count(p => p.Status == Received),
                TotalWeight = g.Sum(p => p.WeightKg)
            })
            .OrderBy(s => s.Carrier);

        foreach (var s in stats)
        {
            Console.WriteLine($"\n{s.Carrier}:");
            Console.WriteLine($"  {InTransit}: {s.InTransitCount}");
            Console.WriteLine($"  {AtBranch}: {s.AtBranchCount}");
            Console.WriteLine($"  {Received}: {s.ReceivedCount}");
            Console.WriteLine($"  Сумарна вага: {s.TotalWeight:0.0} кг");
        }

        return true;
    }

    static bool HandleDeliveryTime()
    {
        if (!HasData())
        {
            return true;
        }

        var times = _parcels
            .Where(p => p.Status == Received)
            .GroupBy(p => p.Carrier)
            .Select(g => new { Carrier = g.Key, Count = g.Count(), AverageDays = g.Average(p => p.DaysInTransit) })
            .OrderBy(t => t.AverageDays)
            .ThenBy(t => t.Carrier)
            .ToList();

        if (!times.Any())
        {
            Console.WriteLine("Отриманих посилок немає.");
            return true;
        }

        Console.WriteLine("\nСередній термін доставки (від найшвидшої служби):");
        foreach (var t in times)
        {
            Console.WriteLine($"{t.Carrier}: {t.AverageDays:0.00} дн. (отриманих посилок: {t.Count})");
        }

        return true;
    }

    static bool HandleDelayed()
    {
        if (!HasData())
        {
            return true;
        }

        int days = ReadInt("Кількість днів N: ", 1);

        // Query-синтаксис
        var delayed =
            (from p in _parcels
             where p.Status == InTransit && p.DaysInTransit > days
             orderby p.DaysInTransit descending, p.Carrier
             select new { p.TrackingNumber, p.Carrier, p.City, p.DaysInTransit })
            .ToList();

        if (!delayed.Any())
        {
            Console.WriteLine("Затриманих посилок немає.");
            return true;
        }

        foreach (var p in delayed)
        {
            Console.WriteLine($"{p.TrackingNumber} | {p.Carrier} | {p.City} | днів у дорозі: {p.DaysInTransit}");
        }

        return true;
    }

    static bool HandleCustomerOrders()
    {
        if (!HasData())
        {
            return true;
        }

        string name = ReadNonEmpty("Ім'я та прізвище клієнта: ");
        bool IsCustomer(Order o) => o.Customer.Equals(name, StringComparison.OrdinalIgnoreCase);

        if (!_orders.Any(IsCustomer))
        {
            Console.WriteLine("Замовлень не знайдено.");
            return true;
        }

        foreach (OrderInfo o in GetOrderInfos(_orders.Where(IsCustomer)))
        {
            Console.WriteLine($"{o.OrderId} | {o.TrackingNumber} | {o.Status} | {o.City}");
        }

        return true;
    }

    static async Task<bool> HandleSaveReportAsync()
    {
        if (!HasData())
        {
            return true;
        }

        List<OrderInfo> report = GetOrderInfos(_orders);
        string json = JsonSerializer.Serialize(report, _jsonOptions);

        try
        {
            await File.WriteAllTextAsync(ReportFile, json);
            Console.WriteLine($"Звіт збережено у файл {Path.GetFullPath(ReportFile)}");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"Не вдалося зберегти звіт: {ex.Message}");
        }

        return true;
    }

    // Допоміжні методи

    // GroupJoin зберігає й ті замовлення, для яких посилку не знайдено
    static List<OrderInfo> GetOrderInfos(IEnumerable<Order> orders) =>
        orders
            .GroupJoin(
                _parcels,
                o => o.TrackingNumber,
                p => p.TrackingNumber,
                (o, found) =>
                {
                    Parcel? parcel = found.FirstOrDefault();
                    return new OrderInfo(
                        o.OrderId,
                        o.Customer,
                        o.TrackingNumber,
                        parcel?.Status ?? "статус невідомий",
                        parcel?.City ?? "місто невідоме");
                })
            .OrderBy(i => i.OrderId)
            .ToList();

    static bool HasData()
    {
        if (_parcels.Any())
        {
            return true;
        }

        Console.WriteLine("Немає даних. Спочатку завантажте їх (пункт 1 або 2).");
        return false;
    }

    static int ReadInt(string prompt, int min, int max = int.MaxValue)
    {
        while (true)
        {
            Console.Write(prompt);

            if (int.TryParse(Console.ReadLine(), out int value) && value >= min && value <= max)
            {
                return value;
            }

            Console.WriteLine(max == int.MaxValue
                ? $"Некоректне значення. Введіть ціле число, не менше {min}."
                : $"Некоректне значення. Введіть ціле число від {min} до {max}.");
        }
    }

    static string ReadNonEmpty(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            Console.WriteLine("Значення не може бути порожнім.");
        }
    }
}
