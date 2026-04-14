using System;
using System.Threading.Tasks;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Core;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public class LicenseAccessService : ILicenseAccessService
    {
        /// <summary>
        /// Re-validate the license against the remote API at most once every 10 minutes.
        /// Between validations, rely on the persisted status in settings.
        /// </summary>
        private static readonly TimeSpan RevalidationInterval = TimeSpan.FromMinutes(10);

        private readonly ILicenseValidationService _licenseValidationService;
        private readonly ILocalizationService _localizationService;
        private readonly ISettingService _settingService;
        private readonly IStoreContext _storeContext;
        private readonly IWorkContext _workContext;

        public LicenseAccessService(
            ILicenseValidationService licenseValidationService,
            ILocalizationService localizationService,
            ISettingService settingService,
            IStoreContext storeContext,
            IWorkContext workContext)
        {
            _licenseValidationService = licenseValidationService;
            _localizationService = localizationService;
            _settingService = settingService;
            _storeContext = storeContext;
            _workContext = workContext;
        }

        public async Task<(bool HasAccess, string Message)> CheckChatbotAccessAsync()
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();

            // If the license was recently validated and is active, skip the remote API call
            var needsRevalidation = settings.LicenseStatus != PluginLicenseStatus.Active
                || !settings.LastValidatedOnUtc.HasValue
                || (DateTime.UtcNow - settings.LastValidatedOnUtc.Value) > RevalidationInterval;

            if (needsRevalidation)
            {
                var validation = await _licenseValidationService.ValidateAsync();
                if (validation.Status == PluginLicenseStatus.Active)
                    return (true, string.Empty);

                var store = await _storeContext.GetCurrentStoreAsync();
                var language = await _workContext.GetWorkingLanguageAsync();
                var baseMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.LicenseRequiredMessage, language.Id, store.Id);
                var message = string.IsNullOrWhiteSpace(validation.Message) ? baseMessage : $"{baseMessage} {validation.Message}".Trim();

                return (false, message);
            }

            // Active and recently validated
            return (true, string.Empty);
        }
    }
}
