using Azure.Data.Tables;
using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.StoreHoursServices
{
    public class StoreHoursTableService
    {
        private readonly TableClient _tableClient;
        private readonly ILogger<StoreHoursTableService> _logger;

        public StoreHoursTableService(IConfiguration configuration, ILogger<StoreHoursTableService> logger)
        {
            _logger = logger;
            
            var tableServiceUri = new Uri(configuration["StorageUri"]!);
            _tableClient = new TableClient(
                tableServiceUri,
                configuration["StoreHoursTableName"]!,
                new TableSharedKeyCredential(
                    configuration["StorageAccountName"]!,
                    configuration["StorageAccountKey"]!));
        }

        public async Task<StoreHours?> GetHoursForDayAsync(string dayOfWeek)
        {
            try
            {
                _logger.LogDebug($"Getting hours for: {dayOfWeek}");
                
                var result = await _tableClient.GetEntityIfExistsAsync<TableEntity>("hours", dayOfWeek.ToLowerInvariant());
                
                if (result.HasValue)
                {
                    return ConvertToStoreHours(result.Value);
                }
                
                _logger.LogWarning($"No hours found for: {dayOfWeek}");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error getting hours for: {dayOfWeek}");
                return null;
            }
        }

        public async Task<List<StoreHours>> GetAllHoursAsync()
        {
            try
            {
                _logger.LogDebug("Getting all store hours");
                
                var hours = new List<StoreHours>();
                
                var query = _tableClient.QueryAsync<TableEntity>(
                    filter: "PartitionKey eq 'hours'",
                    maxPerPage: 10);
                
                await foreach (var entity in query)
                {
                    var storeHours = ConvertToStoreHours(entity);
                    if (storeHours != null)
                    {
                        hours.Add(storeHours);
                    }
                }
                
                // Order by day of week
                var dayOrder = new Dictionary<string, int>
                {
                    ["sunday"] = 0,
                    ["monday"] = 1,
                    ["tuesday"] = 2,
                    ["wednesday"] = 3,
                    ["thursday"] = 4,
                    ["friday"] = 5,
                    ["saturday"] = 6
                };
                
                return hours.OrderBy(h => dayOrder.GetValueOrDefault(h.DayOfWeek.ToLowerInvariant(), 7)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting all store hours");
                return new List<StoreHours>();
            }
        }

        public async Task<bool> UpdateHoursAsync(StoreHours storeHours)
        {
            try
            {
                _logger.LogInformation($"Updating hours for: {storeHours.DayOfWeek}");
                
                var entity = new TableEntity("hours", storeHours.DayOfWeek.ToLowerInvariant())
                {
                    ["OpenTime"] = storeHours.OpenTime,
                    ["CloseTime"] = storeHours.CloseTime,
                    ["IsClosed"] = storeHours.IsClosed,
                    ["IsHoliday"] = storeHours.IsHoliday,
                    ["HolidayName"] = storeHours.HolidayName
                };
                
                await _tableClient.UpsertEntityAsync(entity);
                _logger.LogInformation($"Successfully updated hours for: {storeHours.DayOfWeek}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating hours for: {storeHours.DayOfWeek}");
                return false;
            }
        }

        public async Task<bool> SetHolidayHoursAsync(string dayOfWeek, string holidayName, bool isClosed = true)
        {
            try
            {
                _logger.LogInformation($"Setting holiday hours for: {dayOfWeek} ({holidayName})");
                
                var entity = new TableEntity("hours", dayOfWeek.ToLowerInvariant())
                {
                    ["OpenTime"] = "",
                    ["CloseTime"] = "",
                    ["IsClosed"] = isClosed,
                    ["IsHoliday"] = true,
                    ["HolidayName"] = holidayName
                };
                
                await _tableClient.UpsertEntityAsync(entity);
                _logger.LogInformation($"Successfully set holiday hours for: {dayOfWeek}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error setting holiday hours for: {dayOfWeek}");
                return false;
            }
        }

        public async Task<bool> ClearHolidayHoursAsync(string dayOfWeek, string normalOpenTime, string normalCloseTime)
        {
            try
            {
                _logger.LogInformation($"Clearing holiday hours for: {dayOfWeek}");
                
                var entity = new TableEntity("hours", dayOfWeek.ToLowerInvariant())
                {
                    ["OpenTime"] = normalOpenTime,
                    ["CloseTime"] = normalCloseTime,
                    ["IsClosed"] = false,
                    ["IsHoliday"] = false,
                    ["HolidayName"] = ""
                };
                
                await _tableClient.UpsertEntityAsync(entity);
                _logger.LogInformation($"Successfully cleared holiday hours for: {dayOfWeek}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error clearing holiday hours for: {dayOfWeek}");
                return false;
            }
        }

        private StoreHours? ConvertToStoreHours(TableEntity entity)
        {
            try
            {
                return new StoreHours
                {
                    DayOfWeek = entity.RowKey,
                    OpenTime = entity.GetString("OpenTime") ?? "",
                    CloseTime = entity.GetString("CloseTime") ?? "",
                    IsClosed = entity.GetBoolean("IsClosed") ?? false,
                    IsHoliday = entity.GetBoolean("IsHoliday") ?? false,
                    HolidayName = entity.GetString("HolidayName")
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error converting entity to store hours: {entity.RowKey}");
                return null;
            }
        }

        public async Task<bool> InitializeDefaultHoursAsync()
        {
            try
            {
                _logger.LogInformation("Initializing default store hours");
                
                var defaultHours = new List<StoreHours>
                {
                    new() { DayOfWeek = "monday", OpenTime = "07:00", CloseTime = "20:00", IsClosed = false },
                    new() { DayOfWeek = "tuesday", OpenTime = "07:00", CloseTime = "20:00", IsClosed = false },
                    new() { DayOfWeek = "wednesday", OpenTime = "07:00", CloseTime = "20:00", IsClosed = false },
                    new() { DayOfWeek = "thursday", OpenTime = "07:00", CloseTime = "20:00", IsClosed = false },
                    new() { DayOfWeek = "friday", OpenTime = "07:00", CloseTime = "20:00", IsClosed = false },
                    new() { DayOfWeek = "saturday", OpenTime = "08:00", CloseTime = "18:00", IsClosed = false },
                    new() { DayOfWeek = "sunday", OpenTime = "10:00", CloseTime = "17:00", IsClosed = false }
                };
                
                foreach (var hours in defaultHours)
                {
                    await UpdateHoursAsync(hours);
                }
                
                _logger.LogInformation("Successfully initialized default store hours");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing default store hours");
                return false;
            }
        }
    }
}
