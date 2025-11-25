using System.Text.Json;
using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI.Services
{
    public class FunctionCallProcessor : IFunctionCallProcessor
    {
        private readonly IInventoryLookupService _inventoryService;
        private readonly IStoreHoursService _storeHoursService;
        private readonly ILogger<FunctionCallProcessor> _logger;

        public FunctionCallProcessor(
            IInventoryLookupService inventoryService,
            IStoreHoursService storeHoursService,
            ILogger<FunctionCallProcessor> logger)
        {
            _inventoryService = inventoryService;
            _storeHoursService = storeHoursService;
            _logger = logger;
        }

        public async Task<FunctionCallResult> ProcessFunctionCallAsync(string functionName, string arguments, string callId, string callerId)
        {
            _logger.LogInformation($"🔧 Processing function: {functionName} with args: {arguments}");

            // Validate function name
            var functionValidation = InputValidationHelper.ValidateFunctionName(functionName);
            if (!functionValidation.IsValid)
            {
                _logger.LogWarning($"⚠️ Invalid function name: {functionValidation.ErrorMessage}");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "invalid_function_name",
                    ErrorMessage = functionValidation.ErrorMessage
                };
            }

            // Validate arguments are valid JSON
            var jsonValidation = InputValidationHelper.ValidateJson(arguments);
            if (!jsonValidation.IsValid)
            {
                _logger.LogWarning($"⚠️ Invalid arguments JSON: {jsonValidation.ErrorMessage}");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "invalid_arguments",
                    ErrorMessage = jsonValidation.ErrorMessage
                };
            }

            try
            {
                return functionName switch
                {
                    "search_inventory" => await HandleSearchInventory(arguments),
                    "check_store_hours" => await HandleCheckStoreHours(arguments),
                    "get_store_info" => HandleGetStoreInfo(),
                    "check_product_availability" => await HandleCheckProductAvailability(arguments),
                    "get_product_location" => await HandleGetProductLocation(arguments),
                    "get_categories" => await HandleGetCategories(),
                    "end_call" => HandleEndCall(),
                    _ => new FunctionCallResult
                    {
                        Success = false,
                        Output = "unknown_function",
                        ErrorMessage = $"Unknown function: {functionName}"
                    }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error processing function: {functionName}");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "error",
                    ErrorMessage = ex.Message
                };
            }
        }

        public async Task<bool> SendFunctionResponseAsync(string callId, string output, Func<string, CancellationToken, Task> sendMessageCallback)
        {
            try
            {
                var functionResponse = new
                {
                    type = "conversation.item.create",
                    item = new
                    {
                        type = "function_call_output",
                        call_id = callId,
                        output = output
                    }
                };

                var jsonResponse = JsonSerializer.Serialize(functionResponse, new JsonSerializerOptions { WriteIndented = true });
                _logger.LogInformation($"📤 Sending function response: {jsonResponse}");
                await sendMessageCallback(jsonResponse, CancellationToken.None);

                var createResponse = new { type = "response.create" };
                var jsonCreateResponse = JsonSerializer.Serialize(createResponse, new JsonSerializerOptions { WriteIndented = true });
                _logger.LogInformation($"🎯 Triggering AI response: {jsonCreateResponse}");
                await sendMessageCallback(jsonCreateResponse, CancellationToken.None);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Failed to send function response");
                return false;
            }
        }

        private async Task<FunctionCallResult> HandleSearchInventory(string arguments)
        {
            _logger.LogInformation($"🔍 search_inventory called with: {arguments}");

            try
            {
                var parsed = JsonDocument.Parse(arguments);
                var searchTerm = parsed.RootElement.GetProperty("search_term").GetString();
                var maxResults = parsed.RootElement.TryGetProperty("max_results", out var maxElement) 
                    ? maxElement.GetInt32() : 5;

                if (string.IsNullOrWhiteSpace(searchTerm))
                {
                    return new FunctionCallResult
                    {
                        Success = false,
                        Output = "Please specify what product you're looking for."
                    };
                }

                var searchResult = await _inventoryService.SearchProductsAsync(searchTerm);
                
                if (!searchResult.HasResults)
                {
                    var suggestion = GetSearchSuggestion(searchTerm);
                    return new FunctionCallResult
                    {
                        Success = true,
                        Output = $"I couldn't find any products matching '{searchTerm}'. {suggestion}"
                    };
                }

                var formattedResponse = _inventoryService.FormatProductsForVoice(searchResult.Products, maxResults);
                
                return new FunctionCallResult
                {
                    Success = true,
                    Output = formattedResponse
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in HandleSearchInventory");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "I'm having trouble searching our inventory right now. Please try again.",
                    ErrorMessage = ex.Message
                };
            }
        }

        private async Task<FunctionCallResult> HandleCheckStoreHours(string arguments)
        {
            _logger.LogInformation($"🕐 check_store_hours called with: {arguments}");

            try
            {
                var parsed = JsonDocument.Parse(arguments);
                var queryType = parsed.RootElement.TryGetProperty("query_type", out var typeElement) 
                    ? typeElement.GetString() : "today";

                var response = queryType switch
                {
                    "today" => await _storeHoursService.FormatCurrentStatusAsync(),
                    "tomorrow" => await _storeHoursService.GetOpeningTimeForTomorrowAsync(),
                    "current_status" => await _storeHoursService.FormatCurrentStatusAsync(),
                    "closing_time" => await _storeHoursService.GetClosingTimeForTodayAsync(),
                    _ => await _storeHoursService.FormatCurrentStatusAsync()
                };

                return new FunctionCallResult
                {
                    Success = true,
                    Output = response
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in HandleCheckStoreHours");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "I'm having trouble checking our store hours right now.",
                    ErrorMessage = ex.Message
                };
            }
        }

        private FunctionCallResult HandleGetStoreInfo()
        {
            _logger.LogInformation("🏪 get_store_info called");

            try
            {
                var storeInfo = _storeHoursService.FormatStoreInfo();
                
                return new FunctionCallResult
                {
                    Success = true,
                    Output = storeInfo
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in HandleGetStoreInfo");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "I'm having trouble getting store information right now.",
                    ErrorMessage = ex.Message
                };
            }
        }

        private async Task<FunctionCallResult> HandleCheckProductAvailability(string arguments)
        {
            _logger.LogInformation($"📦 check_product_availability called with: {arguments}");

            try
            {
                var parsed = JsonDocument.Parse(arguments);
                var productName = parsed.RootElement.GetProperty("product_name").GetString();

                if (string.IsNullOrWhiteSpace(productName))
                {
                    return new FunctionCallResult
                    {
                        Success = false,
                        Output = "Please specify which product you'd like me to check."
                    };
                }

                var searchResult = await _inventoryService.SearchProductsAsync(productName);
                
                if (!searchResult.HasResults)
                {
                    return new FunctionCallResult
                    {
                        Success = true,
                        Output = $"I don't see '{productName}' in our current inventory. Could you describe it differently or check if we have a similar item?"
                    };
                }

                var inStockProducts = searchResult.InStockProducts;
                var outOfStockProducts = searchResult.OutOfStockProducts;

                if (inStockProducts.Any())
                {
                    var product = inStockProducts.First();
                    var stockLevel = _inventoryService.FormatStockLevels(product);
                    var output = $"Yes, we have {product.Name} in stock! It's located in {product.LocationDescription} and we have {stockLevel}. The price is ${product.CurrentPrice:F2}.";
                    
                    if (product.IsOnSale)
                    {
                        output += $" It's currently on sale - regular price is ${product.Price:F2}.";
                    }
                    
                    return new FunctionCallResult
                    {
                        Success = true,
                        Output = output
                    };
                }
                else
                {
                    var product = outOfStockProducts.First();
                    return new FunctionCallResult
                    {
                        Success = true,
                        Output = $"We do carry {product.Name}, but it's currently out of stock. The regular price is ${product.CurrentPrice:F2}. Would you like me to check for similar items?"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in HandleCheckProductAvailability");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "I'm having trouble checking product availability right now.",
                    ErrorMessage = ex.Message
                };
            }
        }

        private async Task<FunctionCallResult> HandleGetProductLocation(string arguments)
        {
            _logger.LogInformation($"📍 get_product_location called with: {arguments}");

            try
            {
                var parsed = JsonDocument.Parse(arguments);
                var productName = parsed.RootElement.GetProperty("product_name").GetString();

                if (string.IsNullOrWhiteSpace(productName))
                {
                    return new FunctionCallResult
                    {
                        Success = false,
                        Output = "Please specify which product you're looking for."
                    };
                }

                var searchResult = await _inventoryService.SearchProductsAsync(productName);
                
                if (!searchResult.HasResults)
                {
                    return new FunctionCallResult
                    {
                        Success = true,
                        Output = $"I couldn't find '{productName}' in our inventory to give you a location."
                    };
                }

                var product = searchResult.BestMatch!;
                var output = $"{product.Name} is located in {product.LocationDescription}.";
                
                if (product.IsInStock)
                {
                    var stockLevel = _inventoryService.FormatStockLevels(product);
                    output += $" We currently have {stockLevel}.";
                }
                else
                {
                    output += " However, it's currently out of stock.";
                }

                return new FunctionCallResult
                {
                    Success = true,
                    Output = output
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in HandleGetProductLocation");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "I'm having trouble looking up product locations right now.",
                    ErrorMessage = ex.Message
                };
            }
        }

        private async Task<FunctionCallResult> HandleGetCategories()
        {
            _logger.LogInformation("📂 get_categories called");

            try
            {
                var categories = await _inventoryService.GetAvailableCategoriesAsync();
                
                if (!categories.Any())
                {
                    return new FunctionCallResult
                    {
                        Success = true,
                        Output = "I'm having trouble getting our product categories right now."
                    };
                }

                var formattedCategories = string.Join(", ", categories.Take(8)); // Limit for voice
                var output = $"We carry products in these main categories: {formattedCategories}.";
                
                if (categories.Count > 8)
                {
                    output += " We have several other categories as well. What type of product are you looking for?";
                }

                return new FunctionCallResult
                {
                    Success = true,
                    Output = output
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in HandleGetCategories");
                return new FunctionCallResult
                {
                    Success = false,
                    Output = "I'm having trouble getting our product categories right now.",
                    ErrorMessage = ex.Message
                };
            }
        }

        private FunctionCallResult HandleEndCall()
        {
            _logger.LogInformation("🔚 end_call function triggered");

            return new FunctionCallResult
            {
                Success = true,
                Output = "call_ended_successfully",
                ShouldEndCall = true
            };
        }

        private string GetSearchSuggestion(string searchTerm)
        {
            var synonyms = ProductSynonyms.GetSynonyms(searchTerm);
            
            if (synonyms.Length > 1)
            {
                var alternatives = synonyms.Where(s => !s.Equals(searchTerm, StringComparison.OrdinalIgnoreCase)).Take(2);
                if (alternatives.Any())
                {
                    return $"You might try searching for {string.Join(" or ", alternatives)}.";
                }
            }

            return "Could you describe what you're looking for in a different way? For example, the brand name or what you plan to use it for?";
        }
    }
}
