using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI.Services.Inventory
{
    public class ProductSearchService
    {
        private readonly InventoryTableService _tableService;
        private readonly ILogger<ProductSearchService> _logger;

        public ProductSearchService(InventoryTableService tableService, ILogger<ProductSearchService> logger)
        {
            _tableService = tableService;
            _logger = logger;
        }

        public async Task<InventorySearchResult> SearchAsync(string searchTerm)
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

            _logger.LogInformation($"🔍 Product search for: '{searchTerm}'");

            var result = new InventorySearchResult
            {
                SearchTerm = searchTerm
            };

            try
            {
                // Get expanded search terms including synonyms
                var searchTerms = GetExpandedSearchTerms(searchTerm);
                
                var allProducts = new List<Product>();
                
                // Search using each term
                foreach (var term in searchTerms)
                {
                    var products = await _tableService.SearchProductsByNameAsync(term);
                    allProducts.AddRange(products);
                }

                // Remove duplicates and rank by relevance
                var uniqueProducts = RemoveDuplicatesAndRank(allProducts, searchTerm);
                
                result.Products = uniqueProducts.Take(10).ToList(); // Limit to top 10 results
                
                _logger.LogInformation($"🔍 Found {result.TotalResults} products for '{searchTerm}'");
                
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error searching for products: {searchTerm}");
                return result;
            }
        }

        private List<string> GetExpandedSearchTerms(string originalTerm)
        {
            var terms = new List<string> { originalTerm };
            
            // Add synonyms
            var synonyms = ProductSynonyms.GetSynonyms(originalTerm);
            terms.AddRange(synonyms);
            
            // Add partial matches for compound terms
            var words = originalTerm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 1)
            {
                terms.AddRange(words);
            }
            
            // Remove duplicates
            return terms.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private List<Product> RemoveDuplicatesAndRank(List<Product> products, string originalSearchTerm)
        {
            // Remove duplicates by SKU
            var uniqueProducts = products
                .GroupBy(p => p.SKU)
                .Select(g => g.First())
                .ToList();

            // Rank by relevance
            return uniqueProducts
                .Select(p => new { Product = p, Score = CalculateRelevanceScore(p, originalSearchTerm) })
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Product.Quantity) // Prefer in-stock items
                .ThenBy(x => x.Product.Price) // Prefer lower-priced items for same relevance
                .Select(x => x.Product)
                .ToList();
        }

        private double CalculateRelevanceScore(Product product, string searchTerm)
        {
            double score = 0;
            var searchLower = searchTerm.ToLowerInvariant();
            var nameLower = product.Name.ToLowerInvariant();
            var categoryLower = product.Category.ToLowerInvariant();
            var descriptionLower = product.Description.ToLowerInvariant();

            // Exact name match gets highest score
            if (nameLower == searchLower)
                score += 100;
            
            // Name starts with search term
            else if (nameLower.StartsWith(searchLower))
                score += 80;
            
            // Name contains search term
            else if (nameLower.Contains(searchLower))
                score += 60;

            // Category match
            if (categoryLower.Contains(searchLower))
                score += 40;

            // Description match
            if (descriptionLower.Contains(searchLower))
                score += 20;

            // Brand match
            if (!string.IsNullOrEmpty(product.Brand) && 
                product.Brand.ToLowerInvariant().Contains(searchLower))
                score += 30;

            // Boost score for in-stock items
            if (product.IsInStock)
                score += 10;

            // Boost score for items on sale
            if (product.IsOnSale)
                score += 5;

            return score;
        }

        public async Task<List<Product>> SearchByCategoryAsync(string category)
        {
            try
            {
                _logger.LogInformation($"📂 Category search for: '{category}'");
                
                var products = await _tableService.GetProductsByCategoryAsync(category);
                
                // Prioritize in-stock items
                return products
                    .OrderByDescending(p => p.IsInStock)
                    .ThenBy(p => p.Name)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error searching by category: {category}");
                return new List<Product>();
            }
        }

        public async Task<Product?> SearchBySkuAsync(string sku)
        {
            try
            {
                _logger.LogInformation($"🏷️ SKU search for: '{sku}'");
                
                return await _tableService.GetProductBySkuAsync(sku);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error searching by SKU: {sku}");
                return null;
            }
        }

        public async Task<List<Product>> GetSimilarProductsAsync(Product product, int maxResults = 5)
        {
            try
            {
                _logger.LogInformation($"🔗 Finding similar products to: '{product.Name}'");
                
                // Search by category first
                var similarProducts = await _tableService.GetProductsByCategoryAsync(product.Category);
                
                // Remove the original product
                similarProducts = similarProducts.Where(p => p.SKU != product.SKU).ToList();
                
                // If we don't have enough, search by brand
                if (similarProducts.Count < maxResults && !string.IsNullOrEmpty(product.Brand))
                {
                    var brandProducts = await _tableService.SearchProductsByNameAsync(product.Brand);
                    var additionalProducts = brandProducts
                        .Where(p => p.SKU != product.SKU && !similarProducts.Any(sp => sp.SKU == p.SKU))
                        .ToList();
                    
                    similarProducts.AddRange(additionalProducts);
                }
                
                // Prioritize in-stock items and limit results
                return similarProducts
                    .OrderByDescending(p => p.IsInStock)
                    .ThenBy(p => Math.Abs(p.Price - product.Price)) // Similar price range
                    .Take(maxResults)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error finding similar products for: {product.Name}");
                return new List<Product>();
            }
        }
    }
}
