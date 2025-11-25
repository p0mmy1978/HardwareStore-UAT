using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.Inventory
{
    public class InventoryCacheService
    {
        private readonly ILogger<InventoryCacheService> _logger;
        private readonly Dictionary<string, (InventorySearchResult Result, DateTime CachedAt)> _searchCache = new();
        private readonly Dictionary<string, (Product Product, DateTime CachedAt)> _productCache = new();
        private readonly TimeSpan _cacheTimeout = TimeSpan.FromMinutes(5);
        private readonly object _lock = new object();

        public InventoryCacheService(ILogger<InventoryCacheService> logger)
        {
            _logger = logger;
        }

        public bool TryGetCached(string searchTerm, out InventorySearchResult result)
        {
            lock (_lock)
            {
                var cacheKey = NormalizeCacheKey(searchTerm);
                
                if (_searchCache.TryGetValue(cacheKey, out var cached) && 
                    DateTime.Now - cached.CachedAt < _cacheTimeout)
                {
                    result = cached.Result;
                    _logger.LogDebug($"Cache hit for search: {searchTerm}");
                    return true;
                }

                result = null!;
                return false;
            }
        }

        public void CacheResult(string searchTerm, InventorySearchResult result)
        {
            if (result.HasResults)
            {
                lock (_lock)
                {
                    var cacheKey = NormalizeCacheKey(searchTerm);
                    _searchCache[cacheKey] = (result, DateTime.Now);
                    
                    // Also cache individual products
                    foreach (var product in result.Products)
                    {
                        var productKey = NormalizeCacheKey(product.SKU);
                        _productCache[productKey] = (product, DateTime.Now);
                    }
                    
                    _logger.LogDebug($"Cached search result: {searchTerm} ({result.TotalResults} products)");
                    
                    // Clean up expired entries occasionally
                    if (_searchCache.Count > 100)
                    {
                        CleanupExpiredEntries();
                    }
                }
            }
        }

        public bool TryGetCachedProduct(string sku, out Product product)
        {
            lock (_lock)
            {
                var cacheKey = NormalizeCacheKey(sku);
                
                if (_productCache.TryGetValue(cacheKey, out var cached) && 
                    DateTime.Now - cached.CachedAt < _cacheTimeout)
                {
                    product = cached.Product;
                    _logger.LogDebug($"Cache hit for product SKU: {sku}");
                    return true;
                }

                product = null!;
                return false;
            }
        }

        public void CacheProduct(Product product)
        {
            lock (_lock)
            {
                var cacheKey = NormalizeCacheKey(product.SKU);
                _productCache[cacheKey] = (product, DateTime.Now);
                _logger.LogDebug($"Cached product: {product.Name} ({product.SKU})");
            }
        }

        public void InvalidateCache()
        {
            lock (_lock)
            {
                _searchCache.Clear();
                _productCache.Clear();
                _logger.LogInformation("Cache cleared");
            }
        }

        public void InvalidateProduct(string sku)
        {
            lock (_lock)
            {
                var cacheKey = NormalizeCacheKey(sku);
                _productCache.Remove(cacheKey);
                
                // Also remove any search results that contain this product
                var keysToRemove = _searchCache
                    .Where(kvp => kvp.Value.Result.Products.Any(p => p.SKU == sku))
                    .Select(kvp => kvp.Key)
                    .ToList();
                
                foreach (var key in keysToRemove)
                {
                    _searchCache.Remove(key);
                }
                
                _logger.LogDebug($"Invalidated cache for product: {sku}");
            }
        }

        public (int SearchEntries, int ProductEntries, int ExpiredEntries) GetCacheStats()
        {
            lock (_lock)
            {
                var now = DateTime.Now;
                var expiredSearchEntries = _searchCache.Count(kvp => now - kvp.Value.CachedAt > _cacheTimeout);
                var expiredProductEntries = _productCache.Count(kvp => now - kvp.Value.CachedAt > _cacheTimeout);
                
                return (_searchCache.Count, _productCache.Count, expiredSearchEntries + expiredProductEntries);
            }
        }

        private void CleanupExpiredEntries()
        {
            var now = DateTime.Now;
            var expiredSearchKeys = _searchCache
                .Where(kvp => now - kvp.Value.CachedAt > _cacheTimeout)
                .Select(kvp => kvp.Key)
                .ToList();
                
            var expiredProductKeys = _productCache
                .Where(kvp => now - kvp.Value.CachedAt > _cacheTimeout)
                .Select(kvp => kvp.Key)
                .ToList();
            
            foreach (var key in expiredSearchKeys)
            {
                _searchCache.Remove(key);
            }
            
            foreach (var key in expiredProductKeys)
            {
                _productCache.Remove(key);
            }
            
            if (expiredSearchKeys.Count + expiredProductKeys.Count > 0)
            {
                _logger.LogDebug($"Cleaned up {expiredSearchKeys.Count + expiredProductKeys.Count} expired cache entries");
            }
        }

        private static string NormalizeCacheKey(string key)
        {
            return key.Trim().ToLowerInvariant();
        }

        public List<string> GetCachedSearchTerms()
        {
            lock (_lock)
            {
                return _searchCache
                    .Where(kvp => DateTime.Now - kvp.Value.CachedAt < _cacheTimeout)
                    .Select(kvp => kvp.Value.Result.SearchTerm)
                    .Distinct()
                    .OrderBy(term => term)
                    .ToList();
            }
        }

        public List<Product> GetCachedProducts()
        {
            lock (_lock)
            {
                return _productCache
                    .Where(kvp => DateTime.Now - kvp.Value.CachedAt < _cacheTimeout)
                    .Select(kvp => kvp.Value.Product)
                    .OrderBy(p => p.Name)
                    .ToList();
            }
        }
    }
}
