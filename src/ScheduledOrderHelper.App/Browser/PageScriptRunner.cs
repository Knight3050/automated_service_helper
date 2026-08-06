using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Reflection;
using Microsoft.Web.WebView2.Wpf;

namespace ScheduledOrderHelper.App.Browser;

public static class PageScriptRunner
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static PageResult<T> Deserialize<T>(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("ok", out var okElement) ||
                okElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("data", out _) ||
                !root.TryGetProperty("error", out _))
            {
                throw new PageContractException("Page script envelope is missing required fields.");
            }

            var result = JsonSerializer.Deserialize<PageResult<T>>(json, SerializerOptions)
                ?? throw new PageContractException("Page script envelope was null.");
            if (result.Ok && result.Data is null)
            {
                throw new PageContractException("Successful page script envelope has no data.");
            }

            if (!result.Ok && result.Error is null)
            {
                throw new PageContractException("Failed page script envelope has no error.");
            }

            return result;
        }
        catch (PageContractException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new PageContractException("Page script envelope is invalid JSON.", exception);
        }
    }

    public static async Task<PageResult<T>> ExecuteAsync<T>(
        WebView2 webView,
        string script,
        CancellationToken cancellationToken)
    {
        var json = await webView.ExecuteScriptAsync(script).WaitAsync(cancellationToken);
        return Deserialize<T>(json);
    }

    public static string LoadEmbeddedScript(string fileName)
    {
        var resourceName = $"ScheduledOrderHelper.App.Browser.Scripts.{fileName}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded browser script '{fileName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
