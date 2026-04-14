using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core.Infrastructure;
using Nop.Plugin.Misc.AIChatbot.Services;
using Nop.Web.Framework.Infrastructure.Extensions;

namespace Nop.Plugin.Misc.AIChatbot.Infrastructure
{
    public class NopStartup : INopStartup
    {
        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            // Register a named HttpClient for the Gemini API with sensible defaults
            services.AddHttpClient("GeminiApi", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(60);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
            });

            // Register AI Services
            services.AddScoped<IGeminiService, GeminiService>();
            services.AddScoped<IKnowledgeBaseService, KnowledgeBaseService>();
            services.AddScoped<ILicenseValidationService, LicenseValidationService>();
            services.AddScoped<ILicenseAccessService, LicenseAccessService>();
        }

        public void Configure(IApplicationBuilder application)
        {
            // No custom middleware required
        }

        public int Order => 10;
    }
}
