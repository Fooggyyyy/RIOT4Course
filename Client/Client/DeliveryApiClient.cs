using System.Text.Json;
using System.Net.Http.Json;

namespace Client;

public sealed class DeliveryApiClient(HttpClient httpClient)
{
    public Task<ClientDataResult<ReferenceData>> GetReferenceData() => Get<ReferenceData>(DeliveryOperation.GetReferenceData);

    public Task<ClientDataResult<List<DeliveryItem>>> GetDeliveries() => Get<List<DeliveryItem>>(DeliveryOperation.GetDeliveries);

    public Task<ClientDataResult<PubSubStatus>> GetPubSubStatus() =>
        Get<PubSubStatus>(DeliveryOperation.GetPubSubStatus);

    public Task<ClientDataResult<List<PubSubJournalItem>>> GetPubSubJournal() =>
        Get<List<PubSubJournalItem>>(DeliveryOperation.GetPubSubJournal);

    public Task<ClientDataResult<PubSubAnalytics>> GetPubSubAnalytics() =>
        Get<PubSubAnalytics>(DeliveryOperation.GetPubSubAnalytics);

    public async Task<ClientResult> SetBrokerAvailability(string name, bool available)
    {
        try
        {
            using var request = RequestBuilder.BuildAvailability(
                DeliveryOperation.SetBrokerAvailability, name, available);
            using var response = await httpClient.SendAsync(request);
            return await ResponseHandler.Handle(response);
        }
        catch (HttpRequestException exception)
        {
            return new ClientResult(false, $"Сервер недоступен или произошла ошибка сети: {exception.Message}");
        }
    }

    public async Task<ClientResult> SetSubscriberAvailability(string name, bool available)
    {
        try
        {
            using var request = RequestBuilder.BuildAvailability(
                DeliveryOperation.SetSubscriberAvailability, name, available);
            using var response = await httpClient.SendAsync(request);
            return await ResponseHandler.Handle(response);
        }
        catch (HttpRequestException exception)
        {
            return new ClientResult(false, $"Сервер недоступен или произошла ошибка сети: {exception.Message}");
        }
    }

