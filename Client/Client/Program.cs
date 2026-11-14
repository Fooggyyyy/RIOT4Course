using Client;

var serverUrl = args.FirstOrDefault()
    ?? Environment.GetEnvironmentVariable("DELIVERY_SERVER_URL")
    ?? "http://localhost:5088";

var clientId = Environment.GetEnvironmentVariable("DELIVERY_CLIENT_ID");
if (string.IsNullOrWhiteSpace(clientId))
{
    Console.Write("Номер клиента: ");
    clientId = Console.ReadLine();
}

if (string.IsNullOrWhiteSpace(clientId))
    clientId = "Unknown";

using var httpClient = new HttpClient
{
    BaseAddress = new Uri(serverUrl),
    Timeout = TimeSpan.FromSeconds(30)
};

httpClient.DefaultRequestHeaders.Add("X-Client-Id", clientId);

var client = new DeliveryApiClient(httpClient);
var clockOffset = TimeSpan.FromSeconds(0);

Console.WriteLine("Система управления доставками");
Console.WriteLine($"Подключение: {serverUrl}");
Console.WriteLine($"Клиент: {clientId}");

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
        case "7": ShowLocalTime(clockOffset); break;
        case "8": await SynchronizeTime(client, clockOffset); break;
        case "9": await ShowPubSubStatus(client); break;
        case "10": await ShowPubSubJournal(client); break;
        case "11": await ShowPubSubAnalytics(client); break;
        case "12": await ToggleSubscriber(client); break;
        case "13": await ToggleBroker(client); break;
        case "14": await RetryBroker(client); break;
        case "15": await ShowConsensusStatus(client); break;
        case "16": await ShowConsensusJournal(client); break;
        case "17": await ToggleConsensusNode(client); break;
        case "18": await ProbeConsensusHeartbeat(client); break;
        case "19": await ProposeConsensusValue(client); break;
        case "20": await RunConsensusElection(client); break;
        case "0": return;
        default: WriteError("Такого пункта нет. Введите число от 0 до 20."); break;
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
    WriteOperationResult(result, $"Доставка для заказа №{order.Id} создана. Событие DeliveryCreated опубликовано.");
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

static void ShowLocalTime(TimeSpan clockOffset)
{
    Console.WriteLine($"Local time: {DateTime.UtcNow + clockOffset:O}");
    Console.WriteLine($"Clock offset: {clockOffset.TotalSeconds:+0.###;-0.###;0} seconds");
}

static async Task SynchronizeTime(DeliveryApiClient client, TimeSpan clockOffset)
{
    var result = await client.SynchronizeTime(clockOffset);
    if (!result.Success)
    {
        WriteError(result.Message);
        return;
    }

    Console.WriteLine($"LocalTime: {result.LocalTimeAtRequest:O}");
    Console.WriteLine($"ServerTime: {result.ServerTime:O}");
    Console.WriteLine($"Request/response RTT: {result.Rtt.TotalMilliseconds:F1} ms");
    Console.WriteLine($"Estimated network delay: {result.EstimatedNetworkDelay.TotalMilliseconds:F1} ms");
    Console.WriteLine($"Calculated offset: {result.CalculatedOffset.TotalMilliseconds:+0.0;-0.0;0} ms");
    Console.WriteLine($"CorrectedTime: {result.CorrectedTime:O}");
}

static async Task ShowPubSubStatus(DeliveryApiClient client)
{
    var response = await client.GetPubSubStatus();
    if (!TryGetData(response, out var status)) return;

    Console.WriteLine("Brokers:");
    foreach (var broker in status.Brokers)
    {
        Console.WriteLine(
            $"  {broker.Name}: {(broker.Available ? "AVAILABLE" : "UNAVAILABLE")}, " +
            $"queue={broker.QueuedEventCount}");
        if (broker.Subscriptions is null) continue;
        foreach (var pair in broker.Subscriptions)
            Console.WriteLine($"    {pair.Key}: {string.Join(", ", pair.Value)}");
    }

    Console.WriteLine("Subscribers:");
    foreach (var subscriber in status.Subscribers)
    {
        Console.WriteLine(
            $"  {subscriber.Name}: {(subscriber.Available ? "AVAILABLE" : "UNAVAILABLE")}, " +
            $"delay={subscriber.ProcessingDelayMilliseconds:F0} ms, " +
            $"events=[{string.Join(", ", subscriber.Subscriptions)}]");
    }
}

