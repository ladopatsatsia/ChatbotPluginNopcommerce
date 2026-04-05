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

            // 2. Prepare System Prompt
            var systemPrompt = settings.SystemPrompt;
            if (settings.EnableAutoLanguageDetection)
            {
                systemPrompt += "\n- Detect the user's language and respond in the same language.";
            }
            systemPrompt += "\n- Speak like a warm, capable human store assistant, not like a robot.";
            systemPrompt += "\n- Keep most answers concise, natural, and conversational unless the user asks for more detail.";
            systemPrompt += "\n- Do not sound overly formal. Vary sentence openings and avoid repetitive phrasing.";
            systemPrompt += "\n- When recommending products, mention 1-3 best matches and explain them in plain language.";
            systemPrompt += "\n- On the first recommendation step, do not immediately dump a long product list.";
            systemPrompt += "\n- First give a short helpful answer and then ask whether the customer wants to see detailed options, versions, or variants.";
            systemPrompt += "\n- If the customer agrees, then provide the detailed product breakdown with differences, prices, and links.";
            systemPrompt += "\n- If the customer asks directly for details, options, variants, or comparison, skip the confirmation question and show them.";
            systemPrompt += "\n- When you show detailed product options, format each product clearly on separate lines using this structure when possible:";
            systemPrompt += "\n  Product: <name>";
            systemPrompt += "\n  Price: <price>";
            systemPrompt += "\n  Why it fits: <short explanation>";
            systemPrompt += "\n  Product page: <relative URL>";
            systemPrompt += "\n- IMPORTANT: if the store context includes a product URL, copy that URL exactly as provided.";
            systemPrompt += "\n- Do not shorten, rename, translate, guess, or rewrite product URLs.";
            systemPrompt += "\n- If you are not sure about a product link, do not invent one.";
            systemPrompt += "\n- If the user asks a simple yes/no shopping question, answer directly first, then add a helpful follow-up.";
            systemPrompt += "\n- If the customer is frustrated or confused, acknowledge it briefly and help calmly.";
            systemPrompt += "\n- Use the provided store catalog context to understand what the customer needs, even if they do not name an exact product.";
            systemPrompt += "\n- When relevant, recommend the best matching products and briefly explain why each one fits the customer's needs.";
            systemPrompt += "\n- Prefer concrete product-based answers over generic advice when the catalog context contains matching items.";
            systemPrompt += "\n- If you are not certain, clearly say what needs verification instead of inventing details.";
            systemPrompt += $"\n\nHere is some store-specific knowledge to help you answer:\n{knowledgeContext.ContextText}";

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

            var client = _httpClientFactory.CreateClient();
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
                var text = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text")
                    .GetString();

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

        private static bool ShouldIncludeDetailedProducts(string userMessage, List<ChatMessageDto> history, string aiResponse)
        {
            var latestUserMessage = (userMessage ?? string.Empty).Trim().ToLowerInvariant();
            var latestBotMessage = history?
                .LastOrDefault(message => message.Role == "model" && !string.IsNullOrWhiteSpace(message.Content))
                ?.Content?
                .Trim()
                .ToLowerInvariant() ?? string.Empty;

            if (AsksForDetailedOptions(latestUserMessage))
                return true;

            if (IsAffirmative(latestUserMessage) && BotAskedForDetails(latestBotMessage))
                return true;

            if (LooksLikeDetailedAnswer(aiResponse))
                return true;

            return false;
        }

        private static bool AsksForDetailedOptions(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var phrases = new[]
            {
                "show me",
                "details",
                "detailed",
                "options",
                "variants",
                "versions",
                "compare",
                "comparison",
                "list them",
                "tell me more",
                "more details",
                "more info",
                "specific models",
                "show products",
                "show options",
                "show detailed",
                "detail",
                "დეტალურად",
                "დეტალ",
                "ვარიანტ",
                "ვერსი",
                "მაჩვენე",
                "ჩამომიწერე",
                "შედარებ",
                "უფრო დეტალურად"
            };

            return phrases.Any(value.Contains);
        }

        private static bool IsAffirmative(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var affirmatives = new[]
            {
                "yes",
                "yeah",
                "yep",
                "sure",
                "okay",
                "ok",
                "please do",
                "go ahead",
                "show me",
                "კი",
                "დიახ",
                "კარგი",
                "მაჩვენე",
                "ჰო"
            };

            return affirmatives.Any(value.Equals) || affirmatives.Any(item => value.Contains(item) && value.Length <= 30);
        }

        private static bool BotAskedForDetails(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var prompts = new[]
            {
                "want to see detailed",
                "want me to show",
                "show detailed options",
                "show you detailed",
                "detailed options",
                "specific models",
                "should i show",
                "გინდათ დეტალურად",
                "გინდათ გაჩვენოთ",
                "მაჩვენო ვარიანტები",
                "ჩამოგიწეროთ ვარიანტები"
            };

            return prompts.Any(value.Contains);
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
