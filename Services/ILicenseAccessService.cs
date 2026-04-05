using System.Threading.Tasks;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public interface ILicenseAccessService
    {
        Task<(bool HasAccess, string Message)> CheckChatbotAccessAsync();
    }
}
