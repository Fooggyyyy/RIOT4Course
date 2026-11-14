using System.Net.Http.Json;

namespace Client;

public static class RequestBuilder
{
    public static HttpRequestMessage Build(
        DeliveryOperation operation,
        int firstId = 0,
        int secondId = 0)
    {
        return operation switch
        {
            DeliveryOperation.GetReferenceData =>
                new HttpRequestMessage(HttpMethod.Get, "api/deliveries/reference-data"),
            DeliveryOperation.GetDeliveries =>
                new HttpRequestMessage(HttpMethod.Get, "api/deliveries"),
            DeliveryOperation.CreateDelivery =>
                WithJson(HttpMethod.Post, "api/deliveries", new { orderId = Positive(firstId) }),
            DeliveryOperation.AssignCourier =>
                WithJson(HttpMethod.Put, $"api/deliveries/{Positive(firstId)}/courier",
                    new { courierId = Positive(secondId) }),
            DeliveryOperation.UpdateDeliveryStatus =>
                WithJson(HttpMethod.Put, $"api/deliveries/{Positive(firstId)}/status",
                    new { status = ValidStatus(secondId) }),
            DeliveryOperation.CancelDelivery =>
                new HttpRequestMessage(HttpMethod.Delete, $"api/deliveries/{Positive(firstId)}"),
            DeliveryOperation.GetServerTime =>
                new HttpRequestMessage(HttpMethod.Get, "api/time"),
            DeliveryOperation.GetPubSubStatus =>
                new HttpRequestMessage(HttpMethod.Get, "api/pubsub/status"),
            DeliveryOperation.GetPubSubJournal =>
                new HttpRequestMessage(HttpMethod.Get, "api/pubsub/journal"),
            DeliveryOperation.GetPubSubAnalytics =>
                new HttpRequestMessage(HttpMethod.Get, "api/pubsub/analytics"),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), "Неизвестная операция.")
        };
    }

    public static HttpRequestMessage BuildAvailability(
        DeliveryOperation operation,
        string name,
        bool available)
    {
        var path = operation switch
        {
            DeliveryOperation.SetBrokerAvailability => $"api/pubsub/brokers/{Encode(name)}/availability",
            DeliveryOperation.SetSubscriberAvailability => $"api/pubsub/subscribers/{Encode(name)}/availability",
            _ => throw new ArgumentOutOfRangeException(nameof(operation), "Операция не поддерживает availability.")
        };

        return WithJson(HttpMethod.Put, path, new { available });
    }

    private static string Encode(string value) => Uri.EscapeDataString(value);

    private static HttpRequestMessage WithJson(HttpMethod method, string uri, object body) => new(method, uri) { Content = JsonContent.Create(body) };

    private static int Positive(int value) => value > 0 ? value : throw new ArgumentException("Идентификатор должен быть положительным числом.");

    private static int ValidStatus(int value) => value is 2 or 3 ? value : throw new ArgumentException("Статус должен быть 2 (в пути) или 3 (завершена).");
}

