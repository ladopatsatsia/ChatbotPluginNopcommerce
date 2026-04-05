using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Nop.Plugin.Misc.AIChatbot.Defaults;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Plugin.Misc.AIChatbot.Models;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Core;
using Nop.Web.Framework.Components;

namespace Nop.Plugin.Misc.AIChatbot.Components
{
    public class AIChatbotWidgetViewComponent : NopViewComponent
    {
        private readonly ISettingService _settingService;
        private readonly ILocalizationService _localizationService;
        private readonly IStoreContext _storeContext;
        private readonly IWorkContext _workContext;

        public AIChatbotWidgetViewComponent(
            ISettingService settingService,
            ILocalizationService localizationService,
            IStoreContext storeContext,
            IWorkContext workContext)
        {
            _settingService = settingService;
            _localizationService = localizationService;
            _storeContext = storeContext;
            _workContext = workContext;
        }

        public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();
            var store = await _storeContext.GetCurrentStoreAsync();
            var language = await _workContext.GetWorkingLanguageAsync();

            var model = new PublicWidgetModel
            {
                BotName = await _localizationService.GetLocalizedSettingAsync(settings, x => x.BotName, language.Id, store.Id),
                WelcomeMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.WelcomeMessage, language.Id, store.Id),
                ThinkingMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.ThinkingMessage, language.Id, store.Id),
                InputPlaceholder = await _localizationService.GetLocalizedSettingAsync(settings, x => x.InputPlaceholder, language.Id, store.Id),
                ViewProductButtonText = await _localizationService.GetLocalizedSettingAsync(settings, x => x.ViewProductButtonText, language.Id, store.Id),
                ConnectionErrorMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.ConnectionErrorMessage, language.Id, store.Id),
                LicenseRequiredMessage = await _localizationService.GetLocalizedSettingAsync(settings, x => x.LicenseRequiredMessage, language.Id, store.Id),
                ThemeColor = settings.ThemeColor,
                ChatEndpoint = "/" + AIChatbotDefaults.SendMessagePath,
                HistoryEndpoint = "/" + AIChatbotDefaults.GetHistoryPath
            };

            return View("~/Plugins/Misc.AIChatbot/Views/Chat/PublicWidget.cshtml", model);
        }
    }
}
