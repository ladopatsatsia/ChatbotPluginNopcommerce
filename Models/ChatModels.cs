using Nop.Web.Framework.Models;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Nop.Plugin.Misc.AIChatbot.Domain;

namespace Nop.Plugin.Misc.AIChatbot.Models
{
    public record ConfigurationModel : BaseNopModel, ILocalizedModel<ConfigurationLocalizedModel>
    {
        public ConfigurationModel()
        {
            Locales = new List<ConfigurationLocalizedModel>();
        }

        public string GeminiApiKey { get; set; }
        public string BotName { get; set; }
        public string WelcomeMessage { get; set; }
        public string ThinkingMessage { get; set; }
        public string InputPlaceholder { get; set; }
        public string ViewProductButtonText { get; set; }
        public string ConnectionErrorMessage { get; set; }
        public string LicenseRequiredMessage { get; set; }
        public string LicenseKey { get; set; }
        public string InstallationGuid { get; set; }
        public string LicensedDomain { get; set; }
        public string LicenseCustomerName { get; set; }
        public string LicensePlanName { get; set; }
        public int LicenseStatusId { get; set; }
        public string LicenseStatusMessage { get; set; }
        public string SubscriptionExpiresOnUtc { get; set; }
        public string LastValidatedOnUtc { get; set; }
        public string BuySubscriptionUrl { get; set; }
        public string SystemPrompt { get; set; }
        public string CustomKnowledgeBase { get; set; }
        public bool EnableAutoLanguageDetection { get; set; }
        public string ThemeColor { get; set; }
        public IList<ConfigurationLocalizedModel> Locales { get; set; }
    }

    public record PublicWidgetModel : BaseNopModel
    {
        public string BotName { get; set; }
        public string WelcomeMessage { get; set; }
        public string ThinkingMessage { get; set; }
        public string InputPlaceholder { get; set; }
        public string ViewProductButtonText { get; set; }
        public string ConnectionErrorMessage { get; set; }
        public string LicenseRequiredMessage { get; set; }
        public string ThemeColor { get; set; }
        public string ChatEndpoint { get; set; }
        public string HistoryEndpoint { get; set; }
    }

    public record ConfigurationLocalizedModel : ILocalizedLocaleModel
    {
        public int LanguageId { get; set; }
        public string BotName { get; set; }
        public string WelcomeMessage { get; set; }
        public string ThinkingMessage { get; set; }
        public string InputPlaceholder { get; set; }
        public string ViewProductButtonText { get; set; }
        public string ConnectionErrorMessage { get; set; }
        public string LicenseRequiredMessage { get; set; }
    }
}
