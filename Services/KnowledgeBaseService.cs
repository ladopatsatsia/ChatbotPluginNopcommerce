using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Topics;
using Nop.Plugin.Misc.AIChatbot.Domain;
using Nop.Services.Catalog;
using Nop.Services.Configuration;
using Nop.Services.Seo;
using Nop.Services.Topics;

namespace Nop.Plugin.Misc.AIChatbot.Services
{
    public class KnowledgeBaseService : IKnowledgeBaseService       
    {
        private const int MaxProductsInContext = 8;
        private const int MaxTopicsInContext = 5;

        private static readonly Regex HtmlTagRegex = new(@"<.*?>", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
        private static readonly Regex PriceRangeRegex = new(@"(?<min>\d+[.,]?\d*)\s*(ლ|lari|gel)?\s*[-–]\s*(?<max>\d+[.,]?\d*)", RegexOptions.Compiled);
        private static readonly Regex MaxPriceRegex = new(@"(?<value>\d+[.,]?\d*)\s*(ლ|lari|gel)?\s*(მდე|ჩათვლით|ზე ნაკლებ|under|below|less than|max)", RegexOptions.Compiled);
        private static readonly Regex MinPriceRegex = new(@"(over|above|from|starting at|მეტი|ზემოთ|დან)\s*(?<value>\d+[.,]?\d*)", RegexOptions.Compiled);

        /// <summary>
        /// Common stop words filtered out of token matching to prevent false positives.
        /// E.g. "I need a new phone case" should not match products containing "new" or "need".
        /// </summary>
        private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "are", "but", "not", "you", "all", "can", "had",
            "her", "was", "one", "our", "out", "has", "have", "been", "some", "them",
            "than", "its", "over", "such", "that", "this", "with", "will", "each",
            "from", "they", "would", "there", "their", "what", "about", "which",
            "when", "make", "like", "how", "could", "into", "then", "also",
            "any", "very", "just", "may", "new", "need", "want", "get", "got",
            "let", "here", "more", "does", "did", "who", "where", "why",
            "show", "give", "look", "find", "tell", "good", "best", "much",
            "really", "please", "help", "looking", "something", "anything"
        };

        private readonly ICategoryService _categoryService;
        private readonly IManufacturerService _manufacturerService;
        private readonly IPriceCalculationService _priceCalculationService;
        private readonly IProductService _productService;
        private readonly ISettingService _settingService;
        private readonly ISpecificationAttributeService _specificationAttributeService;
        private readonly IStoreContext _storeContext;
        private readonly ITopicService _topicService;
        private readonly IUrlRecordService _urlRecordService;
        private readonly IWorkContext _workContext;

        public KnowledgeBaseService(
            ICategoryService categoryService,
            IManufacturerService manufacturerService,
            IPriceCalculationService priceCalculationService,
            IProductService productService,
            ISettingService settingService,
            ISpecificationAttributeService specificationAttributeService,
            IStoreContext storeContext,
            ITopicService topicService,
            IUrlRecordService urlRecordService,
            IWorkContext workContext)
        {
            _categoryService = categoryService;
            _manufacturerService = manufacturerService;
            _priceCalculationService = priceCalculationService;
            _productService = productService;
            _settingService = settingService;
            _specificationAttributeService = specificationAttributeService;
            _storeContext = storeContext;
            _topicService = topicService;
            _urlRecordService = urlRecordService;
            _workContext = workContext;
        }

        public async Task<StoreContextResult> GetStoreContextAsync(string userMessage, IList<ChatMessageDto> history = null)
        {
            var settings = await _settingService.LoadSettingAsync<AIChatbotSettings>();
            var currentStore = await _storeContext.GetCurrentStoreAsync();
            var currentCustomer = await _workContext.GetCurrentCustomerAsync();

            // Use only current message for DB product search to avoid noisy false matches.
            // History context is only used for preference extraction (budget, intent, etc.)
            var searchQuery = userMessage?.Trim() ?? string.Empty;
            var preferenceContext = BuildPreferenceContext(userMessage, history);
            var preference = ExtractPreferenceProfile(preferenceContext);

            var contextBuilder = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(settings.CustomKnowledgeBase))
            {
                contextBuilder.AppendLine("---- BEGIN CUSTOM DOCUMENTATION ----");
                contextBuilder.AppendLine(settings.CustomKnowledgeBase);
                contextBuilder.AppendLine("---- END CUSTOM DOCUMENTATION ----");
            }

