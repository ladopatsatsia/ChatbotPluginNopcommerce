using Nop.Core.Configuration;

namespace Nop.Plugin.Misc.AIChatbot.Domain
{
    public class AIChatbotSettings : ISettings
    {
        public string GeminiApiKey { get; set; }
        public string BotName { get; set; } = "AI Assistant";
        public string WelcomeMessage { get; set; } = "Hello! How can I help you today?";
        public string ThinkingMessage { get; set; } = "AI Assistant is thinking...";
        public string InputPlaceholder { get; set; } = "Type your message...";
        public string ViewProductButtonText { get; set; } = "View product";
        public string ConnectionErrorMessage { get; set; } = "Failed to reach the AI server.";
        public string LicenseRequiredMessage { get; set; } = "This AI assistant is unavailable until the plugin subscription is activated.";
        public string LicenseKey { get; set; }
        public string InstallationGuid { get; set; }
        public string LicensedDomain { get; set; }
        public string LicenseCustomerName { get; set; }
        public string LicensePlanName { get; set; }
        public PluginLicenseStatus LicenseStatus { get; set; } = PluginLicenseStatus.Missing;
        public string LicenseStatusMessage { get; set; } = "No active subscription found.";
        public System.DateTime? SubscriptionExpiresOnUtc { get; set; }
        public System.DateTime? LastValidatedOnUtc { get; set; }
        public string BuySubscriptionUrl { get; set; } = "https://growfy.lemonsqueezy.com/checkout/buy/5475086f-ae1c-44ad-8ae8-f5752498b1dc";
        public string SystemPrompt { get; set; } = "You are a helpful assistant for this e-commerce store. Answer questions about products, shipping, and store policies.";
        public bool EnableAutoLanguageDetection { get; set; } = true;
        public string CustomKnowledgeBase { get; set; }
        public string ThemeColor { get; set; } = "#2563eb";
    }
}
