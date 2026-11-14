using System.Net;

namespace Client.Tests;

[TestClass]
public sealed class DeliveryApiClientTests
{
    [TestMethod]
    public async Task SuccessfulRequest_ReturnsSuccessfulResult()
    {
        var client = CreateClient("1", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[]")
        });

        var result = await client.Send(DeliveryOperation.GetDeliveries);

        Assert.IsTrue(result.Success);
    }

    [TestMethod]
    public void UnknownOperation_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            RequestBuilder.Build((DeliveryOperation)999));
    }

    [TestMethod]
    public async Task InvalidInput_ReturnsValidationError()
    {
        var client = CreateClient("1", _ => throw new AssertFailedException("Запрос не должен отправляться."));

        var result = await client.Send(DeliveryOperation.CreateDelivery, -1);

        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Message, "Некорректные входные данные");
    }

    [TestMethod]
    public async Task UnavailableServer_ReturnsNetworkError()
    {
        var client = CreateClient("1", _ => throw new HttpRequestException("Connection refused"));

        var result = await client.Send(DeliveryOperation.GetDeliveries);

        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Message, "Сервер недоступен");
    }

    [TestMethod]
    public async Task SuccessfulRequest_ReturnsSuccessfulResultNew()
    {
        var client = CreateClient("1", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[]")
        });

        var result = await client.Send(DeliveryOperation.GetDeliveries);

        Assert.IsTrue(result.Success);
    }

    [TestMethod]
    public async Task TwoClients_BothRequestsAreProcessed()
    {
        var requestCount = 0;

        HttpResponseMessage Handler(HttpRequestMessage request)
        {
            Interlocked.Increment(ref requestCount);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]")
            };
        }

        var client1 = CreateClient("1", Handler);
        var client2 = CreateClient("2", Handler);

        var task1 = client1.Send(DeliveryOperation.GetDeliveries);
        var task2 = client2.Send(DeliveryOperation.GetDeliveries);

        var results = await Task.WhenAll(task1, task2);

        Assert.AreEqual(2, requestCount);
        Assert.IsTrue(results[0].Success);
        Assert.IsTrue(results[1].Success);
    }
    [TestMethod]
    public async Task TwoClients_RequestsAreProcessedInParallel()
    {
        var client1Started = new TaskCompletionSource<DateTime>();
        var client2Started = new TaskCompletionSource<DateTime>();

        var client1Finished = new TaskCompletionSource<DateTime>();
        var client2Finished = new TaskCompletionSource<DateTime>();

        async Task<HttpResponseMessage> Handler(HttpRequestMessage request)
        {
            var clientId = request.Headers.GetValues("X-Client-Id").First();

            if (clientId == "1")
            {
                client1Started.SetResult(DateTime.Now);

                await Task.Delay(TimeSpan.FromSeconds(3));

                client1Finished.SetResult(DateTime.Now);
            }
            else if (clientId == "2")
            {
                client2Started.SetResult(DateTime.Now);

                await Task.Delay(TimeSpan.FromSeconds(3));

                client2Finished.SetResult(DateTime.Now);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]")
            };
        }

        var client1 = CreateAsyncClient("1", Handler);
        var client2 = CreateAsyncClient("2", Handler);

        var task1 = client1.Send(DeliveryOperation.GetDeliveries);

        await client1Started.Task;

        var task2 = client2.Send(DeliveryOperation.GetDeliveries);

        await Task.WhenAll(task1, task2);

        var start1 = await client1Started.Task;
        var start2 = await client2Started.Task;
        var finish1 = await client1Finished.Task;
        var finish2 = await client2Finished.Task;

        Assert.IsTrue(
            start2 < finish1,
            "Client 2 должен начать обработку до завершения Client 1.");
    }

    [TestMethod]
    public async Task RaceCondition_AvailableOne_AllowsOnlyOneClient()
    {
        var available = 1;
        var lockObject = new object();

        HttpResponseMessage Handler(HttpRequestMessage request)
        {
            Thread.Sleep(2000);

            lock (lockObject)
            {
                if (available <= 0)
                {
                    return new HttpResponseMessage(HttpStatusCode.Conflict)
                    {
                        Content = new StringContent("Ресурс недоступен.")
                    };
                }

                available--;

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("Ресурс получен.")
                };
            }
        }

        var client1 = CreateClient("1", Handler);
        var client2 = CreateClient("2", Handler);

        var task1 = client1.Send(DeliveryOperation.GetDeliveries);
        var task2 = client2.Send(DeliveryOperation.GetDeliveries);

        var results = await Task.WhenAll(task1, task2);

        var successfulRequests =
            results.Count(x => x.Success);

        Console.WriteLine($"Client 1: {results[0].Success}");
        Console.WriteLine($"Client 2: {results[1].Success}");
        Console.WriteLine($"Available после обработки: {available}");

        Assert.AreEqual(
            1,
            successfulRequests,
            "При Available = 1 только один клиент должен получить ресурс.");

        Assert.AreEqual(
            0,
            available,
            "После выдачи единственного ресурса Available должен стать 0.");
    }
    private static DeliveryApiClient CreateClient(
    string clientId,
    Func<HttpRequestMessage, HttpResponseMessage> response)
    {
        var httpClient = new HttpClient(
            new StubHttpMessageHandler(response))
        {
            BaseAddress = new Uri("http://localhost")
        };

        httpClient.DefaultRequestHeaders.Add("X-Client-Id", clientId);

        return new DeliveryApiClient(httpClient);
    }


    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(response(request));
    }

    private static DeliveryApiClient CreateAsyncClient(
    string clientId,
    Func<HttpRequestMessage, Task<HttpResponseMessage>> response)
    {
        var httpClient = new HttpClient(
            new AsyncStubHttpMessageHandler(response))
        {
            BaseAddress = new Uri("http://localhost")
        };

        httpClient.DefaultRequestHeaders.Add("X-Client-Id", clientId);

        return new DeliveryApiClient(httpClient);
    }

    private sealed class AsyncStubHttpMessageHandler(
    Func<HttpRequestMessage, Task<HttpResponseMessage>> response)
    : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return response(request);
        }
    }
}
