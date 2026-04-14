using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Services.Configuration;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public class GeminiService : IGeminiService
    {
        private static readonly string[] DetailedOptionPhrases =
        {
            "show me", "details", "detailed", "options", "variants", "versions",
            "compare", "comparison", "list them", "tell me more", "more details",
            "more info", "specific models", "show products", "show options",
            "show detailed", "detail",
            "\u10d3\u10d4\u10e2\u10d0\u10da\u10e3\u10e0\u10d0\u10d3", "\u10d3\u10d4\u10e2\u10d0\u10da",
            "\u10d5\u10d0\u10e0\u10d8\u10d0\u10dc\u10e2", "\u10d5\u10d4\u10e0\u10e1\u10d8",
            "\u10db\u10d0\u10e9\u10d5\u10d4\u10dc\u10d4", "\u10e9\u10d0\u10db\u10dd\u10db\u10d8\u10ec\u10d4\u10e0\u10d4",
            "\u10e8\u10d4\u10d3\u10d0\u10e0\u10d4\u10d1", "\u10e3\u10e4\u10e0\u10dd \u10d3\u10d4\u10e2\u10d0\u10da\u10e3\u10e0\u10d0\u10d3"
        };

        private static readonly string[] AffirmativePhrases =
        {
            "yes", "yeah", "yep", "sure", "okay", "ok", "please do",
            "go ahead", "show me",
            "\u10d9\u10d8", "\u10d3\u10d8\u10d0\u10ee", "\u10d9\u10d0\u10e0\u10d2\u10d8",
            "\u10db\u10d0\u10e9\u10d5\u10d4\u10dc\u10d4", "\u10f0\u10dd"
        };

        private static readonly string[] BotDetailPromptPhrases =
        {
            "want to see detailed", "want me to show", "show detailed options",
            "show you detailed", "detailed options", "specific models", "should i show",
            "\u10d2\u10d8\u10dc\u10d3\u10d0\u10d7 \u10d3\u10d4\u10e2\u10d0\u10da\u10e3\u10e0\u10d0\u10d3",
            "\u10d2\u10d8\u10dc\u10d3\u10d0\u10d7 \u10d2\u10d0\u10e9\u10d5\u10d4\u10dc\u10dd\u10d7",
            "\u10db\u10d0\u10e9\u10d5\u10d4\u10dc\u10dd \u10d5\u10d0\u10e0\u10d8\u10d0\u10dc\u10e2\u10d4\u10d1\u10d8",
            "\u10e9\u10d0\u10db\u10dd\u10d2\u10d8\u10ec\u10d4\u10e0\u10dd\u10d7 \u10d5\u10d0\u10e0\u10d8\u10d0\u10dc\u10e2\u10d4\u10d1\u10d8"
        };

        private readonly IKnowledgeBaseService _knowledgeBaseService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ISettingService _settingService;

        public GeminiService(
            IKnowledgeBaseService knowledgeBaseService,
            IHttpClientFactory httpClientFactory,
            ISettingService settingService)
        {
            _knowledgeBaseService = knowledgeBaseService;
            _httpClientFactory = httpClientFactory;
            _settingService = settingService;
        }

        public async Task<ChatReplyResult> GetChatResponseAsync(string userMessage, List<ChatMessageDto> history)
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();

            if (string.IsNullOrEmpty(settings.GeminiApiKey))
            {
                return new ChatReplyResult
                {
                    Success = false,
                    Error = "AI Error: Gemini API key is not configured.",
                    ResponseText = "AI Error: Gemini API key is not configured."
                };
            }

            // 1. Get Knowledge Base Context (Products + Custom Docs)
            var knowledgeContext = await _knowledgeBaseService.GetStoreContextAsync(userMessage, history);

            // 2. Prepare System Prompt (consolidated to reduce token waste)
            var promptBuilder = new StringBuilder(settings.SystemPrompt);
            promptBuilder.AppendLine();
            promptBuilder.AppendLine();
            promptBuilder.AppendLine("BEHAVIOR RULES:");
            if (settings.EnableAutoLanguageDetection)
                promptBuilder.AppendLine("- Detect the user's language and always respond in the same language.");
            promptBuilder.AppendLine("- Be warm, concise, and conversational like a capable human store assistant. Vary your phrasing naturally.");
            promptBuilder.AppendLine("- For product questions: recommend 1-3 best matches with brief explanations. Ask if the customer wants detailed options before listing them all.");
            promptBuilder.AppendLine("- If the customer explicitly asks for details, comparison, or variants, skip the confirmation and show the full breakdown immediately.");
            promptBuilder.AppendLine("- When showing detailed products, use this format on separate lines:");
            promptBuilder.AppendLine("  Product: <name>");
            promptBuilder.AppendLine("  Price: <price>");
            promptBuilder.AppendLine("  Why it fits: <short explanation>");
            promptBuilder.AppendLine("  Product page: <relative URL>");
            promptBuilder.AppendLine("- NEVER invent, rewrite, shorten, or translate product URLs. Copy them exactly from the store context. If unsure, omit the link.");
            promptBuilder.AppendLine("- NEVER invent product specs, prices, stock levels, or store policies not present in the context below.");
            promptBuilder.AppendLine("- Prefer concrete product recommendations over generic advice when matching catalog items exist.");
            promptBuilder.AppendLine("- If something needs human confirmation, say so clearly and suggest contacting the store.");
            promptBuilder.AppendLine();
            promptBuilder.AppendLine("STORE KNOWLEDGE:");
            promptBuilder.Append(knowledgeContext.ContextText);

            var systemPrompt = promptBuilder.ToString();

            // 3. Prepare Gemini API Request
            var apiUrl = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={settings.GeminiApiKey}";
            
            var contents = new List<object>();

            // Add history
            foreach (var msg in history.TakeLast(10)) // Keep last 10 messages for context
            {
                contents.Add(new
                {
                    role = msg.Role == "user" ? "user" : "model",
                    parts = new[] { new { text = msg.Content } }
                });
            }

            // Add system instructions + user message
            var requestBody = new
            {
                system_instruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = contents.Concat(new[] {
                    new {
                        role = "user",
                        parts = new[] { new { text = userMessage } }
                    }
                })
            };

            var client = _httpClientFactory.CreateClient("GeminiApi");
            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            try
            {
                var response = await client.PostAsync(apiUrl, content);
                if (!response.IsSuccessStatusCode)
                {
                    var err = await response.Content.ReadAsStringAsync();
                    var error = $"AI Error: API responded with status {response.StatusCode}. Details: {err}";
                    return new ChatReplyResult
                    {
                        Success = false,
                        Error = error,
                        ResponseText = error
                    };
                }

                var responseJson = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(responseJson);

                // Safe parsing: handle safety blocks, empty candidates, or unexpected structure
                var text = TryExtractResponseText(doc.RootElement);
                if (text == null)
                {
                    return new ChatReplyResult
                    {
                        Success = false,
                        Error = "AI Error: The model returned no usable text (possibly blocked by safety filters).",
                        ResponseText = "I'm sorry, I wasn't able to generate a response. Could you try rephrasing your question?"
                    };
                }

                return new ChatReplyResult
                {
                    Success = true,
                    ResponseText = text,
                    Products = ShouldIncludeDetailedProducts(userMessage, history, text)
                        ? knowledgeContext.RecommendedProducts
                        : new List<RecommendedProductDto>()
                };
            }
            catch (Exception ex)
            {
                var error = $"AI Error: {ex.Message}";
                return new ChatReplyResult
                {
                    Success = false,
                    Error = error,
                    ResponseText = error
                };
            }
        }

        /// <summary>
        /// Safely extracts the response text from the Gemini API JSON, handling safety blocks,
        /// empty candidates, or structural differences gracefully.
        /// </summary>
        private static string TryExtractResponseText(JsonElement root)
        {
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                return null;

            var firstCandidate = candidates[0];
            if (!firstCandidate.TryGetProperty("content", out var content))
                return null;

            if (!content.TryGetProperty("parts", out var parts) || parts.GetArrayLength() == 0)
                return null;

            var firstPart = parts[0];
            if (!firstPart.TryGetProperty("text", out var textElement))
                return null;

            var text = textElement.GetString();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        private static bool ShouldIncludeDetailedProducts(string userMessage, List<ChatMessageDto> history, string aiResponse)
        {
            // Priority 1: If the AI itself formatted a structured product response, always show cards.
            // This is the most reliable signal — the LLM decided to show products.
            if (LooksLikeDetailedAnswer(aiResponse))
                return true;

            // Priority 2: User confirmed after bot offered details ("yes", "კი", etc.)
            var latestUserMessage = (userMessage ?? string.Empty).Trim().ToLowerInvariant();
            var latestBotMessage = history?
                .LastOrDefault(message => message.Role == "model" && !string.IsNullOrWhiteSpace(message.Content))
                ?.Content?
                .Trim()
                .ToLowerInvariant() ?? string.Empty;

            if (IsAffirmative(latestUserMessage) && BotAskedForDetails(latestBotMessage))
                return true;

            // Priority 3: User explicitly asked for product details, but only if the request
            // is clearly product-oriented (not "show me your return policy").
            // Require both a detail keyword AND the absence of policy/topic keywords.
            if (AsksForDetailedOptions(latestUserMessage) && !IsLikelyNonProductQuery(latestUserMessage))
                return true;

            return false;
        }

        /// <summary>
        /// Detects messages that contain detail-trigger words but are actually about policies,
        /// support, or non-product topics — preventing false-positive product card display.
        /// </summary>
        private static bool IsLikelyNonProductQuery(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var nonProductIndicators = new[]
            {
                "return", "refund", "shipping", "delivery", "policy", "policies",
                "payment", "support", "contact", "warranty", "exchange", "cancel",
                "order status", "track", "account", "password", "login",
                "დაბრუნება", "მიწოდება", "გადახდა", "გარანტია"
            };

            return nonProductIndicators.Any(indicator => value.Contains(indicator, StringComparison.OrdinalIgnoreCase));
        }

        private static bool AsksForDetailedOptions(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return DetailedOptionPhrases.Any(value.Contains);
        }

        private static bool IsAffirmative(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return AffirmativePhrases.Any(value.Equals) || AffirmativePhrases.Any(item => value.Contains(item) && value.Length <= 30);
        }

        private static bool BotAskedForDetails(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return BotDetailPromptPhrases.Any(value.Contains);
        }

        private static bool LooksLikeDetailedAnswer(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var normalized = value.ToLowerInvariant();
            return normalized.Contains("product:") ||
                   normalized.Contains("price:") ||
                   normalized.Contains("product page:") ||
                   normalized.Contains("პროდუქტი:") ||
                   normalized.Contains("ფასი:");
        }
    }
}
