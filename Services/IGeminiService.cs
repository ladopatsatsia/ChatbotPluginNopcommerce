using System.Collections.Generic;
using System.Threading.Tasks;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public interface IGeminiService
    {
        /// <summary>
        /// Sends a message string to Gemini and gets a response.
        /// </summary>
        Task<ChatReplyResult> GetChatResponseAsync(string userMessage, List<ChatMessageDto> history);
    }

    public class ChatMessageDto
    {
        public string Role { get; set; } // "user" or "model"
        public string Content { get; set; }
    }

    public class ChatReplyResult
    {
        public bool Success { get; set; }
        public string ResponseText { get; set; }
        public string Error { get; set; }
        public IList<RecommendedProductDto> Products { get; set; } = new List<RecommendedProductDto>();
    }
}