            AppendPreferenceSummary(contextBuilder, preference);

            var relevantTopics = await GetRelevantTopicsAsync(currentStore.Id, searchQuery);
            AppendTopics(contextBuilder, relevantTopics);

            // Pass the already-resolved store and customer to avoid redundant service calls per product
            var relevantProducts = await GetRelevantProductsAsync(searchQuery, currentStore.Id, currentCustomer, preference, currentStore);
            AppendProductMatches(contextBuilder, relevantProducts);

            contextBuilder.AppendLine("---- RESPONSE RULES ----");
            contextBuilder.AppendLine("- First understand what the customer is actually trying to buy or solve.");
            contextBuilder.AppendLine("- Recommend the most relevant products from the store context and explain why they fit.");
            contextBuilder.AppendLine("- Respect budget, premium, category, brand, and use-case signals whenever they appear.");
            contextBuilder.AppendLine("- If delivery, returns, payment, or policies are asked, use topic/store documentation before guessing.");
            contextBuilder.AppendLine("- If the request needs human confirmation, say so clearly and suggest contacting the operator.");
            contextBuilder.AppendLine("- Never invent product specs, prices, stock, or policies that are not present in the store context.");

            return new StoreContextResult
            {
                ContextText = contextBuilder.ToString(),
                RecommendedProducts = relevantProducts
                    .Take(4)
                    .Select(match => new RecommendedProductDto
                    {
                        Name = match.Product.Name,
                        Price = match.Product.CallForPrice
                            ? "Call for price"
                            : (match.FinalPrice?.ToString("0.##", CultureInfo.InvariantCulture) ?? match.Product.Price.ToString("0.##", CultureInfo.InvariantCulture)),
                        Description = BuildCardDescription(match),
                        Url = match.Url
                    })
                    .Where(product => !string.IsNullOrWhiteSpace(product.Name) && !string.IsNullOrWhiteSpace(product.Url))
                    .ToList()
            };
        }

        private async Task<IList<ProductMatchResult>> GetRelevantProductsAsync(
            string searchQuery, int storeId, Customer customer, PreferenceProfile preference, Nop.Core.Domain.Stores.Store currentStore)
        {
            var allCategories = await _categoryService.GetAllCategoriesAsync(storeId, showHidden: false);
            var allManufacturers = await _manufacturerService.GetAllManufacturersAsync(storeId: storeId, showHidden: false, pageSize: 500);

            var matchedCategoryIds = allCategories
                .Where(category => MatchesUserNeed(category.Name, searchQuery) || MatchesUserNeed(category.Description, searchQuery))
                .Take(3)
                .Select(c => c.Id)
                .ToList();

            var matchedManufacturerIds = allManufacturers
                .Where(manufacturer => MatchesUserNeed(manufacturer.Name, searchQuery) || MatchesUserNeed(manufacturer.Description, searchQuery))
                .Take(3)
                .Select(m => m.Id)
                .ToList();

            var candidateProducts = new Dictionary<int, Product>();

            void AddProducts(IEnumerable<Product> products)
            {
                foreach (var product in products)
                    candidateProducts.TryAdd(product.Id, product);
            }

            // Primary keyword search (broad)
            var keywordResults = await _productService.SearchProductsAsync(
                keywords: searchQuery,
                searchDescriptions: true,
                searchManufacturerPartNumber: true,
                searchProductTags: true,
                visibleIndividuallyOnly: true,
                storeId: storeId,
                showHidden: false,
                pageSize: 16);
            AddProducts(keywordResults);

            // Category-filtered search (single call with all matched category IDs)
            if (matchedCategoryIds.Any())
            {
                var categoryResults = await _productService.SearchProductsAsync(
                    keywords: searchQuery,
                    categoryIds: matchedCategoryIds,
                    searchDescriptions: true,
                    visibleIndividuallyOnly: true,
                    storeId: storeId,
                    showHidden: false,
                    pageSize: 10);
                AddProducts(categoryResults);
            }

            // Manufacturer-filtered search (single call with all matched manufacturer IDs)
            if (matchedManufacturerIds.Any())
            {
                var manufacturerResults = await _productService.SearchProductsAsync(
                    keywords: searchQuery,
                    manufacturerIds: matchedManufacturerIds,
                    searchDescriptions: true,
                    visibleIndividuallyOnly: true,
                    storeId: storeId,
                    showHidden: false,
                    pageSize: 10);
                AddProducts(manufacturerResults);
            }

            // Fallback: if no matches at all, get popular products
            if (!candidateProducts.Any())
            {
                var fallbackResults = await _productService.SearchProductsAsync(
                    visibleIndividuallyOnly: true,
                    storeId: storeId,
                    showHidden: false,
                    pageSize: 10);
                AddProducts(fallbackResults);
            }

            var matchResults = new List<ProductMatchResult>();

            foreach (var product in candidateProducts.Values.Take(20))
            {
                // Pass the already-resolved store — avoids N redundant GetCurrentStoreAsync() calls
                var match = await BuildProductMatchResultAsync(product, customer, storeId, searchQuery, preference, currentStore);
                // Only include products with a positive score; the fallback DB search handles empty result sets
                if (match.Score > 0)
                    matchResults.Add(match);
            }

            // If scoring filtered everything out (e.g. fallback products), include the top candidates anyway
            if (!matchResults.Any())
            {
                foreach (var product in candidateProducts.Values.Take(MaxProductsInContext))
                {
                    var match = await BuildProductMatchResultAsync(product, customer, storeId, searchQuery, preference, currentStore);
                    matchResults.Add(match);
                }
            }

            return matchResults
                .OrderByDescending(match => match.Score)
                .ThenBy(match => match.FinalPrice ?? decimal.MaxValue)
                .Take(MaxProductsInContext)
                .ToList();
        }

