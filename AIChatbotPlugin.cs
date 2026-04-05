using System.Collections.Generic;
using System;
using System.Threading.Tasks;
using Nop.Core;
using Nop.Plugin.Misc.AIChatbot.Components;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Services.Cms;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Web.Framework.Infrastructure;

namespace Nop.Plugin.Misc.AIChatbot
{
    public class AIChatbotPlugin : BasePlugin, IWidgetPlugin
    {
        private readonly ISettingService _settingService;
        private readonly ILocalizationService _localizationService;
        private readonly IWebHelper _webHelper;

        public AIChatbotPlugin(
            ISettingService settingService,
            ILocalizationService localizationService,
            IWebHelper webHelper)
        {
            _settingService = settingService;
            _localizationService = localizationService;
            _webHelper = webHelper;
        }

        public bool HideInWidgetList => false;

        public Task<IList<string>> GetWidgetZonesAsync()
        {
            return Task.FromResult<IList<string>>(new List<string> { PublicWidgetZones.BodyEndHtmlTagBefore });
        }

        public Type GetWidgetViewComponent(string widgetZone)
        {
            if (widgetZone.Equals(PublicWidgetZones.BodyEndHtmlTagBefore))
                return typeof(AIChatbotWidgetViewComponent);

            return null;
        }

        public override string GetConfigurationPageUrl()
        {
            return _webHelper.GetStoreLocation() + "Admin/AIChatbot/Configure";
        }

        public override async Task InstallAsync()
        {
            // Default settings
            var settings = new AIChatbotSettings
            {
                BotName = "AI Assistant",
                WelcomeMessage = "Hello! How can I help you today?",
                ThinkingMessage = "AI Assistant is thinking...",
                InputPlaceholder = "Type your message...",
                ViewProductButtonText = "View product",
                ConnectionErrorMessage = "Failed to reach the AI server.",
                LicenseRequiredMessage = "This AI assistant is unavailable until the plugin subscription is activated.",
                LicenseStatus = PluginLicenseStatus.Missing,
                LicenseStatusMessage = "No active subscription found.",
                InstallationGuid = Guid.NewGuid().ToString("N"),
                BuySubscriptionUrl = "https://growfy.lemonsqueezy.com/checkout/buy/5475086f-ae1c-44ad-8ae8-f5752498b1dc",
                ThemeColor = "#2563eb",
                EnableAutoLanguageDetection = true
            };
            await _settingService.SaveSettingAsync(settings);

            // Adding localizations
            await _localizationService.AddOrUpdateLocaleResourceAsync(new Dictionary<string, string>
            {
                { "Plugins.Misc.AIChatbot.Configuration", "AI Chatbot Configuration" },
                { "Plugins.Misc.AIChatbot.GeminiApiKey", "Gemini API Key" },
                { "Plugins.Misc.AIChatbot.BotName", "Chatbot Name" },
                { "Plugins.Misc.AIChatbot.WelcomeMessage", "Welcome Message (Initial)" },
                { "Plugins.Misc.AIChatbot.SystemPrompt", "System Instructions (Personality)" },
                { "Plugins.Misc.AIChatbot.LearningDocs", "Custom Knowledge Base (Raw Text)" },
                { "Plugins.Misc.AIChatbot.ThemeColor", "Theme Color (Hex)" }
            });

            await base.InstallAsync();
        }

        public override async Task UninstallAsync()
        {
            await _settingService.DeleteSettingAsync<AIChatbotSettings>();
            await base.UninstallAsync();
        }
    }
}
