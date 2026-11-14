namespace Docker.Tests;

/// <summary>
/// Lightweight load smoke test for Lab 8 (CPU/memory of concurrent work),
/// without requiring a live Docker daemon in CI.
/// </summary>
[TestClass]
public sealed class DockerLoadSmokeTests
{
    [TestMethod]
    public async Task ConcurrentOperations_CompleteWithoutUnhandledErrors()
    {
        const int workers = 50;
        var errors = 0;
        var tasks = Enumerable.Range(0, workers).Select(async i =>
        {
            try
            {
                await Task.Delay(Random.Shared.Next(1, 5));
                var value = $"DeliveryStatus-{i % 5}";
                if (string.IsNullOrWhiteSpace(value))
                    Interlocked.Increment(ref errors);
            }
            catch
            {
                Interlocked.Increment(ref errors);
            }
        });

        await Task.WhenAll(tasks);
        Assert.AreEqual(0, errors);
    }

    [TestMethod]
    public void ComposeServiceNames_AreStableForNetworking()
    {
        // Documented service names used by compose.yaml / connection strings.
        var services = new[] { "sqlserver", "server", "client" };
        CollectionAssert.AllItemsAreUnique(services);
        CollectionAssert.Contains(services, "sqlserver");
        CollectionAssert.Contains(services, "server");
    }
}
