using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CatalogosQR.Application.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogosQR.Infrastructure.Support;

/// <summary>
/// Implementación de IChatClient con OpenAI como proveedor principal
/// y conmutación automática a Anthropic si OpenAI no responde o se agota su cuota.
/// </summary>
public sealed class ResilientSupportChatClient(
    HttpClient httpClient,
    IOptions<SupportAiOptions> options,
    ILogger<ResilientSupportChatClient> logger) : IChatClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ChatCompletionResult> CompleteAsync(ChatCompletionRequest request, CancellationToken ct)
    {
        var cfg = options.Value;
        var timeout = TimeSpan.FromSeconds(Math.Clamp(cfg.TimeoutSeconds, 5, 60));

        Exception? primaryError = null;

        if (!string.IsNullOrWhiteSpace(cfg.OpenAiApiKey))
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeout);
                return await CallOpenAiAsync(cfg.OpenAiApiKey!, cfg.OpenAiModel, request, cts.Token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                primaryError = ex;
                logger.LogWarning(ex, "OpenAI no respondió o agotó cuota; conmutando a Anthropic como respaldo.");
            }
        }

        if (!string.IsNullOrWhiteSpace(cfg.AnthropicApiKey))
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeout);
                return await CallAnthropicAsync(cfg.AnthropicApiKey!, cfg.AnthropicModel, request, cts.Token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Anthropic (respaldo) tampoco pudo completar la respuesta.");
                throw new InvalidOperationException("No fue posible obtener respuesta de los proveedores de IA configurados.", ex);
            }
        }

        throw new InvalidOperationException(
            primaryError is not null
                ? "OpenAI falló y no hay una llave de respaldo de Anthropic configurada."
                : "No hay proveedores de IA configurados en User Secrets o variables de entorno.",
            primaryError);
    }

    private async Task<ChatCompletionResult> CallOpenAiAsync(string apiKey, string model, ChatCompletionRequest request, CancellationToken ct)
    {
        var messages = new List<object>(request.Messages.Count + 1)
        {
            new { role = "system", content = request.SystemPrompt }
        };

        foreach (var msg in request.Messages)
        {
            messages.Add(new { role = msg.Role, content = msg.Content });
        }

        var payload = new
        {
            model = string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model,
            messages,
            max_tokens = request.MaxOutputTokens,
            temperature = request.Temperature
        };

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        httpReq.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json");

        using var response = await httpClient.SendAsync(httpReq, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"OpenAI devolvió HTTP {(int)response.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("OpenAI devolvió una respuesta vacía.");
        }

        return new ChatCompletionResult(content.Trim(), "OpenAI", payload.model);
    }

    private async Task<ChatCompletionResult> CallAnthropicAsync(string apiKey, string model, ChatCompletionRequest request, CancellationToken ct)
    {
        var messages = request.Messages
            .Select(m => new { role = m.Role == "assistant" ? "assistant" : "user", content = m.Content })
            .ToArray();

        var payload = new
        {
            model = string.IsNullOrWhiteSpace(model) ? "claude-3-5-haiku-latest" : model,
            max_tokens = request.MaxOutputTokens,
            temperature = request.Temperature,
            system = request.SystemPrompt,
            messages
        };

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        httpReq.Headers.Add("x-api-key", apiKey.Trim());
        httpReq.Headers.Add("anthropic-version", "2023-06-01");
        httpReq.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json");

        using var response = await httpClient.SendAsync(httpReq, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Anthropic devolvió HTTP {(int)response.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        var contentArray = doc.RootElement.GetProperty("content");
        var sb = new StringBuilder();
        foreach (var item in contentArray.EnumerateArray())
        {
            if (item.TryGetProperty("type", out var typeProp) && typeProp.GetString() == "text" &&
                item.TryGetProperty("text", out var textProp))
            {
                sb.Append(textProp.GetString());
            }
        }

        var text = sb.ToString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Anthropic devolvió una respuesta vacía.");
        }

        return new ChatCompletionResult(text, "Anthropic", payload.model);
    }
}
