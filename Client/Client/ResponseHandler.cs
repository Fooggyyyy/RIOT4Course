using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;

namespace Client;

public static class ResponseHandler
{
    public static async Task<ClientResult> Handle(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        var message = string.IsNullOrWhiteSpace(content)? response.IsSuccessStatusCode ? "Операция выполнена." : response.ReasonPhrase ?? "Ошибка сервера." : FormatJson(content);

        return new ClientResult(response.IsSuccessStatusCode, message);
    }

    private static string FormatJson(string content)
    {
        try
        {
            return JsonSerializer.Serialize(JsonNode.Parse(content), new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
        }
        catch (JsonException)
        {
            return content;
        }
    }
}

public sealed record ClientResult(bool Success, string Message);
