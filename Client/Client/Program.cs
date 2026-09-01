using Client;

var serverUrl = args.FirstOrDefault()
    ?? Environment.GetEnvironmentVariable("DELIVERY_SERVER_URL")
    ?? "http://localhost:5088";

using var httpClient = new HttpClient
{
    BaseAddress = new Uri(serverUrl),
    Timeout = TimeSpan.FromSeconds(10)
};
var client = new DeliveryApiClient(httpClient);

Console.WriteLine("Система управления доставками");
Console.WriteLine($"Подключение: {serverUrl}");

while (true)
{
    PrintMenu();
    Console.Write("Ваш выбор: ");
    var choice = Console.ReadLine();
    Console.WriteLine();

    switch (choice)
    {
        case "1": await CreateDelivery(client); break;
        case "2": await AssignCourier(client); break;
        case "3": await ChangeStatus(client, 1, 2, "начата"); break;
        case "4": await ChangeStatus(client, 2, 3, "завершена"); break;
        case "5": await CancelDelivery(client); break;
        case "6": await ShowDeliveries(client); break;
        case "0": return;
        default: WriteError("Такого пункта нет. Введите число от 0 до 6."); break;
    }
}

static async Task CreateDelivery(DeliveryApiClient client)
{
    var response = await client.GetReferenceData();
    if (!TryGetData(response, out var data)) return;

    var orders = data.Orders.ToList();
    var order = Select("Для какого заказа создать доставку?", orders,
        x => $"Заказ №{x.Id} — клиент {x.CustomerName}");
    if (order is null) return;

    var result = await client.Send(DeliveryOperation.CreateDelivery, order.Id);
    WriteOperationResult(result, $"Доставка для заказа №{order.Id} создана.");
}

static async Task AssignCourier(DeliveryApiClient client)
{
    var delivery = await SelectDelivery(client, x => x.Status == 0,
        "Для какой доставки назначить курьера?");
    if (delivery is null) return;

    var response = await client.GetReferenceData();
    if (!TryGetData(response, out var data)) return;

    var couriers = data.CourierIds.ToList();
    var courierId = Select("Выберите курьера:", couriers, x => $"Курьер №{x}");
    if (courierId == 0) return;

    var result = await client.Send(DeliveryOperation.AssignCourier, delivery.Id, courierId);
    WriteOperationResult(result, $"Курьер №{courierId} назначен на доставку №{delivery.Id}.");
}

static async Task ChangeStatus(
    DeliveryApiClient client,
    int currentStatus,
    int nextStatus,
    string completedAction)
{
    var title = nextStatus == 2 ? "Какую доставку начать?" : "Какую доставку завершить?";
    var delivery = await SelectDelivery(client, x => x.Status == currentStatus, title);
    if (delivery is null) return;

    var result = await client.Send(DeliveryOperation.UpdateDeliveryStatus, delivery.Id, nextStatus);
    WriteOperationResult(result, $"Доставка №{delivery.Id} {completedAction}.");
}

static async Task CancelDelivery(DeliveryApiClient client)
{
    var delivery = await SelectDelivery(client, x => x.Status is not (3 or 4),
        "Какую доставку отменить?");
    if (delivery is null) return;

    Console.Write($"Отменить доставку №{delivery.Id}? (д/н): ");
    if (!string.Equals(Console.ReadLine(), "д", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("Отмена операции.");
        return;
    }

    var result = await client.Send(DeliveryOperation.CancelDelivery, delivery.Id);
    WriteOperationResult(result, $"Доставка №{delivery.Id} отменена.");
}

static async Task ShowDeliveries(DeliveryApiClient client)
{
    var response = await client.GetDeliveries();
    if (!TryGetData(response, out var deliveries)) return;

    if (deliveries.Count == 0)
    {
        Console.WriteLine("Доставок пока нет.");
        return;
    }

    Console.WriteLine("Текущие доставки:");
    foreach (var delivery in deliveries)
    {
        var courier = delivery.CourierId is null ? "не назначен" : $"№{delivery.CourierId}";
        Console.WriteLine(
            $"  Доставка №{delivery.Id} | заказ №{delivery.OrderId} | " +
            $"курьер {courier} | {StatusName(delivery.Status)}");
    }
}

static async Task<DeliveryItem?> SelectDelivery(
    DeliveryApiClient client,
    Func<DeliveryItem, bool> predicate,
    string title)
{
    var response = await client.GetDeliveries();
    if (!TryGetData(response, out var data)) return null;

    var deliveries = data.Where(predicate).ToList();
    return Select(title, deliveries,
        x => $"Доставка №{x.Id} — заказ №{x.OrderId}, {StatusName(x.Status)}");
}

static T? Select<T>(string title, IReadOnlyList<T> items, Func<T, string> description)
{
    if (items.Count == 0)
    {
        WriteError("Сейчас нет подходящих вариантов для этой операции.");
        return default;
    }

    Console.WriteLine(title);
    for (var i = 0; i < items.Count; i++)
        Console.WriteLine($"  {i + 1}. {description(items[i])}");
    Console.Write("Номер из списка (0 — назад): ");

    if (!int.TryParse(Console.ReadLine(), out var choice) || choice < 0 || choice > items.Count)
    {
        WriteError("Введите номер, который есть в списке.");
        return default;
    }

    return choice == 0 ? default : items[choice - 1];
}

static bool TryGetData<T>(ClientDataResult<T> response, out T data)
{
    if (response.Success && response.Data is not null)
    {
        data = response.Data;
        return true;
    }

    WriteError(response.Message);
    data = default!;
    return false;
}

static string StatusName(int status) => status switch
{
    0 => "ожидает назначения курьера",
    1 => "готова к отправке",
    2 => "в пути",
    3 => "завершена",
    4 => "отменена",
    _ => "неизвестный статус"
};

static void WriteOperationResult(ClientResult result, string successMessage)
{
    if (result.Success)
        WriteSuccess(successMessage);
    else
        WriteError(result.Message);
}

static void WriteSuccess(string message)
{
    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine(message);
    Console.ResetColor();
}

static void WriteError(string message)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine(message);
    Console.ResetColor();
}

static void PrintMenu()
{
    Console.WriteLine("""

        ──────────────────────────────────
        Что вы хотите сделать?

        1. Создать доставку для заказа
        2. Назначить курьера
        3. Начать доставку
        4. Завершить доставку
        5. Отменить доставку
        6. Посмотреть все доставки
        0. Выйти
        ──────────────────────────────────
        """);
}
