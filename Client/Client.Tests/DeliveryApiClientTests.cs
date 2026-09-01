using System.Net;

namespace Client.Tests;

[TestClass]
public sealed class DeliveryApiClientTests
{
    [TestMethod]
    public async Task SuccessfulRequest_ReturnsSuccessfulResult()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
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
        var client = CreateClient(_ => throw new AssertFailedException("Запрос не должен отправляться."));

        var result = await client.Send(DeliveryOperation.CreateDelivery, -1);

        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Message, "Некорректные входные данные");
    }

    [TestMethod]
    public async Task UnavailableServer_ReturnsNetworkError()
    {
        var client = CreateClient(_ => throw new HttpRequestException("Connection refused"));

        var result = await client.Send(DeliveryOperation.GetDeliveries);

        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Message, "Сервер недоступен");
    }

    private static DeliveryApiClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> response) => new(new HttpClient(new StubHttpMessageHandler(response)) { BaseAddress = new Uri("http://localhost") });

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(response(request));
    }
}
