using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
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
        private const int MaxHistoryPerCustomer = 50;
        private const int MaxTrackedCustomers = 5000;

        private readonly IGeminiService _geminiService;
        private readonly ILicenseAccessService _licenseAccessService;
        private readonly IWorkContext _workContext;

        /// <summary>
        /// In-memory per-customer conversation history. Not persisted — cleared on app restart or app pool recycle.
        /// For durable history, consider persisting to a database table or distributed cache.
        /// </summary>
        private static readonly ConcurrentDictionary<Guid, List<ChatMessageDto>> _tempHistory = new();

        public ChatController(IGeminiService geminiService, ILicenseAccessService licenseAccessService, IWorkContext workContext)
        {
            _geminiService = geminiService;
            _licenseAccessService = licenseAccessService;
            _workContext = workContext;
        }

        /// <remarks>
        /// [IgnoreAntiforgeryToken] is intentional: this endpoint is called from a widget script
        /// that cannot easily inject an antiforgery token into the request headers.
        /// </remarks>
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

            // Evict oldest entries if we've exceeded the max tracked customers
            if (_tempHistory.Count > MaxTrackedCustomers)
            {
                var keysToRemove = _tempHistory.Keys.Take(_tempHistory.Count - MaxTrackedCustomers + 1);
                foreach (var key in keysToRemove)
                    _tempHistory.TryRemove(key, out _);
            }

            var history = _tempHistory.GetOrAdd(customerGuid, _ => new List<ChatMessageDto>());

            // 1. Get Response from Gemini
            List<ChatMessageDto> historyCopy;
            lock (history)
            {
                historyCopy = history.ToList();
            }

            var result = await _geminiService.GetChatResponseAsync(message, historyCopy);
            var responseText = result.ResponseText ?? string.Empty;
            var success = result.Success;

            // 2. Save to History (Memory) with size cap
            lock (history)
            {
                history.Add(new ChatMessageDto { Role = "user", Content = message });
                history.Add(new ChatMessageDto { Role = "model", Content = responseText });

                // Trim history to avoid unbounded memory growth
                while (history.Count > MaxHistoryPerCustomer)
                    history.RemoveAt(0);
            }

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
                return Json(new { success = true, history = Array.Empty<ChatMessageDto>() });

            List<ChatMessageDto> historyCopy;
            lock (history)
            {
                historyCopy = history.ToList();
            }

            return Json(new { success = true, history = historyCopy });
        }
    }
}
