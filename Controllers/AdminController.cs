using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Plugin.Misc.AIChatbot.Models;
using Nop.Plugin.Misc.AIChatbot.Services;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Web.Framework;
using Nop.Web.Framework.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.Misc.AIChatbot.Controllers
{
    [AuthorizeAdmin]
    [Area(AreaNames.ADMIN)]
    [AutoValidateAntiforgeryToken]
    public class AIChatbotController : BasePluginController
    {
        private readonly ISettingService _settingService;
        private readonly ILanguageService _languageService;
        private readonly ILocalizationService _localizationService;
        private readonly ILicenseValidationService _licenseValidationService;
        private readonly INotificationService _notificationService;

        public AIChatbotController(
            ISettingService settingService,
            ILanguageService languageService,
            ILocalizationService localizationService,
            ILicenseValidationService licenseValidationService,
            INotificationService notificationService)
        {
            _settingService = settingService;
            _languageService = languageService;
            _localizationService = localizationService;
            _licenseValidationService = licenseValidationService;
            _notificationService = notificationService;
        }

        [HttpGet]
        public async Task<IActionResult> Configure()
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();

            if (string.IsNullOrWhiteSpace(settings.InstallationGuid))
            {
                settings.InstallationGuid = Guid.NewGuid().ToString("N");
                await _settingService.SaveSettingAsync(settings);
            }

            if (!string.IsNullOrWhiteSpace(settings.LicenseKey))
            {
                await _licenseValidationService.ValidateAsync();
                settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();
            }

            var model = new ConfigurationModel
            {
                GeminiApiKey = settings.GeminiApiKey,
                BotName = settings.BotName,
                WelcomeMessage = settings.WelcomeMessage,
                ThinkingMessage = settings.ThinkingMessage,
                InputPlaceholder = settings.InputPlaceholder,
                ViewProductButtonText = settings.ViewProductButtonText,
                ConnectionErrorMessage = settings.ConnectionErrorMessage,
                LicenseRequiredMessage = settings.LicenseRequiredMessage,
                LicenseKey = settings.LicenseKey,
                InstallationGuid = settings.InstallationGuid,
                LicensedDomain = settings.LicensedDomain,
                LicenseCustomerName = settings.LicenseCustomerName,
                LicensePlanName = settings.LicensePlanName,
                LicenseStatusId = (int)settings.LicenseStatus,
                LicenseStatusMessage = settings.LicenseStatusMessage,
                SubscriptionExpiresOnUtc = settings.SubscriptionExpiresOnUtc?.ToString("u") ?? "-",
                LastValidatedOnUtc = settings.LastValidatedOnUtc?.ToString("u") ?? "-",
                BuySubscriptionUrl = settings.BuySubscriptionUrl,
                SystemPrompt = settings.SystemPrompt,
                CustomKnowledgeBase = settings.CustomKnowledgeBase,
                EnableAutoLanguageDetection = settings.EnableAutoLanguageDetection,
                ThemeColor = settings.ThemeColor
            };

            await AddLocalesAsync(_languageService, model.Locales, async (locale, languageId) =>
            {
                locale.BotName = await _localizationService.GetLocalizedSettingAsync(settings, x => x.BotName, languageId, 0, false, false);
                locale.WelcomeMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.WelcomeMessage, languageId, 0, false, false);
                locale.ThinkingMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.ThinkingMessage, languageId, 0, false, false);
                locale.InputPlaceholder = await _localizationService.GetLocalizedSettingAsync(settings, x => x.InputPlaceholder, languageId, 0, false, false);
                locale.ViewProductButtonText = await _localizationService.GetLocalizedSettingAsync(settings, x => x.ViewProductButtonText, languageId, 0, false, false);
                locale.ConnectionErrorMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.ConnectionErrorMessage, languageId, 0, false, false);
                locale.LicenseRequiredMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.LicenseRequiredMessage, languageId, 0, false, false);
            });

            return View("~/Plugins/Misc.AIChatbot/Views/Admin/Configuration.cshtml", model);
        }

        [HttpPost]
        public async Task<IActionResult> Configure(ConfigurationModel model)
        {
            if (!ModelState.IsValid)
                return await Configure();

            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();
            settings.GeminiApiKey = model.GeminiApiKey;
            settings.BotName = model.BotName;
            settings.WelcomeMessage = model.WelcomeMessage;
            settings.ThinkingMessage = model.ThinkingMessage;
            settings.InputPlaceholder = model.InputPlaceholder;
            settings.ViewProductButtonText = model.ViewProductButtonText;
            settings.ConnectionErrorMessage = model.ConnectionErrorMessage;
            settings.LicenseRequiredMessage = model.LicenseRequiredMessage;
            settings.LicenseKey = model.LicenseKey?.Trim();
            // BuySubscriptionUrl is not editable
            settings.SystemPrompt = model.SystemPrompt;
            settings.CustomKnowledgeBase = model.CustomKnowledgeBase;
            settings.EnableAutoLanguageDetection = model.EnableAutoLanguageDetection;
            settings.ThemeColor = model.ThemeColor;

            await _settingService.SaveSettingAsync(settings);

            foreach (var localized in model.Locales)
            {
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.BotName, localized.LanguageId, localized.BotName);
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.WelcomeMessage, localized.LanguageId, localized.WelcomeMessage);
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.ThinkingMessage, localized.LanguageId, localized.ThinkingMessage);
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.InputPlaceholder, localized.LanguageId, localized.InputPlaceholder);
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.ViewProductButtonText, localized.LanguageId, localized.ViewProductButtonText);
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.ConnectionErrorMessage, localized.LanguageId, localized.ConnectionErrorMessage);
                await _localizationService.SaveLocalizedSettingAsync(settings, x => x.LicenseRequiredMessage, localized.LanguageId, localized.LicenseRequiredMessage);
            }

            if (!string.IsNullOrWhiteSpace(settings.LicenseKey))
                await _licenseValidationService.ValidateAsync();

            _notificationService.SuccessNotification(await _localizationService.GetResourceAsync("Admin.Plugins.ConfigSaved"));
            return await Configure();
        }

        [HttpPost]
        public async Task<IActionResult> ValidateLicense(ConfigurationModel model)
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();
            settings.LicenseKey = model.LicenseKey?.Trim();
            await _settingService.SaveSettingAsync(settings);

            var result = await _licenseValidationService.ValidateAsync();

            if (result.Status == PluginLicenseStatus.Active)
                _notificationService.SuccessNotification($"License validated successfully. Active until {result.ExpiresOnUtc:u}");
            else
                _notificationService.ErrorNotification(result.Message);

            return RedirectToAction(nameof(Configure));
        }

        [HttpGet]
        public IActionResult Memberships()
        {
            _notificationService.WarningNotification("Membership plans were replaced by plugin licensing. Use the license section on the chatbot configuration page.");
            return RedirectToAction(nameof(Configure));
        }
    }
}