    public async Task<ClientResult> RetryBrokerQueue(string brokerName)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"api/pubsub/brokers/{Uri.EscapeDataString(brokerName)}/retry");
            using var response = await httpClient.SendAsync(request);
            return await ResponseHandler.Handle(response);
        }
        catch (HttpRequestException exception)
        {
            return new ClientResult(false, $"Сервер недоступен или произошла ошибка сети: {exception.Message}");
        }
    }

    public Task<ClientDataResult<ConsensusStatus>> GetConsensusStatus() =>
        GetByPath<ConsensusStatus>("api/consensus/status");

    public Task<ClientDataResult<List<ConsensusJournalItem>>> GetConsensusJournal() =>
        GetByPath<List<ConsensusJournalItem>>("api/consensus/journal");

    public async Task<ClientDataResult<ConsensusElectionResult>> RunElection()
    {
        try
        {
            using var response = await httpClient.PostAsync("api/consensus/election", null);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ResponseHandler.Handle(response);
                return new ClientDataResult<ConsensusElectionResult>(false, error.Message, default);
            }

            var data = await response.Content.ReadFromJsonAsync<ConsensusElectionResult>(JsonOptions);
            return data is null
                ? new ClientDataResult<ConsensusElectionResult>(false, "Пустой ответ election.", default)
                : new ClientDataResult<ConsensusElectionResult>(true, string.Empty, data);
        }
        catch (HttpRequestException exception)
        {
            return new ClientDataResult<ConsensusElectionResult>(false, $"Сервер недоступен: {exception.Message}", default);
        }
    }

    public async Task<ClientDataResult<ConsensusStatus>> SetNodeAvailability(int nodeId, bool available)
    {
        try
        {
            using var response = await httpClient.PutAsJsonAsync(
                $"api/consensus/nodes/{nodeId}/availability",
                new { available });
            if (!response.IsSuccessStatusCode)
            {
                var error = await ResponseHandler.Handle(response);
                return new ClientDataResult<ConsensusStatus>(false, error.Message, default);
            }

            var data = await response.Content.ReadFromJsonAsync<ConsensusStatus>(JsonOptions);
            return data is null
                ? new ClientDataResult<ConsensusStatus>(false, "Пустой ответ availability.", default)
                : new ClientDataResult<ConsensusStatus>(true, string.Empty, data);
        }
        catch (HttpRequestException exception)
        {
            return new ClientDataResult<ConsensusStatus>(false, $"Сервер недоступен: {exception.Message}", default);
        }
    }

    public async Task<ClientDataResult<HeartbeatResult>> ProbeHeartbeat(int fromNodeId)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "api/consensus/heartbeat",
                new { fromNodeId });
            if (!response.IsSuccessStatusCode)
            {
                var error = await ResponseHandler.Handle(response);
                return new ClientDataResult<HeartbeatResult>(false, error.Message, default);
            }

            var data = await response.Content.ReadFromJsonAsync<HeartbeatResult>(JsonOptions);
            return data is null
                ? new ClientDataResult<HeartbeatResult>(false, "Пустой ответ heartbeat.", default)
                : new ClientDataResult<HeartbeatResult>(true, string.Empty, data);
        }
        catch (HttpRequestException exception)
        {
            return new ClientDataResult<HeartbeatResult>(false, $"Сервер недоступен: {exception.Message}", default);
        }
    }

    public async Task<ClientDataResult<ConsensusProposeResult>> ProposeDeliveryStatus(string value)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "api/consensus/propose",
                new { value });
            if (!response.IsSuccessStatusCode)
            {
                var error = await ResponseHandler.Handle(response);
                return new ClientDataResult<ConsensusProposeResult>(false, error.Message, default);
            }

            var data = await response.Content.ReadFromJsonAsync<ConsensusProposeResult>(JsonOptions);
            return data is null
                ? new ClientDataResult<ConsensusProposeResult>(false, "Пустой ответ propose.", default)
                : new ClientDataResult<ConsensusProposeResult>(true, string.Empty, data);
        }
        catch (HttpRequestException exception)
        {
            return new ClientDataResult<ConsensusProposeResult>(false, $"Сервер недоступен: {exception.Message}", default);
        }
    }

    private async Task<ClientDataResult<T>> GetByPath<T>(string path)
    {
        try
        {
            using var response = await httpClient.GetAsync(path);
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
            return new ClientDataResult<T>(false, $"Сервер недоступен: {exception.Message}", default);
        }
    }

    public async Task<TimeSynchronizationResult> SynchronizeTime(TimeSpan clockOffset)
    {
        var requestTime = DateTime.UtcNow;
        var localTimeAtRequest = requestTime + clockOffset;
        try
        {
            using var request = RequestBuilder.Build(DeliveryOperation.GetServerTime);
            using var response = await httpClient.SendAsync(request);
            var responseTime = DateTime.UtcNow;
            if (!response.IsSuccessStatusCode)
                return TimeSynchronizationResult.Failed($"Сервер вернул ошибку: {response.StatusCode}");

            var serverResponse = await response.Content.ReadFromJsonAsync<ServerTimeResponse>(JsonOptions);
            if (serverResponse is null)
                return TimeSynchronizationResult.Failed("Сервер вернул некорректные данные времени.");

            var rtt = responseTime - requestTime;
            var offset = TimeSynchronizationCalculator.CalculateOffset(serverResponse.ServerTime, localTimeAtRequest, rtt);
            return new TimeSynchronizationResult(true, string.Empty, localTimeAtRequest, serverResponse.ServerTime,
                responseTime, rtt, TimeSpan.FromTicks(rtt.Ticks / 2), offset,
                TimeSynchronizationCalculator.Correct(responseTime + clockOffset, offset));
        }
        catch (HttpRequestException exception)
        {
            return TimeSynchronizationResult.Failed($"Сервер недоступен: {exception.Message}");
        }
        catch (JsonException exception)
        {
            return TimeSynchronizationResult.Failed($"Ошибка обработки ответа сервера: {exception.Message}");
        }
    }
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
public sealed record ServerTimeResponse(DateTime ServerTime, DateTime RequestReceivedAt, int ArtificialDelayMilliseconds);
public sealed record TimeSynchronizationResult(bool Success, string Message, DateTime LocalTimeAtRequest, DateTime ServerTime, DateTime ResponseTime, TimeSpan Rtt, TimeSpan EstimatedNetworkDelay, TimeSpan CalculatedOffset, DateTime CorrectedTime)
{
    public static TimeSynchronizationResult Failed(string message) => new(false, message, default, default, default, default, default, default, default);
}

public sealed record PubSubStatus(
    IReadOnlyCollection<BrokerStatusItem> Brokers,
    IReadOnlyCollection<SubscriberStatusItem> Subscribers);

public sealed record BrokerStatusItem(
    string Name,
    bool Available,
    int QueuedEventCount,
    Dictionary<string, List<string>>? Subscriptions);

public sealed record SubscriberStatusItem(
    string Name,
    bool Available,
    double ProcessingDelayMilliseconds,
    IReadOnlyCollection<string> Subscriptions);

public sealed record PubSubJournalItem(
    DateTime Timestamp,
    string ClientId,
    string EventType,
    string Component,
    string Action,
    string Result,
    string? Error);

public sealed record PubSubAnalytics(int TotalEvents, Dictionary<string, int> CountsByType);

public sealed record ConsensusStatus(
    int? LeaderId,
    int Majority,
    string? CommittedValue,
    IReadOnlyCollection<ConsensusNodeItem> Nodes);

public sealed record ConsensusNodeItem(
    int Id,
    string Status,
    string Role,
    int? KnownLeaderId,
    string? AcceptedValue);

public sealed record ConsensusJournalItem(DateTime Timestamp, string Message);
public sealed record ConsensusElectionResult(bool Success, int? LeaderId, string Message);
public sealed record HeartbeatResult(bool LeaderAlive, int? LeaderId, string Message);
public sealed record ConsensusProposeResult(
    bool Achieved,
    string Message,
    int Majority,
    int YesVotes,
    int NoVotes,
    int NoResponse,
    string? CommittedValue);