        /// <param name="currentStore">Pre-resolved store — passed in to avoid redundant GetCurrentStoreAsync() calls per product.</param>
        private async Task<ProductMatchResult> BuildProductMatchResultAsync(
            Product product, Customer customer, int storeId, string searchQuery, PreferenceProfile preference,
            Nop.Core.Domain.Stores.Store currentStore)
        {
            var match = new ProductMatchResult
            {
                Product = product,
                Reasons = new List<string>(),
                Score = 0
            };

            var categoryMappings = await _categoryService.GetProductCategoriesByProductIdAsync(product.Id);
            var categories = categoryMappings.Any()
                ? await _categoryService.GetCategoriesByIdsAsync(categoryMappings.Select(mapping => mapping.CategoryId).Distinct().ToArray())
                : Array.Empty<Category>();

            var manufacturerMappings = await _manufacturerService.GetProductManufacturersByProductIdAsync(product.Id);
            var manufacturers = manufacturerMappings.Any()
                ? await _manufacturerService.GetManufacturersByIdsAsync(manufacturerMappings.Select(mapping => mapping.ManufacturerId).Distinct().ToArray())
                : Array.Empty<Manufacturer>();

            var specMappings = await _specificationAttributeService.GetProductSpecificationAttributesAsync(productId: product.Id, showOnProductPage: true);
            var specOptions = specMappings.Any()
                ? await _specificationAttributeService.GetSpecificationAttributeOptionsByIdsAsync(specMappings.Select(mapping => mapping.SpecificationAttributeOptionId).Distinct().ToArray())
                : Array.Empty<SpecificationAttributeOption>();

            var specificationAttributes = specOptions.Any()
                ? await _specificationAttributeService.GetSpecificationAttributeByIdsAsync(specOptions.Select(option => option.SpecificationAttributeId).Distinct().ToArray())
                : Array.Empty<SpecificationAttribute>();

            var specNames = specificationAttributes.ToDictionary(attribute => attribute.Id, attribute => attribute.Name);
            var specs = specOptions
                .Select(option =>
                {
                    specNames.TryGetValue(option.SpecificationAttributeId, out var attributeName);
                    return string.IsNullOrWhiteSpace(attributeName) ? option.Name : $"{attributeName}: {option.Name}";
                })
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct()
                .Take(10)
                .ToList();

            match.Categories = categories.Select(category => category.Name).ToList();
            match.Manufacturers = manufacturers.Select(manufacturer => manufacturer.Name).ToList();
            match.Specs = specs;

            var normalizedQuery = Normalize(searchQuery);
            var title = Normalize(product.Name);
            var shortDescription = Normalize(product.ShortDescription);
            var fullDescription = Normalize(product.FullDescription);
            var categoryText = Normalize(string.Join(" ", match.Categories));
            var manufacturerText = Normalize(string.Join(" ", match.Manufacturers));
            var specText = Normalize(string.Join(" ", specs));

            if (ContainsStrongMatch(title, normalizedQuery))
            {
                match.Score += 50;
                match.Reasons.Add("Strong title match");
            }

            if (ContainsStrongMatch(categoryText, normalizedQuery))
            {
                match.Score += 25;
                match.Reasons.Add("Category match");
            }

            if (ContainsStrongMatch(manufacturerText, normalizedQuery))
            {
                match.Score += 20;
                match.Reasons.Add("Brand match");
            }

            if (ContainsStrongMatch(specText, normalizedQuery))
            {
                match.Score += 18;
                match.Reasons.Add("Specification match");
            }

            if (ContainsStrongMatch(shortDescription, normalizedQuery) || ContainsStrongMatch(fullDescription, normalizedQuery))
            {
                match.Score += 15;
                match.Reasons.Add("Description match");
            }

            var tokens = normalizedQuery
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(token => token.Length >= 3 && !StopWords.Contains(token))
                .Distinct()
                .ToList();

            foreach (var token in tokens)
            {
                if (title.Contains(token, StringComparison.InvariantCultureIgnoreCase))
                    match.Score += 8;
                if (shortDescription.Contains(token, StringComparison.InvariantCultureIgnoreCase) ||
                    fullDescription.Contains(token, StringComparison.InvariantCultureIgnoreCase))
                    match.Score += 4;
                if (specText.Contains(token, StringComparison.InvariantCultureIgnoreCase))
                    match.Score += 4;
            }

            if (product.MarkAsNew)
            {
                match.Score += 3;
                match.Reasons.Add("Marked as new");
            }

            if (product.ApprovedTotalReviews > 0)
            {
                match.Score += Math.Min(product.ApprovedTotalReviews, 10);
                match.Reasons.Add("Has customer review activity");
            }

            // Use the pre-resolved store — no extra service call needed
            var (_, finalPrice, _, _) = await _priceCalculationService.GetFinalPriceAsync(product, customer, currentStore, includeDiscounts: true);
            match.FinalPrice = finalPrice;

            if (preference.MinPrice.HasValue || preference.MaxPrice.HasValue)
            {
                if (preference.MinPrice.HasValue && finalPrice < preference.MinPrice.Value)
                    match.Score -= 12;
                else if (preference.MaxPrice.HasValue && finalPrice > preference.MaxPrice.Value)
                    match.Score -= 12;
                else
                    match.Score += 12;
            }

            if (preference.BudgetFriendly && finalPrice > 0)
                match.Score += Math.Max(0, 10 - (int)Math.Min(finalPrice / 50m, 10m));

            if (preference.PremiumPreference && finalPrice > 0)
                match.Score += (int)Math.Min(finalPrice / 100m, 12m);

            var stockQuantity = await _productService.GetTotalStockQuantityAsync(product);
            match.StockQuantity = stockQuantity;
            match.InStock = product.ManageInventoryMethod == ManageInventoryMethod.DontManageStock || stockQuantity > 0 || product.AvailableForPreOrder;

            if (match.InStock)
            {
                match.Score += 10;
                match.Reasons.Add(product.AvailableForPreOrder ? "Available for pre-order" : "In stock / orderable");
            }
            else
            {
                match.Score -= 15;
                match.Reasons.Add("Currently low or out of stock");
            }

            if (product.DisableBuyButton)
                match.Score -= 10;

            var productSlug = await _urlRecordService.GetSeNameAsync(product);
            match.Url = string.IsNullOrWhiteSpace(productSlug) ? $"/product/{product.Id}" : $"/{productSlug}";

            return match;
        }

