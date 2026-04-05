using System;
using System.Threading.Tasks;
using Nop.Plugin.Misc.AIChatbot.Domain;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public interface ILicenseValidationService
    {
        Task<LicenseValidationResult> ValidateAsync(bool persistResult = true);
    }

    public class LicenseValidationResult
    {
        public PluginLicenseStatus Status { get; set; }
        public string Message { get; set; }
        public string LicensedDomain { get; set; }
        public string CustomerName { get; set; }
        public string PlanName { get; set; }
        public DateTime? ExpiresOnUtc { get; set; }
    }
}
