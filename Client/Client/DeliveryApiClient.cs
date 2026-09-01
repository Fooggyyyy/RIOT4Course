using System.Net.Http.Json;

namespace Client;

public sealed class DeliveryApiClient(HttpClient httpClient)
{
    public Task<ClientDataResult<ReferenceData>> GetReferenceData() => Get<ReferenceData>(DeliveryOperation.GetReferenceData);

    public Task<ClientDataResult<List<DeliveryItem>>> GetDeliveries() => Get<List<DeliveryItem>>(DeliveryOperation.GetDeliveries);

    public async Task<ClientResult> Send(DeliveryOperation operation, int firstId = 0, int secondId = 0)
    {
        try
        {
            using var request = RequestBuilder.Build(operation, firstId, secondId);
            using var response = await httpClient.SendAsync(request);
            return await ResponseHandler.Handle(response);
        }
        catch (ArgumentException exception)
        {
            return new ClientResult(false, $"Некорректные входные данные: {exception.Message}");
        }
        catch (HttpRequestException exception)
        {
            return new ClientResult(false, $"Сервер недоступен или произошла ошибка сети: {exception.Message}");
        }
        catch (TaskCanceledException)
        {
            return new ClientResult(false, "Ошибка сетевого взаимодействия: превышено время ожидания.");
        }
    }

    private async Task<ClientDataResult<T>> Get<T>(DeliveryOperation operation)
    {
        try
        {
            using var request = RequestBuilder.Build(operation);
            using var response = await httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ResponseHandler.Handle(response);
                return new ClientDataResult<T>(false, error.Message, default);
            }

            var data = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
            return data is null
                ? new ClientDataResult<T>(false, "Сервер вернул пустой ответ.", default)
                : new ClientDataResult<T>(true, string.Empty, data);
        }
        catch (HttpRequestException exception)
        {
            return new ClientDataResult<T>(false,
                $"Сервер недоступен или произошла ошибка сети: {exception.Message}", default);
        }
        catch (TaskCanceledException)
        {
            return new ClientDataResult<T>(false,
                "Ошибка сетевого взаимодействия: превышено время ожидания.", default);
        }
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
}

public sealed record OrderOption(int Id, string CustomerName);
public sealed record ReferenceData(IReadOnlyCollection<OrderOption> Orders, IReadOnlyCollection<int> CourierIds);
public sealed record DeliveryItem(int Id, int OrderId, int? CourierId, int Status);
public sealed record ClientDataResult<T>(bool Success, string Message, T? Data);
