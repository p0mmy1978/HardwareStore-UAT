using Azure.Data.Tables;
using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.Inventory
{
    public class InventoryTableService
    {
        private readonly TableClient _tableClient;
        private readonly ILogger<InventoryTableService> _logger;

        public InventoryTableService(IConfiguration configuration, ILogger<InventoryTableService> logger)
        {
            _logger = logger;
            
            var tableServiceUri = new Uri(configuration["StorageUri"]!);
            _tableClient = new TableClient(
                tableServiceUri,
                configuration["InventoryTableName"]!,
                new TableSharedKeyCredential(
                    configuration["StorageAccountName"]!,
                    configuration["StorageAccountKey"]!));
        }

        public async Task<Product?> GetProductBySkuAsync(string sku)
        {
            try
            {
                _logger.LogDebug($"Looking up product by SKU: {sku}");
                
                var query = _tableClient.QueryAsync<TableEntity>(
                    filter: $"PartitionKey eq 'product' and SKU eq '{sku}'",
                    maxPerPage: 1);
                
                await foreach (var entity in query)
                {
                    return ConvertToProduct(entity);
                }
                
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error looking up product by SKU: {sku}");
                return null;
            }
        }

        public async Task<List<Product>> SearchProductsByNameAsync(string searchTerm)
        {
            try
            {
                _logger.LogDebug($"Searching products by name: {searchTerm}");
                
                var products = new List<Product>();
                var normalizedSearch = searchTerm.ToLowerInvariant();
                
                var query = _tableClient.QueryAsync<TableEntity>(
                    filter: "PartitionKey eq 'product'",
                    maxPerPage: 100);
                
                await foreach (var entity in query)
                {
                    var product = ConvertToProduct(entity);
                    if (product != null && 
                        (product.Name.ToLowerInvariant().Contains(normalizedSearch) ||
                         product.Category.ToLowerInvariant().Contains(normalizedSearch) ||
                         product.Description.ToLowerInvariant().Contains(normalizedSearch)))
                    {
                        products.Add(product);
                    }
                }
                
                return products.OrderByDescending(p => p.Quantity).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error searching products: {searchTerm}");
                return new List<Product>();
            }
        }

        public async Task<List<Product>> GetProductsByCategoryAsync(string category)
        {
            try
            {
                _logger.LogDebug($"Getting products by category: {category}");
                
                var products = new List<Product>();
                
                var query = _tableClient.QueryAsync<TableEntity>(
                    filter: $"PartitionKey eq 'product' and Category eq '{category}'",
                    maxPerPage: 50);
                
                await foreach (var entity in query)
                {
                    var product = ConvertToProduct(entity);
                    if (product != null)
                    {
                        products.Add(product);
                    }
                }
                
                return products.OrderBy(p => p.Name).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error getting products by category: {category}");
                return new List<Product>();
            }
        }

        public async Task<List<string>> GetAvailableCategoriesAsync()
        {
            try
            {
                _logger.LogDebug("Getting available categories");
                
                var categories = new HashSet<string>();
                
                var query = _tableClient.QueryAsync<TableEntity>(
                    filter: "PartitionKey eq 'product'",
                    select: new[] { "Category" },
                    maxPerPage: 100);
                
                await foreach (var entity in query)
                {
                    if (entity.ContainsKey("Category"))
                    {
                        var category = entity["Category"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(category))
                        {
                            categories.Add(category);
                        }
                    }
                }
                
                return categories.OrderBy(c => c).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting categories");
                return new List<string>();
            }
        }

        private Product? ConvertToProduct(TableEntity entity)
        {
            try
            {
                return new Product
                {
                    RowKey = entity.RowKey,
                    Name = entity.GetString("Name") ?? "",
                    Category = entity.GetString("Category") ?? "",
                    Aisle = entity.GetString("Aisle") ?? "",
                    Bay = entity.GetString("Bay") ?? "",
                    Quantity = entity.GetInt32("Quantity") ?? 0,
                    Price = (decimal)(entity.GetDouble("Price") ?? 0.0),
                    SalePrice = entity.ContainsKey("SalePrice") ? (decimal?)entity.GetDouble("SalePrice") : null,
                    Description = entity.GetString("Description") ?? "",
                    Brand = entity.GetString("Brand") ?? "",
                    SKU = entity.GetString("SKU") ?? ""
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error converting entity to product: {entity.RowKey}");
                return null;
            }
        }
    }
}
