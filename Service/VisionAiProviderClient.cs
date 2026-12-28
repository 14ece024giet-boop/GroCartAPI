using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GroCartAPI.IService;
using GroCartAPI.Models;

namespace GroCartAPI.Service
{
    public sealed record VisionImageInput(byte[] Bytes, string MimeType);

    public sealed class VisionAiResponse
    {
        public bool Success { get; init; }
        public string JsonText { get; init; } = string.Empty;
        public string Provider { get; init; } = "Gemini";
        public string Model { get; init; } = string.Empty;
        public string? ErrorMessage { get; init; }
        public int StatusCode { get; init; }
        public string? ResponseBody { get; init; }
    }

    public interface IVisionAiProviderClient
    {
        Task<VisionAiResponse> GenerateJsonAsync(
            string prompt,
            IReadOnlyList<VisionImageInput> images,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Provider-agnostic Vision AI client supporting Gemini, Claude (Anthropic),
    /// and any OpenAI-compatible API (OpenAI, OpenRouter, Groq, Azure, Ollama) via config only.
    /// </summary>
    public sealed class VisionAiProviderClient : IVisionAiProviderClient
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<VisionAiProviderClient> _logger;
        private readonly IErrorLogService _errorLogService;

        public VisionAiProviderClient(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<VisionAiProviderClient> logger,
            IErrorLogService errorLogService)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _errorLogService = errorLogService;
        }

        public async Task<VisionAiResponse> GenerateJsonAsync(
            string prompt,
            IReadOnlyList<VisionImageInput> images,
            CancellationToken cancellationToken = default)
        {
            var settings = ResolveSettings();

            if (string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                return new VisionAiResponse
                {
                    Success = false,
                    Provider = settings.Provider,
                    Model = settings.Model,
                    StatusCode = 400,
                    ErrorMessage = $"{settings.Provider} API key missing on server configuration (set AI__ApiKey or provider key in environment)."
                };
            }

            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(45));

                using var request = BuildHttpRequest(settings, prompt, images);
                _logger.LogInformation("🤖 [VisionAI] Calling {Provider} ({Model}) with {ImageCount} image(s)...",
                    settings.Provider, settings.Model, images.Count);

                using var response = await _httpClient.SendAsync(request, timeoutCts.Token);
                string rawBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("⚠️ [VisionAI] {Provider} ({Model}) returned HTTP {Status}: {Body}",
                        settings.Provider, settings.Model, (int)response.StatusCode, Truncate(rawBody, 400));

                    await LogProviderErrorAsync(
                        settings,
                        (int)response.StatusCode,
                        response.StatusCode == System.Net.HttpStatusCode.TooManyRequests ? "VisionAiRateLimit429" : "VisionAiHttpError",
                        $"{settings.Provider} ({settings.Model}) returned HTTP {(int)response.StatusCode}.",
                        rawBody);

                    return new VisionAiResponse
                    {
                        Success = false,
                        Provider = settings.Provider,
                        Model = settings.Model,
                        StatusCode = (int)response.StatusCode,
                        ResponseBody = Truncate(rawBody, 1000),
                        ErrorMessage = $"{settings.Provider} API error ({(int)response.StatusCode})."
                    };
                }

                string? rawText = ExtractTextFromProviderResponse(settings.Provider, rawBody);
                string cleanJson = ExtractFirstJsonObject(rawText);

                if (string.IsNullOrWhiteSpace(cleanJson))
                {
                    return new VisionAiResponse
                    {
                        Success = false,
                        Provider = settings.Provider,
                        Model = settings.Model,
                        StatusCode = 200,
                        ResponseBody = Truncate(rawBody, 1000),
                        ErrorMessage = $"{settings.Provider} returned an empty or non-JSON response."
                    };
                }