        private async Task<IList<TopicContext>> GetRelevantTopicsAsync(int storeId, string searchQuery)
        {
            // Single DB call — fetch all topics once, then filter in memory
            var allTopics = await _topicService.GetAllTopicsAsync(storeId, showHidden: false);

            var fallbackSystemNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { "shippinginfo", "contactus", "privacyinfo", "conditionsofuse", "aboutus" };

            // Collect keyword-matched topics + fallback policy topics (deduplicated)
            var topicSet = new Dictionary<int, Topic>();

            foreach (var topic in allTopics)
            {
                var isKeywordMatch = ContainsStrongMatch(topic.Title, searchQuery)
                    || ContainsStrongMatch(topic.SystemName, searchQuery)
                    || ContainsStrongMatch(topic.Body, searchQuery);

                var isFallback = !string.IsNullOrWhiteSpace(topic.SystemName)
                    && fallbackSystemNames.Contains(topic.SystemName);

                if (isKeywordMatch || isFallback)
                    topicSet.TryAdd(topic.Id, topic);
            }

            var topics = topicSet.Values.ToList();

            var rankedTopics = topics
                .Select(topic => new
                {
                    Topic = topic,
                    Score = ScoreTopic(topic, searchQuery)
                })
                .OrderByDescending(item => item.Score)
                .Take(MaxTopicsInContext)
                .ToList();

            var results = new List<TopicContext>();
            foreach (var item in rankedTopics)
            {
                var slug = await _urlRecordService.GetSeNameAsync(item.Topic);
                results.Add(new TopicContext
                {
                    Title = string.IsNullOrWhiteSpace(item.Topic.Title) ? item.Topic.SystemName : item.Topic.Title,
                    Body = CleanText(item.Topic.Body, 420),
                    Url = string.IsNullOrWhiteSpace(slug) ? string.Empty : $"/{slug}"
                });
            }

            return results;
        }

