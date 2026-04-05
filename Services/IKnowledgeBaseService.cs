using System.Threading.Tasks;
using System.Collections.Generic;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public interface IKnowledgeBaseService
    {
        /// <summary>
        /// Fetches context from the store (Products, Documentation) based on user query.
        /// </summary>
        Task<StoreContextResult> GetStoreContextAsync(string userMessage, IList<ChatMessageDto> history = null);
    }

    public class StoreContextResult
    {
        public string ContextText { get; set; }
        public IList<RecommendedProductDto> RecommendedProducts { get; set; } = new List<RecommendedProductDto>();
    }

    public class RecommendedProductDto
    {
        public string Name { get; set; }
        public string Price { get; set; }
        public string Description { get; set; }
        public string Url { get; set; }
    }
}
