using Azure.Data.Tables;
using System.Text.Json;

namespace HardwareStore.VoiceAI.Diagnostics
{
    public static class StorageDiagnostic
    {
        public static async Task RunDiagnosticsAsync(IConfiguration configuration, ILogger logger)
        {
            logger.LogInformation("=== Azure Storage Diagnostics ===");
            
            try
            {
                // Step 1: Read configuration
                var storageUri = configuration["StorageUri"];
                var accountName = configuration["StorageAccountName"];
                var accountKey = configuration["StorageAccountKey"];
                var inventoryTableName = configuration["InventoryTableName"];
                var storeHoursTableName = configuration["StoreHoursTableName"];
                
                logger.LogInformation($"Storage URI: {storageUri}");
                logger.LogInformation($"Account Name: {accountName}");
                logger.LogInformation($"Account Key Length: {accountKey?.Length ?? 0} characters");
                logger.LogInformation($"Account Key Preview: {accountKey?.Substring(0, Math.Min(12, accountKey?.Length ?? 0))}...");
                logger.LogInformation($"Inventory Table: {inventoryTableName}");
                logger.LogInformation($"Store Hours Table: {storeHoursTableName}");
                
                // Step 2: Validate configuration
                if (string.IsNullOrEmpty(storageUri) || string.IsNullOrEmpty(accountName) || 
                    string.IsNullOrEmpty(accountKey) || string.IsNullOrEmpty(inventoryTableName))
                {
                    logger.LogError("❌ Missing required configuration values");
                    return;
                }
                
                // Step 3: Test Base64 validity
                logger.LogInformation("Testing Base64 validity of storage key...");
                try
                {
                    var keyBytes = Convert.FromBase64String(accountKey);
                    logger.LogInformation($"✅ Storage key is valid Base64 ({keyBytes.Length} bytes)");
                }
                catch (FormatException ex)
                {
                    logger.LogError($"❌ Storage key is NOT valid Base64: {ex.Message}");
                    logger.LogInformation("This could be due to:");
                    logger.LogInformation("- Extra spaces or newlines in the key");
                    logger.LogInformation("- Incorrect key copied from Azure Portal");
                    logger.LogInformation("- Key might be connection string instead of access key");
                    return;
                }
                
                // Step 4: Test TableSharedKeyCredential creation
                logger.LogInformation("Testing TableSharedKeyCredential creation...");
                TableSharedKeyCredential credential;
                try
                {
                    credential = new TableSharedKeyCredential(accountName, accountKey);
                    logger.LogInformation("✅ TableSharedKeyCredential created successfully");
                }
                catch (Exception ex)
                {
                    logger.LogError($"❌ Failed to create TableSharedKeyCredential: {ex.Message}");
                    logger.LogError($"Stack trace: {ex.StackTrace}");
                    return;
                }
                
                // Step 5: Test TableServiceClient
                logger.LogInformation("Testing TableServiceClient connection...");
                TableServiceClient tableServiceClient;
                try
                {
                    tableServiceClient = new TableServiceClient(new Uri(storageUri), credential);
                    
                    // Try to list tables to verify connection - this is a simple way to test connectivity
                    var tableCount = 0;
                    await foreach (var table in tableServiceClient.QueryAsync(maxPerPage: 5))
                    {
                        tableCount++;
                    }
                    logger.LogInformation($"✅ Successfully connected to Table Service (found {tableCount} existing tables)");
                }
                catch (Exception ex)
                {
                    logger.LogError($"❌ Failed to connect to Table Service: {ex.Message}");
                    logger.LogInformation("This could indicate:");
                    logger.LogInformation("- Storage account doesn't exist");
                    logger.LogInformation("- Storage account key is incorrect");
                    logger.LogInformation("- Network connectivity issues");
                    logger.LogInformation("- Storage account is in different region");
                    return;
                }
                
                // Step 6: Test table creation
                logger.LogInformation("Testing table creation...");
                try
                {
                    // Create tables if they don't exist
                    logger.LogInformation($"Creating Inventory table '{inventoryTableName}' if not exists...");
                    await tableServiceClient.CreateTableIfNotExistsAsync(inventoryTableName);
                    logger.LogInformation($"✅ Inventory table ready");
                    
                    logger.LogInformation($"Creating Store Hours table '{storeHoursTableName}' if not exists...");
                    await tableServiceClient.CreateTableIfNotExistsAsync(storeHoursTableName);
                    logger.LogInformation($"✅ Store Hours table ready");
                }
                catch (Exception ex)
                {
                    logger.LogError($"❌ Table creation failed: {ex.Message}");
                    return;
                }
                
                // Step 7: Test basic table operations
                logger.LogInformation("Testing basic table operations...");
                try
                {
                    var inventoryTableClient = new TableClient(new Uri(storageUri), inventoryTableName, credential);
                    
                    // Try to insert a test entity
                    var testEntity = new TableEntity("test", "diagnostic")
                    {
                        ["TestProperty"] = "DiagnosticValue",
                        ["Timestamp"] = DateTimeOffset.UtcNow
                    };
                    
                    await inventoryTableClient.UpsertEntityAsync(testEntity);
                    logger.LogInformation("✅ Successfully inserted test entity");
                    
                    // Try to read it back
                    var retrievedEntity = await inventoryTableClient.GetEntityAsync<TableEntity>("test", "diagnostic");
                    logger.LogInformation($"✅ Successfully retrieved test entity: {retrievedEntity.Value["TestProperty"]}");
                    
                    // Clean up test entity
                    await inventoryTableClient.DeleteEntityAsync("test", "diagnostic");
                    logger.LogInformation("✅ Successfully deleted test entity");
                }
                catch (Exception ex)
                {
                    logger.LogError($"❌ Basic table operations failed: {ex.Message}");
                    return;
                }
                
                logger.LogInformation("🎉 All Azure Storage diagnostics passed! Your configuration is working correctly.");
                
            }
            catch (Exception ex)
            {
                logger.LogError($"❌ Unexpected error during diagnostics: {ex.Message}");
                logger.LogError($"Stack trace: {ex.StackTrace}");
            }
        }
        