        private static int ScoreTopic(Topic topic, string searchQuery)
        {
            var score = 0;
            if (ContainsStrongMatch(topic.Title, searchQuery))
                score += 40;
            if (ContainsStrongMatch(topic.SystemName, searchQuery))
                score += 25;
            if (ContainsStrongMatch(topic.Body, searchQuery))
                score += 15;
            if (topic.IncludeInTopMenu || topic.IncludeInFooterColumn1 || topic.IncludeInFooterColumn2 || topic.IncludeInFooterColumn3)
                score += 5;
            return score;
        }

        private static void AppendPreferenceSummary(StringBuilder contextBuilder, PreferenceProfile preference)
        {
            contextBuilder.AppendLine("---- DETECTED CUSTOMER NEEDS ----");
            if (!string.IsNullOrWhiteSpace(preference.RawQuery))
                contextBuilder.AppendLine($"- Customer request: {preference.RawQuery}");
            if (preference.MinPrice.HasValue || preference.MaxPrice.HasValue)
                contextBuilder.AppendLine($"- Budget range: {FormatBudget(preference.MinPrice, preference.MaxPrice)}");
            if (preference.BudgetFriendly)
                contextBuilder.AppendLine("- Preference: budget-friendly / affordable");
            if (preference.PremiumPreference)
                contextBuilder.AppendLine("- Preference: premium / higher quality");
            if (preference.GiftIntent)
                contextBuilder.AppendLine("- Intent: gift recommendation");
        }

        private static string FormatBudget(decimal? minPrice, decimal? maxPrice)
        {
            if (minPrice.HasValue && maxPrice.HasValue)
                return $"{minPrice.Value:0.##} - {maxPrice.Value:0.##}";
            if (maxPrice.HasValue)
                return $"up to {maxPrice.Value:0.##}";
            if (minPrice.HasValue)
                return $"from {minPrice.Value:0.##}";
            return "not specified";
        }

        private static void AppendTopics(StringBuilder contextBuilder, IEnumerable<TopicContext> topics)
        {
            var topicList = topics.ToList();
            if (!topicList.Any())
                return;

            contextBuilder.AppendLine("---- STORE PAGES / POLICIES ----");
            foreach (var topic in topicList)
            {
                contextBuilder.AppendLine($"- Topic: {topic.Title}");
                if (!string.IsNullOrWhiteSpace(topic.Url))
                    contextBuilder.AppendLine($"  URL: {topic.Url}");
                if (!string.IsNullOrWhiteSpace(topic.Body))
                    contextBuilder.AppendLine($"  Summary: {topic.Body}");
            }
        }

