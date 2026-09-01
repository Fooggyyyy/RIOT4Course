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
            _ => throw new ArgumentOutOfRangeException(nameof(operation), "Неизвестная операция.")
        };
    }

    private static HttpRequestMessage WithJson(HttpMethod method, string uri, object body) => new(method, uri) { Content = JsonContent.Create(body) };

    private static int Positive(int value) => value > 0 ? value : throw new ArgumentException("Идентификатор должен быть положительным числом.");

    private static int ValidStatus(int value) => value is 2 or 3 ? value : throw new ArgumentException("Статус должен быть 2 (в пути) или 3 (завершена).");
}