        public static async Task PopulateTablesFromJsonAsync(IConfiguration configuration, ILogger logger)
        {
            logger.LogInformation("=== Populating Tables from JSON ===");
            
            try
            {
                var jsonPath = Path.Combine("Data", "SampleInventory.json");
                if (!File.Exists(jsonPath))
                {
                    logger.LogError($"❌ JSON file not found: {jsonPath}");
                    return;
                }
                
                logger.LogInformation($"Reading data from: {jsonPath}");
                var jsonContent = await File.ReadAllTextAsync(jsonPath);
                var document = JsonDocument.Parse(jsonContent);
                
                var storageUri = configuration["StorageUri"]!;
                var accountName = configuration["StorageAccountName"]!;
                var accountKey = configuration["StorageAccountKey"]!;
                var credential = new TableSharedKeyCredential(accountName, accountKey);
                
                // Populate Inventory
                var inventoryTableClient = new TableClient(new Uri(storageUri), configuration["InventoryTableName"]!, credential);
                
                if (document.RootElement.TryGetProperty("inventory", out var inventoryArray))
                {
                    logger.LogInformation($"Populating {inventoryArray.GetArrayLength()} inventory items...");
                    
                    foreach (var item in inventoryArray.EnumerateArray())
                    {
                        var sku = item.GetProperty("sku").GetString()!;
                        var entity = new TableEntity("product", sku)
                        {
                            ["Name"] = item.GetProperty("name").GetString(),
                            ["Category"] = item.GetProperty("category").GetString(),
                            ["Aisle"] = item.GetProperty("aisle").GetString(),
                            ["Bay"] = item.GetProperty("bay").GetString(),
                            ["Quantity"] = item.GetProperty("quantity").GetInt32(),
                            ["Price"] = item.GetProperty("price").GetDouble(),
                            ["Description"] = item.GetProperty("description").GetString(),
                            ["Brand"] = item.GetProperty("brand").GetString(),
                            ["SKU"] = sku
                        };
                        
                        if (item.TryGetProperty("salePrice", out var salePrice))
                        {
                            entity["SalePrice"] = salePrice.GetDouble();
                        }
                        
                        await inventoryTableClient.UpsertEntityAsync(entity);
                    }
                    
                    logger.LogInformation($"✅ Successfully populated {inventoryArray.GetArrayLength()} inventory items");
                }
                
                // Populate Store Hours
                var storeHoursTableClient = new TableClient(new Uri(storageUri), configuration["StoreHoursTableName"]!, credential);
                
                if (document.RootElement.TryGetProperty("storeHours", out var hoursArray))
                {
                    logger.LogInformation($"Populating {hoursArray.GetArrayLength()} store hours entries...");
                    
                    foreach (var hours in hoursArray.EnumerateArray())
                    {
                        var dayOfWeek = hours.GetProperty("dayOfWeek").GetString()!;
                        var entity = new TableEntity("hours", dayOfWeek)
                        {
                            ["OpenTime"] = hours.GetProperty("openTime").GetString(),
                            ["CloseTime"] = hours.GetProperty("closeTime").GetString(),
                            ["IsClosed"] = hours.GetProperty("isClosed").GetBoolean()
                        };
                        
                        await storeHoursTableClient.UpsertEntityAsync(entity);
                    }
                    
                    logger.LogInformation($"✅ Successfully populated {hoursArray.GetArrayLength()} store hours entries");
                }
                
                logger.LogInformation("🎉 Tables populated successfully from JSON data!");
                
            }
            catch (Exception ex)
            {
                logger.LogError($"❌ Failed to populate tables: {ex.Message}");
                logger.LogError($"Stack trace: {ex.StackTrace}");
            }
        }
    }
}