        private static void AppendProductMatches(StringBuilder contextBuilder, IEnumerable<ProductMatchResult> matches)
        {
            var matchList = matches.ToList();
            if (!matchList.Any())
                return;

            contextBuilder.AppendLine("---- RELEVANT CATALOG PRODUCTS ----");
            foreach (var match in matchList)
            {
                contextBuilder.AppendLine($"- Product: {match.Product.Name}");
                contextBuilder.AppendLine($"  Price: {(match.Product.CallForPrice ? "Call for price" : match.FinalPrice?.ToString("0.##", CultureInfo.InvariantCulture) ?? match.Product.Price.ToString("0.##", CultureInfo.InvariantCulture))}");

                if (!string.IsNullOrWhiteSpace(match.Product.Sku))
                    contextBuilder.AppendLine($"  SKU: {match.Product.Sku}");

                if (match.Categories.Any())
                    contextBuilder.AppendLine($"  Categories: {string.Join(", ", match.Categories)}");

                if (match.Manufacturers.Any())
                    contextBuilder.AppendLine($"  Brands: {string.Join(", ", match.Manufacturers)}");

                var shortDescription = CleanText(match.Product.ShortDescription, 260);
                if (!string.IsNullOrWhiteSpace(shortDescription))
                    contextBuilder.AppendLine($"  Short description: {shortDescription}");

                var fullDescription = CleanText(match.Product.FullDescription, 320);
                if (!string.IsNullOrWhiteSpace(fullDescription))
                    contextBuilder.AppendLine($"  Full description: {fullDescription}");

                if (match.Specs.Any())
                    contextBuilder.AppendLine($"  Specs: {string.Join("; ", match.Specs.Take(8))}");

                contextBuilder.AppendLine($"  Availability: {DescribeAvailability(match)}");

                if (match.Reasons.Any())
                    contextBuilder.AppendLine($"  Why it matches: {string.Join("; ", match.Reasons.Distinct().Take(4))}");

                contextBuilder.AppendLine($"  Product page: {match.Url}");
            }
        }

        private static string BuildCardDescription(ProductMatchResult match)
        {
            var reasons = match.Reasons?
                .Where(reason => !string.IsNullOrWhiteSpace(reason))
                .Distinct()
                .Take(2)
                .ToList() ?? new List<string>();

            if (reasons.Any())
                return string.Join(". ", reasons) + ".";

            var shortDescription = CleanText(match.Product.ShortDescription, 140);
            if (!string.IsNullOrWhiteSpace(shortDescription))
                return shortDescription;

            var categories = match.Categories?
                .Where(category => !string.IsNullOrWhiteSpace(category))
                .Take(2)
                .ToList() ?? new List<string>();

            if (categories.Any())
                return $"Category: {string.Join(", ", categories)}";

            return "Relevant option from the store catalog.";
        }

        private static string DescribeAvailability(ProductMatchResult match)
        {
            if (match.Product.AvailableForPreOrder)
                return "Available for pre-order";

            if (match.Product.DisableBuyButton)
                return "Visible, but buy action is restricted";

            if (match.Product.ManageInventoryMethod == ManageInventoryMethod.DontManageStock)
                return "Available";

            if (match.StockQuantity > 0)
                return $"In stock ({match.StockQuantity})";

            if (match.Product.BackorderMode != BackorderMode.NoBackorders)
                return "Backorder available";

            return "Out of stock or needs confirmation";
        }

        /// <summary>
        /// Builds a combined text from recent user messages for preference extraction only
        /// (budget, intent, brand signals). This is NOT used as the DB product search keyword.
        /// </summary>
        private static string BuildPreferenceContext(string userMessage, IList<ChatMessageDto> history)
        {
            var latestUserMessages = history?
                .Where(message => message.Role == "user" && !string.IsNullOrWhiteSpace(message.Content))
                .TakeLast(3)
                .Select(message => message.Content.Trim())
                .ToList() ?? new List<string>();

            latestUserMessages.Add(userMessage.Trim());

            return string.Join(" ", latestUserMessages.Distinct());
        }

        private static PreferenceProfile ExtractPreferenceProfile(string query)
        {
            var profile = new PreferenceProfile { RawQuery = query };
            var normalized = Normalize(query);

            var rangeMatch = PriceRangeRegex.Match(normalized);
            if (rangeMatch.Success)
            {
                profile.MinPrice = ParseDecimal(rangeMatch.Groups["min"].Value);
                profile.MaxPrice = ParseDecimal(rangeMatch.Groups["max"].Value);
            }

            if (!profile.MaxPrice.HasValue)
            {
                var maxMatch = MaxPriceRegex.Match(normalized);
                if (maxMatch.Success)
                    profile.MaxPrice = ParseDecimal(maxMatch.Groups["value"].Value);
            }

            if (!profile.MinPrice.HasValue)
            {
                var minMatch = MinPriceRegex.Match(normalized);
                if (minMatch.Success)
                    profile.MinPrice = ParseDecimal(minMatch.Groups["value"].Value);
            }

            profile.BudgetFriendly =
                normalized.Contains("budget", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("cheap", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("affordable", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("იაფ", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("ბიუჯეტ", StringComparison.InvariantCultureIgnoreCase);

            profile.PremiumPreference =
                normalized.Contains("premium", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("best", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("high quality", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("პრემიუმ", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("საუკეთესო", StringComparison.InvariantCultureIgnoreCase);

            profile.GiftIntent =
                normalized.Contains("gift", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("present", StringComparison.InvariantCultureIgnoreCase) ||
                normalized.Contains("საჩუქ", StringComparison.InvariantCultureIgnoreCase);

            return profile;
        }

        private static decimal? ParseDecimal(string value)
        {
            var normalized = value.Replace(',', '.');
            return decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : null;
        }

        private static bool MatchesUserNeed(string sourceText, string query)
        {
            return ContainsStrongMatch(sourceText, query);
        }

        private static bool ContainsStrongMatch(string sourceText, string query)
        {
            var source = Normalize(sourceText);
            var target = Normalize(query);

            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
                return false;

            if (source.Contains(target, StringComparison.InvariantCultureIgnoreCase) ||
                target.Contains(source, StringComparison.InvariantCultureIgnoreCase))
                return true;

            // Filter out stop words to avoid false positives (e.g. "new" matching "Newsletter")
            var tokens = target.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(token => token.Length >= 3 && !StopWords.Contains(token))
                .Distinct();

            return tokens.Any(token => source.Contains(token, StringComparison.InvariantCultureIgnoreCase));
        }

        private static string CleanText(string value, int maxLength)
        {
            var normalized = Normalize(value);
            if (string.IsNullOrWhiteSpace(normalized))
                return string.Empty;

            if (normalized.Length <= maxLength)
                return normalized;

            return normalized[..maxLength].TrimEnd() + "...";
        }

        private static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var withoutHtml = HtmlTagRegex.Replace(value, " ");
            var decoded = WebUtility.HtmlDecode(withoutHtml);
            return WhitespaceRegex.Replace(decoded ?? string.Empty, " ").Trim();
        }

        private class PreferenceProfile
        {
            public bool BudgetFriendly { get; set; }
            public bool GiftIntent { get; set; }
            public decimal? MaxPrice { get; set; }
            public decimal? MinPrice { get; set; }
            public bool PremiumPreference { get; set; }
            public string RawQuery { get; set; }
        }

        private class ProductMatchResult
        {
            public IList<string> Categories { get; set; }
            public decimal? FinalPrice { get; set; }
            public bool InStock { get; set; }
            public IList<string> Manufacturers { get; set; }
            public Product Product { get; set; }
            public IList<string> Reasons { get; set; }
            public int Score { get; set; }
            public IList<string> Specs { get; set; }
            public int StockQuantity { get; set; }
            public string Url { get; set; }
        }

        private class TopicContext
        {
            public string Body { get; set; }
            public string Title { get; set; }
            public string Url { get; set; }
        }
    }
}