                return new VisionAiResponse
                {
                    Success = true,
                    JsonText = cleanJson,
                    Provider = settings.Provider,
                    Model = settings.Model,
                    StatusCode = 200
                };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new VisionAiResponse
                {
                    Success = false,
                    Provider = settings.Provider,
                    Model = settings.Model,
                    StatusCode = 504,
                    ErrorMessage = $"{settings.Provider} ({settings.Model}) request timed out."
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ [VisionAI] Error calling {Provider} ({Model})", settings.Provider, settings.Model);
                await LogProviderErrorAsync(settings, 500, ex.GetType().Name, ex.Message, ex.StackTrace);

                return new VisionAiResponse
                {
                    Success = false,
                    Provider = settings.Provider,
                    Model = settings.Model,
                    StatusCode = 500,
                    ErrorMessage = $"{settings.Provider} call failed: {ex.Message}"
                };
            }
        }

        private (string Provider, string Model, string ApiKey, string BaseUrl) ResolveSettings()
        {
            string? explicitProvider = FirstRealValue(
                _configuration["AI:Provider"],
                Environment.GetEnvironmentVariable("AI__Provider"),
                Environment.GetEnvironmentVariable("AI_PROVIDER"));

            string? explicitBaseUrl = FirstRealValue(
                _configuration["AI:BaseUrl"],
                Environment.GetEnvironmentVariable("AI__BaseUrl"),
                Environment.GetEnvironmentVariable("AI_BASE_URL"));

            string? explicitModel = FirstRealValue(
                _configuration["AI:Model"],
                Environment.GetEnvironmentVariable("AI__Model"),
                Environment.GetEnvironmentVariable("AI_MODEL"));

            string? geminiModel = FirstRealValue(
                _configuration["Gemini:Model"],
                Environment.GetEnvironmentVariable("Gemini__Model"),
                Environment.GetEnvironmentVariable("GEMINI_MODEL"));

            string? claudeModel = FirstRealValue(
                _configuration["Claude:Model"],
                _configuration["Anthropic:Model"],
                Environment.GetEnvironmentVariable("Claude__Model"),
                Environment.GetEnvironmentVariable("CLAUDE_MODEL"),
                Environment.GetEnvironmentVariable("ANTHROPIC_MODEL"));

            string? openAiModel = FirstRealValue(
                _configuration["OpenAI:Model"],
                Environment.GetEnvironmentVariable("OpenAI__Model"),
                Environment.GetEnvironmentVariable("OPENAI_MODEL"));

            string? candidateModelForInference = explicitModel ?? claudeModel ?? openAiModel ?? geminiModel;

            string provider = NormalizeProvider(explicitProvider, candidateModelForInference, explicitBaseUrl);

            string model = provider switch
            {
                "Claude" => explicitModel ?? claudeModel ?? "claude-sonnet-4-20250514",
                "OpenAiCompatible" => explicitModel ?? openAiModel ?? "gpt-4o-mini",
                _ => explicitModel ?? geminiModel ?? "gemini-3-flash-preview"
            };

            string? apiKey = provider switch
            {
                "Claude" => FirstRealValue(
                    _configuration["AI:ApiKey"],
                    Environment.GetEnvironmentVariable("AI__ApiKey"),
                    Environment.GetEnvironmentVariable("AI_API_KEY"),
                    _configuration["Claude:ApiKey"],
                    _configuration["Anthropic:ApiKey"],
                    Environment.GetEnvironmentVariable("Claude__ApiKey"),
                    Environment.GetEnvironmentVariable("Anthropic__ApiKey"),
                    Environment.GetEnvironmentVariable("CLAUDE_API_KEY"),
                    Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")),
                "OpenAiCompatible" => FirstRealValue(
                    _configuration["AI:ApiKey"],
                    Environment.GetEnvironmentVariable("AI__ApiKey"),
                    Environment.GetEnvironmentVariable("AI_API_KEY"),
                    _configuration["OpenAI:ApiKey"],
                    _configuration["OpenRouter:ApiKey"],
                    Environment.GetEnvironmentVariable("OpenAI__ApiKey"),
                    Environment.GetEnvironmentVariable("OPENAI_API_KEY"),
                    Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")),
                _ => FirstRealValue(
                    _configuration["AI:ApiKey"],
                    Environment.GetEnvironmentVariable("AI__ApiKey"),
                    Environment.GetEnvironmentVariable("AI_API_KEY"),
                    _configuration["Gemini:ApiKey"],
                    Environment.GetEnvironmentVariable("Gemini__ApiKey"),
                    Environment.GetEnvironmentVariable("GEMINI_API_KEY"),
                    _configuration["GeminiApiKey"])
            };

            return (provider, model.Trim(), apiKey ?? string.Empty, explicitBaseUrl ?? string.Empty);
        }

        private static string NormalizeProvider(string? explicitProvider, string? model, string? baseUrl)
        {
            if (!string.IsNullOrWhiteSpace(explicitProvider))
            {
                string norm = explicitProvider.Trim().ToLowerInvariant();
                if (norm is "claude" or "anthropic") return "Claude";
                if (norm is "openai" or "openaicompatible" or "openai-compatible" or "openrouter" or "groq" or "azure" or "ollama" or "custom")
                    return "OpenAiCompatible";
                if (norm is "gemini" or "google") return "Gemini";
            }

            if (!string.IsNullOrWhiteSpace(baseUrl))
            {
                string lowerUrl = baseUrl.ToLowerInvariant();
                if (lowerUrl.Contains("anthropic.com")) return "Claude";
                if (lowerUrl.Contains("generativelanguage.googleapis.com")) return "Gemini";
                return "OpenAiCompatible";
            }

            if (!string.IsNullOrWhiteSpace(model))
            {
                string lowerModel = model.Trim().ToLowerInvariant();
                if (lowerModel.StartsWith("claude") && !lowerModel.Contains("/")) return "Claude";
                if (lowerModel.Contains("/") || lowerModel.StartsWith("gpt-") || lowerModel.StartsWith("o1") ||
                    lowerModel.StartsWith("o3") || lowerModel.StartsWith("o4"))
                    return "OpenAiCompatible";
            }

            return "Gemini";
        }

        private static HttpRequestMessage BuildHttpRequest(
            (string Provider, string Model, string ApiKey, string BaseUrl) settings,
            string prompt,
            IReadOnlyList<VisionImageInput> images)
        {
            return settings.Provider switch
            {
                "Claude" => BuildClaudeRequest(settings, prompt, images),
                "OpenAiCompatible" => BuildOpenAiRequest(settings, prompt, images),
                _ => BuildGeminiRequest(settings, prompt, images)
            };
        }

        private static HttpRequestMessage BuildGeminiRequest(
            (string Provider, string Model, string ApiKey, string BaseUrl) settings,
            string prompt,
            IReadOnlyList<VisionImageInput> images)
        {
            string baseRoot = string.IsNullOrWhiteSpace(settings.BaseUrl)
                ? "https://generativelanguage.googleapis.com/v1beta"
                : settings.BaseUrl.TrimEnd('/');

            string endpoint = $"{baseRoot}/models/{settings.Model}:generateContent?key={Uri.EscapeDataString(settings.ApiKey)}";

            var parts = new List<object> { new { text = prompt } };
            foreach (var img in images)
            {
                if (img.Bytes.Length == 0) continue;
                parts.Add(new
                {
                    inline_data = new
                    {
                        mime_type = string.IsNullOrWhiteSpace(img.MimeType) ? "image/jpeg" : img.MimeType,
                        data = Convert.ToBase64String(img.Bytes)
                    }
                });
            }

            var body = new
            {
                contents = new[] { new { parts } },
                generationConfig = new
                {
                    response_mime_type = "application/json",
                    temperature = 0.1
                }
            };

            return new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
        }

        private static HttpRequestMessage BuildClaudeRequest(
            (string Provider, string Model, string ApiKey, string BaseUrl) settings,
            string prompt,
            IReadOnlyList<VisionImageInput> images)
        {
            string endpoint = string.IsNullOrWhiteSpace(settings.BaseUrl)
                ? "https://api.anthropic.com/v1/messages"
                : settings.BaseUrl.TrimEnd('/').EndsWith("/messages", StringComparison.OrdinalIgnoreCase)
                    ? settings.BaseUrl.TrimEnd('/')
                    : $"{settings.BaseUrl.TrimEnd('/')}/v1/messages";

            var contentBlocks = new List<object>();
            foreach (var img in images)
            {
                if (img.Bytes.Length == 0) continue;
                contentBlocks.Add(new
                {
                    type = "image",
                    source = new
                    {
                        type = "base64",
                        media_type = string.IsNullOrWhiteSpace(img.MimeType) ? "image/jpeg" : img.MimeType,
                        data = Convert.ToBase64String(img.Bytes)
                    }
                });
            }
            contentBlocks.Add(new { type = "text", text = prompt });

            var body = new
            {
                model = settings.Model,
                max_tokens = 1800,
                temperature = 0.1,
                messages = new[]
                {
                    new { role = "user", content = contentBlocks }
                }
            };

            var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            req.Headers.Add("x-api-key", settings.ApiKey);
            req.Headers.Add("anthropic-version", "2023-06-01");
            return req;
        }

        private static HttpRequestMessage BuildOpenAiRequest(
            (string Provider, string Model, string ApiKey, string BaseUrl) settings,
            string prompt,
            IReadOnlyList<VisionImageInput> images)
        {
            string endpoint;
            if (string.IsNullOrWhiteSpace(settings.BaseUrl))
            {
                endpoint = "https://api.openai.com/v1/chat/completions";
            }
            else
            {
                string trimmed = settings.BaseUrl.TrimEnd('/');
                endpoint = trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
                    ? trimmed
                    : $"{trimmed}/chat/completions";
            }

            var contentBlocks = new List<object> { new { type = "text", text = prompt } };
            foreach (var img in images)
            {
                if (img.Bytes.Length == 0) continue;
                string mime = string.IsNullOrWhiteSpace(img.MimeType) ? "image/jpeg" : img.MimeType;
                string b64 = Convert.ToBase64String(img.Bytes);
                contentBlocks.Add(new
                {
                    type = "image_url",
                    image_url = new { url = $"data:{mime};base64,{b64}" }
                });
            }

            var body = new
            {
                model = settings.Model,
                temperature = 0.1,
                max_tokens = 1800,
                messages = new[]
                {
                    new { role = "user", content = contentBlocks }
                }
            };

            var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

            if (endpoint.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase))
            {
                req.Headers.Add("X-Title", "GroCart AI Catalog");
            }

            return req;
        }

        private static string? ExtractTextFromProviderResponse(string provider, string rawJson)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                var root = doc.RootElement;

                if (provider == "Claude")
                {
                    if (root.TryGetProperty("content", out var contentArr) && contentArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var block in contentArr.EnumerateArray())
                        {
                            if (block.TryGetProperty("type", out var typeProp) &&
                                typeProp.GetString() == "text" &&
                                block.TryGetProperty("text", out var textProp))
                            {
                                string? txt = textProp.GetString();
                                if (!string.IsNullOrWhiteSpace(txt)) return txt;
                            }
                        }
                    }
                    return null;
                }

                if (provider == "OpenAiCompatible")
                {
                    if (root.TryGetProperty("choices", out var choices) &&
                        choices.ValueKind == JsonValueKind.Array &&
                        choices.GetArrayLength() > 0 &&
                        choices[0].TryGetProperty("message", out var msg) &&
                        msg.TryGetProperty("content", out var contentProp))
                    {
                        return contentProp.ValueKind == JsonValueKind.String
                            ? contentProp.GetString()
                            : contentProp.ToString();
                    }
                    return null;
                }

                // Gemini response
                if (root.TryGetProperty("candidates", out var candidates) &&
                    candidates.ValueKind == JsonValueKind.Array &&
                    candidates.GetArrayLength() > 0 &&
                    candidates[0].TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.ValueKind == JsonValueKind.Array)
                {
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.TryGetProperty("text", out var textProp))
                        {
                            string? txt = textProp.GetString();
                            if (!string.IsNullOrWhiteSpace(txt)) return txt;
                        }
                    }
                }
            }
            catch
            {
                return null;
            }

            return null;
        }

        private static string ExtractFirstJsonObject(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;

            string cleaned = rawText.Trim();
            if (cleaned.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring(7);
            else if (cleaned.StartsWith("```"))
                cleaned = cleaned.Substring(3);

            if (cleaned.EndsWith("```"))
                cleaned = cleaned.Substring(0, cleaned.Length - 3);

            cleaned = cleaned.Trim();

            int start = cleaned.IndexOf('{');
            int end = cleaned.LastIndexOf('}');
            if (start >= 0 && end > start)
            {
                return cleaned.Substring(start, end - start + 1).Trim();
            }

            return cleaned;
        }

        private static string? FirstRealValue(params string?[] candidates)
        {
            foreach (var raw in candidates)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string trimmed = raw.Trim();
                if (trimmed.StartsWith("<", StringComparison.Ordinal) ||
                    trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
                    continue;
                return trimmed;
            }
            return null;
        }

        private static string Truncate(string? value, int maxLen)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= maxLen ? value : value.Substring(0, maxLen);
        }

        private async Task LogProviderErrorAsync(
            (string Provider, string Model, string ApiKey, string BaseUrl) settings,
            int statusCode,
            string exceptionType,
            string message,
            string? detail)
        {
            try
            {
                await _errorLogService.LogErrorAsync(new ApiErrorLog
                {
                    CorrelationId = Guid.NewGuid().ToString("N"),
                    Timestamp = DateTime.UtcNow,
                    HttpMethod = "POST",
                    RequestPath = $"/api/ai/{settings.Provider.ToLowerInvariant()}",
                    StatusCode = statusCode,
                    ExceptionType = exceptionType,
                    ExceptionMessage = message,
                    ResponseBody = Truncate(detail, 2000)
                });
            }
            catch
            {
                // Avoid masking the primary AI error if telemetry logging fails.
            }
        }
    }
}
