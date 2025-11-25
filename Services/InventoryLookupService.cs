using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Services.Inventory;
using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI.Services
{
    public class InventoryLookupService : IInventoryLookupService
    {
        private readonly InventoryTableService _tableService;
        private readonly ProductSearchService _searchService;
        private readonly InventoryCacheService _cacheService;
        private readonly ILogger<InventoryLookupService> _logger;

        public InventoryLookupService(
            InventoryTableService tableService,
            ProductSearchService searchService,
            InventoryCacheService cacheService,
            ILogger<InventoryLookupService> logger)
        {
            _tableService = tableService;
            _searchService = searchService;
            _cacheService = cacheService;
            _logger = logger;
        }

        public async Task<InventorySearchResult> SearchProductsAsync(string searchTerm)
        {
            // Validate search term
            var validation = InputValidationHelper.ValidateSearchTerm(searchTerm);
            if (!validation.IsValid)
            {
                _logger.LogWarning($"⚠️ Invalid search term: {validation.ErrorMessage}");
                return new InventorySearchResult { SearchTerm = searchTerm ?? string.Empty };
            }

            // Use sanitized search term
            searchTerm = validation.SanitizedValue!;

            try
            {
                _logger.LogInformation($"🔍 Searching inventory for: '{searchTerm}'");

                // Check cache first
                if (_cacheService.TryGetCached(searchTerm, out var cachedResult))
                {
                    _logger.LogInformation($"✅ Cache hit for: '{searchTerm}' - {cachedResult.TotalResults} results");
                    return cachedResult;
                }

                // Perform search
                var searchResult = await _searchService.SearchAsync(searchTerm);
                
                // Cache successful results
                if (searchResult.HasResults)
                {
                    _cacheService.CacheResult(searchTerm, searchResult);
                }

                _logger.LogInformation($"🔍 Search completed: '{searchTerm}' - {searchResult.TotalResults} results found");
                return searchResult;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error searching for product: {searchTerm}");
                return new InventorySearchResult { SearchTerm = searchTerm };
            }
        }

        public async Task<Product?> GetProductBySkuAsync(string sku)
        {
            // Validate SKU
            var validation = InputValidationHelper.ValidateSku(sku);
            if (!validation.IsValid)
            {
                _logger.LogWarning($"⚠️ Invalid SKU: {validation.ErrorMessage}");
                return null;
            }

            try
            {
                _logger.LogInformation($"🏷️ Looking up product by SKU: {sku}");
                
                var product = await _tableService.GetProductBySkuAsync(sku);
                
                if (product != null)
                {
                    _logger.LogInformation($"✅ Found product by SKU: {product.Name}");
                }
                else
                {
                    _logger.LogInformation($"❌ No product found with SKU: {sku}");
                }
                
                return product;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error looking up SKU: {sku}");
                return null;
            }
        }

        public async Task<List<Product>> GetProductsByCategoryAsync(string category)
        {
            // Validate category
            var validation = InputValidationHelper.ValidateCategory(category);
            if (!validation.IsValid)
            {
                _logger.LogWarning($"⚠️ Invalid category: {validation.ErrorMessage}");
                return new List<Product>();
            }

            // Use sanitized category
            category = validation.SanitizedValue!;

            try
            {
                _logger.LogInformation($"📂 Getting products by category: {category}");
                
                var products = await _tableService.GetProductsByCategoryAsync(category);
                
                _logger.LogInformation($"📂 Found {products.Count} products in category: {category}");
                return products;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error getting products by category: {category}");
                return new List<Product>();
            }
        }

        public async Task<List<string>> GetAvailableCategoriesAsync()
        {
            try
            {
                _logger.LogInformation("📋 Getting available categories");
                
                var categories = await _tableService.GetAvailableCategoriesAsync();
                
                _logger.LogInformation($"📋 Found {categories.Count} categories");
                return categories;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error getting categories");
                return new List<string>();
            }
        }

        public async Task<bool> IsProductInStockAsync(string productName)
        {
            try
            {
                var searchResult = await SearchProductsAsync(productName);
                var inStockProducts = searchResult.InStockProducts;
                
                var hasStock = inStockProducts.Any();
                _logger.LogInformation($"📦 Stock check for '{productName}': {(hasStock ? "IN STOCK" : "OUT OF STOCK")}");
                
                return hasStock;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error checking stock for: {productName}");
                return false;
            }
        }

        public string FormatProductsForVoice(List<Product> products, int maxResults = 3)
        {
            if (!products.Any())
            {
                return "I didn't find any products matching that description.";
            }

            var inStockProducts = products.Where(p => p.IsInStock).Take(maxResults).ToList();
            var outOfStockProducts = products.Where(p => !p.IsInStock).Take(maxResults).ToList();

            var response = new List<string>();

            if (inStockProducts.Any())
            {
                response.Add("Here's what I found in stock:");
                
                foreach (var product in inStockProducts)
                {
                    var priceInfo = product.IsOnSale 
                        ? $"on sale for ${product.SalePrice:F2}, regular ${product.Price:F2}"
                        : $"${product.CurrentPrice:F2}";
                    
                    var stockInfo = product.Quantity > 10 
                        ? "plenty in stock" 
                        : $"{product.Quantity} in stock";
                    
                    response.Add($"- {product.Name} in {product.LocationDescription} - {priceInfo} - {stockInfo}");
                }
            }

            if (outOfStockProducts.Any() && inStockProducts.Count < 2)
            {
                response.Add("I also found these items that are currently out of stock:");
                
                foreach (var product in outOfStockProducts.Take(2))
                {
                    response.Add($"- {product.Name} - normally ${product.CurrentPrice:F2}");
                }
            }

            if (products.Count > maxResults)
            {
                var remaining = products.Count - maxResults;
                response.Add($"I found {remaining} more similar items. Would you like me to check for something more specific?");
            }

            return string.Join(" ", response);
        }

        public string FormatStockLevels(Product product)
        {
            if (!product.IsInStock)
            {
                return "currently out of stock";
            }

            return product.Quantity switch
            {
                1 => "only 1 left in stock",
                <= 5 => $"only {product.Quantity} left in stock",
                <= 10 => $"{product.Quantity} in stock",
                _ => "plenty in stock"
            };
        }
    }
}
