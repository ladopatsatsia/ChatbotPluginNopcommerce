using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Nop.Plugin.Misc.AIChatbot.Defaults;
using Nop.Web.Framework.Mvc.Routing;

namespace Nop.Plugin.Misc.AIChatbot.Infrastructure
{
    public class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder endpointRouteBuilder)
        {
            endpointRouteBuilder.MapControllerRoute(
                name: AIChatbotDefaults.Routes.Configure,
                pattern: "Admin/AIChatbot/Configure",
                defaults: new { controller = "AIChatbot", action = "Configure", area = "Admin" });

            endpointRouteBuilder.MapControllerRoute(
                name: "Plugin.Misc.AIChatbot.Memberships",
                pattern: "Admin/AIChatbot/Memberships",
                defaults: new { controller = "AIChatbot", action = "Memberships", area = "Admin" });

            endpointRouteBuilder.MapControllerRoute(
                name: AIChatbotDefaults.Routes.SendMessage,
                pattern: AIChatbotDefaults.SendMessagePath,
                defaults: new { controller = "Chat", action = "SendMessage" });

            endpointRouteBuilder.MapControllerRoute(
                name: AIChatbotDefaults.Routes.GetHistory,
                pattern: AIChatbotDefaults.GetHistoryPath,
                defaults: new { controller = "Chat", action = "GetHistory" });
        }

        public int Priority => 0;
    }
}