static async Task ShowPubSubJournal(DeliveryApiClient client)
{
    var response = await client.GetPubSubJournal();
    if (!TryGetData(response, out var entries)) return;

    if (entries.Count == 0)
    {
        Console.WriteLine("Журнал Pub/Sub пуст.");
        return;
    }

    foreach (var entry in entries.TakeLast(40))
    {
        var error = string.IsNullOrWhiteSpace(entry.Error) ? string.Empty : $" | {entry.Error}";
        Console.WriteLine(
            $"[{entry.Timestamp:HH:mm:ss.fff}] Client {entry.ClientId} | {entry.EventType} | " +
            $"{entry.Component} → {entry.Action} → {entry.Result}{error}");
    }
}

static async Task ShowPubSubAnalytics(DeliveryApiClient client)
{
    var response = await client.GetPubSubAnalytics();
    if (!TryGetData(response, out var analytics)) return;

    Console.WriteLine($"Всего событий в AnalyticsService: {analytics.TotalEvents}");
    foreach (var pair in analytics.CountsByType.OrderBy(x => x.Key))
        Console.WriteLine($"  {pair.Key}: {pair.Value}");
}

static async Task ToggleSubscriber(DeliveryApiClient client)
{
    var statusResponse = await client.GetPubSubStatus();
    if (!TryGetData(statusResponse, out var status)) return;

    var subscribers = status.Subscribers.ToList();
    var selected = Select(
        "Какой Subscriber переключить?",
        subscribers,
        x => $"{x.Name} ({(x.Available ? "AVAILABLE" : "UNAVAILABLE")})");
    if (selected is null) return;

    var makeAvailable = !selected.Available;
    var result = await client.SetSubscriberAvailability(selected.Name, makeAvailable);
    WriteOperationResult(
        result,
        $"Subscriber {selected.Name} → {(makeAvailable ? "AVAILABLE" : "UNAVAILABLE")}");
}

static async Task ToggleBroker(DeliveryApiClient client)
{
    var statusResponse = await client.GetPubSubStatus();
    if (!TryGetData(statusResponse, out var status)) return;

    var brokers = status.Brokers.ToList();
    var selected = Select(
        "Какой Broker переключить?",
        brokers,
        x => $"{x.Name} ({(x.Available ? "AVAILABLE" : "UNAVAILABLE")})");
    if (selected is null) return;

    var makeAvailable = !selected.Available;
    var result = await client.SetBrokerAvailability(selected.Name, makeAvailable);
    WriteOperationResult(
        result,
        $"Broker {selected.Name} → {(makeAvailable ? "AVAILABLE" : "UNAVAILABLE")}");
}

static async Task RetryBroker(DeliveryApiClient client)
{
    var statusResponse = await client.GetPubSubStatus();
    if (!TryGetData(statusResponse, out var status)) return;

    var brokers = status.Brokers.ToList();
    var selected = Select(
        "Для какого Broker повторить доставку из очереди?",
        brokers,
        x => $"{x.Name} (queue={x.QueuedEventCount})");
    if (selected is null) return;

    var result = await client.RetryBrokerQueue(selected.Name);
    WriteOperationResult(result, $"Повторная доставка для {selected.Name} запущена.");
}

static async Task ShowConsensusStatus(DeliveryApiClient client)
{
    var response = await client.GetConsensusStatus();
    if (!TryGetData(response, out var status)) return;

    Console.WriteLine($"Leader: {(status.LeaderId?.ToString() ?? "none")}");
    Console.WriteLine($"Majority: {status.Majority}");
    Console.WriteLine($"Committed DeliveryStatus: {status.CommittedValue ?? "-"}");
    foreach (var node in status.Nodes.OrderBy(x => x.Id))
    {
        Console.WriteLine(
            $"  Node {node.Id}: {node.Status}, Role={node.Role}, KnownLeader={node.KnownLeaderId?.ToString() ?? "-"}");
    }
}

