using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Nop.Core;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Services.Configuration;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public class LicenseValidationService : ILicenseValidationService
    {
        private readonly ISettingService _settingService;
        private readonly IStoreContext _storeContext;
        private readonly IHttpClientFactory _httpClientFactory;

        public LicenseValidationService(ISettingService settingService, IStoreContext storeContext, IHttpClientFactory httpClientFactory)
        {
            _settingService = settingService;
            _storeContext = storeContext;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<LicenseValidationResult> ValidateAsync(bool persistResult = true)
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();
            var result = await ValidateInternalAsync(settings);

            if (persistResult)
            {
                settings.LicenseStatus = result.Status;
                settings.LicenseStatusMessage = result.Message;
                settings.LicensedDomain = result.LicensedDomain;
                settings.LicenseCustomerName = result.CustomerName;
                settings.LicensePlanName = result.PlanName;
                settings.SubscriptionExpiresOnUtc = result.ExpiresOnUtc;
                settings.LastValidatedOnUtc = DateTime.UtcNow;
                await _settingService.SaveSettingAsync(settings);
            }

            return result;
        }

        private async Task<LicenseValidationResult> ValidateInternalAsync(AIChatbotSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.LicenseKey))
            {
                return new LicenseValidationResult
                {
                    Status = PluginLicenseStatus.Missing,
                    Message = "No license key provided."
                };
            }

            var currentStore = await _storeContext.GetCurrentStoreAsync();
            var currentHost = NormalizeHost(currentStore?.Url);

            try
            {
                // Lemon Squeezy API expects form url encoded data
                var requestContent = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("license_key", settings.LicenseKey.Trim()),
                    new KeyValuePair<string, string>("instance_name", currentHost)
                });

                var client = _httpClientFactory.CreateClient();
                var response = await client.PostAsync("https://api.lemonsqueezy.com/v1/licenses/validate", requestContent);
                
                var responseJson = await response.Content.ReadAsStringAsync();
                var payload = JsonSerializer.Deserialize<LemonSqueezyValResponse>(responseJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (payload == null)
                {
                    return new LicenseValidationResult
                    {
                        Status = PluginLicenseStatus.Invalid,
                        Message = "Empty response from licensing server."
                    };
                }

                if (!payload.Valid)
                {
                    // e.g. "inactive", "expired", or invalid key format
                    var errorMsg = string.IsNullOrWhiteSpace(payload.Error) ? "License is invalid or expired." : payload.Error;
                    
                    if (errorMsg.IndexOf("inactive", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return await TryActivateAsync(client, requestContent, currentHost);
                    }

                    return new LicenseValidationResult
                    {
                        Status = errorMsg.Contains("expired", StringComparison.OrdinalIgnoreCase) 
                                 ? PluginLicenseStatus.Expired 
                                 : PluginLicenseStatus.Invalid,
                        Message = errorMsg
                    };
                }

                // If valid == true, we inspect the license_key status
                var lk = payload.License_Key;
                if (lk == null)
                {
                    return new LicenseValidationResult
                    {
                        Status = PluginLicenseStatus.Invalid,
                        Message = "License details missing from response."
                    };
                }

                var status = PluginLicenseStatus.Active;
                if (lk.Status.Equals("expired", StringComparison.OrdinalIgnoreCase))
                    status = PluginLicenseStatus.Expired;
                else if (lk.Status.Equals("inactive", StringComparison.OrdinalIgnoreCase))
                {
                    return await TryActivateAsync(client, requestContent, currentHost);
                }

                DateTime? expiresAt = null;
                if (DateTime.TryParse(lk.Expires_At, out var exp))
                    expiresAt = exp.ToUniversalTime();

                return new LicenseValidationResult
                {
                    Status = status,
                    Message = status == PluginLicenseStatus.Active ? "License is valid." : $"License status: {lk.Status}",
                    LicensedDomain = currentHost, // The domain we just passed as instance
                    CustomerName = payload.Meta?.Customer_Name ?? "-",
                    PlanName = "Lemon Squeezy Token", // Can be dynamic if Lemon Squeezy includes product name
                    ExpiresOnUtc = expiresAt
                };
            }
            catch (Exception ex)
            {
                return new LicenseValidationResult
                {
                    Status = PluginLicenseStatus.Invalid,
                    Message = $"Validation request failed: {ex.Message}"
                };
            }
        }

        private async Task<LicenseValidationResult> TryActivateAsync(HttpClient client, HttpContent requestContent, string currentHost)
        {
            try
            {
                var response = await client.PostAsync("https://api.lemonsqueezy.com/v1/licenses/activate", requestContent);
                var responseJson = await response.Content.ReadAsStringAsync();
                
                var payload = JsonSerializer.Deserialize<LemonSqueezyActResponse>(responseJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (payload != null && payload.Activated)
                {
                    var lk = payload.License_Key;
                    DateTime? expiresAt = null;
                    if (lk != null && DateTime.TryParse(lk.Expires_At, out var exp))
                        expiresAt = exp.ToUniversalTime();

                    return new LicenseValidationResult
                    {
                        Status = PluginLicenseStatus.Active,
                        Message = "License successfully activated!",
                        LicensedDomain = currentHost,
                        CustomerName = payload.Meta?.Customer_Name ?? "-",
                        PlanName = "Lemon Squeezy Token",
                        ExpiresOnUtc = expiresAt
                    };
                }

                return new LicenseValidationResult
                {
                    Status = PluginLicenseStatus.Invalid,
                    Message = payload?.Error ?? "Failed to activate license."
                };
            }
            catch (Exception ex)
            {
                return new LicenseValidationResult
                {
                    Status = PluginLicenseStatus.Invalid,
                    Message = $"Activation failed: {ex.Message}"
                };
            }
        }

        private static string NormalizeHost(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
                return uri.Host.Trim().ToLowerInvariant();

            return value.Replace("https://", string.Empty)
                .Replace("http://", string.Empty)
                .Trim('/')
                .Trim()
                .ToLowerInvariant();
        }

        // Models to deserialize LemonSqueezy JSON
        private class LemonSqueezyValResponse
        {
            public bool Valid { get; set; }
            public string Error { get; set; }
            public LsLicenseKey License_Key { get; set; }
            public LsMeta Meta { get; set; }
        }

        private class LemonSqueezyActResponse
        {
            public bool Activated { get; set; }
            public string Error { get; set; }
            public LsLicenseKey License_Key { get; set; }
            public LsMeta Meta { get; set; }
        }

        private class LsLicenseKey
        {
            public string Status { get; set; }
            public string Expires_At { get; set; }
        }

        private class LsMeta
        {
            public string Customer_Name { get; set; }
        }
    }
}
