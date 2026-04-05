using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Plugin.Misc.AIChatbot.Services;
using Nop.Web.Framework.Controllers;

namespace Nop.Plugin.Misc.AIChatbot.Controllers
{
    public class ChatController : BasePluginController
    {
        private readonly IGeminiService _geminiService;
        private readonly ILicenseAccessService _licenseAccessService;
        private readonly IWorkContext _workContext;
        // In a real nopCommerce plugin, we'd use IRepository<ChatSession> with migrations.
        // For this demo, I will use a simple in-memory session or assume a service exists.
        private static readonly Dictionary<Guid, List<ChatMessageDto>> _tempHistory = new();

        public ChatController(IGeminiService geminiService, ILicenseAccessService licenseAccessService, IWorkContext workContext)
        {
            _geminiService = geminiService;
            _licenseAccessService = licenseAccessService;
            _workContext = workContext;
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return Json(new { success = false, error = "Empty message" });

            var access = await _licenseAccessService.CheckChatbotAccessAsync();
            if (!access.HasAccess)
                return Json(new { success = false, error = access.Message });

            var customer = await _workContext.GetCurrentCustomerAsync();
            var customerGuid = customer.CustomerGuid;

            if (!_tempHistory.ContainsKey(customerGuid))
                _tempHistory[customerGuid] = new List<ChatMessageDto>();

            var history = _tempHistory[customerGuid];

            // 1. Get Response from Gemini
            var result = await _geminiService.GetChatResponseAsync(message, history);
            var responseText = result.ResponseText ?? string.Empty;
            var success = result.Success;

            // 2. Save to History (Memory)
            history.Add(new ChatMessageDto { Role = "user", Content = message });
            history.Add(new ChatMessageDto { Role = "model", Content = responseText });

            return Json(new
            {
                success,
                response = responseText,
                products = result.Products,
                error = success ? null : (result.Error ?? responseText)
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetHistory()
        {
            var customer = await _workContext.GetCurrentCustomerAsync();
            var customerGuid = customer.CustomerGuid;

            if (!_tempHistory.TryGetValue(customerGuid, out var history))
                history = new List<ChatMessageDto>();

            return Json(new { success = true, history });
        }
    }
}