static async Task ShowConsensusJournal(DeliveryApiClient client)
{
    var response = await client.GetConsensusJournal();
    if (!TryGetData(response, out var entries)) return;

    if (entries.Count == 0)
    {
        Console.WriteLine("Журнал консенсуса пуст.");
        return;
    }

    foreach (var entry in entries.TakeLast(50))
        Console.WriteLine($"[{entry.Timestamp:HH:mm:ss.fff}] {entry.Message}");
}

static async Task ToggleConsensusNode(DeliveryApiClient client)
{
    var statusResponse = await client.GetConsensusStatus();
    if (!TryGetData(statusResponse, out var status)) return;

    var nodes = status.Nodes.OrderBy(x => x.Id).ToList();
    var selected = Select(
        "Какой узел переключить?",
        nodes,
        x => $"Node {x.Id} ({x.Status}, {x.Role})");
    if (selected is null) return;

    var makeAvailable = !string.Equals(selected.Status, "AVAILABLE", StringComparison.OrdinalIgnoreCase);
    var result = await client.SetNodeAvailability(selected.Id, makeAvailable);
    if (!TryGetData(result, out var updated)) return;

    WriteSuccess(
        $"Node {selected.Id} → {(makeAvailable ? "AVAILABLE" : "FAILED")}. " +
        $"Leader={(updated.LeaderId?.ToString() ?? "none")}");
}

static async Task ProbeConsensusHeartbeat(DeliveryApiClient client)
{
    var statusResponse = await client.GetConsensusStatus();
    if (!TryGetData(statusResponse, out var status)) return;

    var available = status.Nodes
        .Where(x => string.Equals(x.Status, "AVAILABLE", StringComparison.OrdinalIgnoreCase))
        .OrderBy(x => x.Id)
        .ToList();
    var from = Select("От какого узла отправить HEARTBEAT лидеру?", available, x => $"Node {x.Id}");
    if (from is null) return;

    var result = await client.ProbeHeartbeat(from.Id);
    if (!TryGetData(result, out var probe)) return;

    if (probe.LeaderAlive)
        WriteSuccess(probe.Message);
    else
        WriteError(probe.Message);
}

static async Task ProposeConsensusValue(DeliveryApiClient client)
{
    var values = new[] { "Created", "CourierAssigned", "InProgress", "Completed", "Cancelled" };
    var value = Select("Какой DeliveryStatus предложить как согласованное значение?", values, x => x);
    if (value is null) return;

    var result = await client.ProposeDeliveryStatus(value);
    if (!TryGetData(result, out var propose)) return;

    Console.WriteLine($"YES={propose.YesVotes}, NO={propose.NoVotes}, NO RESPONSE={propose.NoResponse}, Majority={propose.Majority}");
    if (propose.Achieved)
        WriteSuccess(propose.Message);
    else
        WriteError(propose.Message);
}

static async Task RunConsensusElection(DeliveryApiClient client)
{
    var result = await client.RunElection();
    if (!TryGetData(result, out var election)) return;

    if (election.Success)
        WriteSuccess(election.Message);
    else
        WriteError(election.Message);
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
        7. Показать локальное время
        8. Синхронизировать время с сервером
        9. Статус Pub/Sub (brokers/subscribers)
        10. Журнал публикации и доставки
        11. Аналитика событий
        12. Включить/отключить Subscriber
        13. Включить/отключить Broker
        14. Повторить доставку из очереди Broker
        15. Статус кластера (лидер/узлы)
        16. Журнал выбора лидера и консенсуса
        17. Включить/отключить узел кластера
        18. Heartbeat проверка лидера
        19. Предложить DeliveryStatus (голосование)
        20. Запустить выборы лидера
        0. Выйти
        ──────────────────────────────────
        """);
}
