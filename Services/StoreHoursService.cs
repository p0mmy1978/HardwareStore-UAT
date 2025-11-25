using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Services.StoreHoursServices;

namespace HardwareStore.VoiceAI.Services
{
    public class StoreHoursService : IStoreHoursService
    {
        private readonly StoreHoursTableService _tableService;
        private readonly IHolidayService _holidayService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<StoreHoursService> _logger;

        public StoreHoursService(
            StoreHoursTableService tableService,
            IHolidayService holidayService,
            IConfiguration configuration,
            ILogger<StoreHoursService> logger)
        {
            _tableService = tableService;
            _holidayService = holidayService;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<StoreHours> GetTodaysHoursAsync()
        {
            try
            {
                var today = DateTime.Today;
                _logger.LogInformation($"🕐 Getting store hours for today: {today.DayOfWeek}");

                // Check if today is a holiday
                var holiday = await _holidayService.GetHolidayAsync(today);
                if (holiday != null)
                {
                    _logger.LogInformation($"🎉 Today is a holiday: {holiday.HolidayName}");
                    return new StoreHours
                    {
                        DayOfWeek = today.DayOfWeek.ToString().ToLowerInvariant(),
                        IsClosed = true,
                        IsHoliday = true,
                        HolidayName = holiday.HolidayName
                    };
                }

                // Get regular hours for today
                var dayOfWeek = today.DayOfWeek.ToString().ToLowerInvariant();
                var hours = await _tableService.GetHoursForDayAsync(dayOfWeek);
                
                if (hours != null)
                {
                    _logger.LogInformation($"✅ Found hours for {today.DayOfWeek}: {hours.GetHoursDisplay()}");
                }
                else
                {
                    _logger.LogWarning($"⚠️ No hours found for {today.DayOfWeek}");
                    // Default to closed if no hours found
                    hours = new StoreHours
                    {
                        DayOfWeek = dayOfWeek,
                        IsClosed = true
                    };
                }

                return hours;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error getting today's hours");
                return new StoreHours { DayOfWeek = DateTime.Today.DayOfWeek.ToString().ToLowerInvariant(), IsClosed = true };
            }
        }

        public async Task<StoreHours> GetHoursForDateAsync(DateTime date)
        {
            try
            {
                _logger.LogInformation($"🕐 Getting store hours for: {date:yyyy-MM-dd} ({date.DayOfWeek})");

                // Check for holiday first
                var holiday = await _holidayService.GetHolidayAsync(date);
                if (holiday != null)
                {
                    return new StoreHours
                    {
                        DayOfWeek = date.DayOfWeek.ToString().ToLowerInvariant(),
                        IsClosed = true,
                        IsHoliday = true,
                        HolidayName = holiday.HolidayName
                    };
                }

                var dayOfWeek = date.DayOfWeek.ToString().ToLowerInvariant();
                var hours = await _tableService.GetHoursForDayAsync(dayOfWeek);
                
                return hours ?? new StoreHours { DayOfWeek = dayOfWeek, IsClosed = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error getting hours for {date:yyyy-MM-dd}");
                return new StoreHours { DayOfWeek = date.DayOfWeek.ToString().ToLowerInvariant(), IsClosed = true };
            }
        }

        public async Task<bool> IsCurrentlyOpenAsync()
        {
            try
            {
                var todaysHours = await GetTodaysHoursAsync();
                var isOpen = todaysHours.IsOpenNow();
                
                _logger.LogInformation($"🏪 Store currently open: {isOpen}");
                return isOpen;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error checking if store is currently open");
                return false; // Default to closed on error
            }
        }

        public async Task<string> GetClosingTimeForTodayAsync()
        {
            try
            {
                var todaysHours = await GetTodaysHoursAsync();
                
                if (todaysHours.IsClosed)
                {
                    return todaysHours.IsHoliday 
                        ? $"We're closed today for {todaysHours.HolidayName}"
                        : "We're closed today";
                }

                return $"We close at {todaysHours.CloseTime} today";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error getting closing time");
                return "I'm sorry, I can't check our hours right now";
            }
        }

        public async Task<string> GetOpeningTimeForTomorrowAsync()
        {
            try
            {
                var tomorrow = DateTime.Today.AddDays(1);
                var tomorrowHours = await GetHoursForDateAsync(tomorrow);
                
                if (tomorrowHours.IsClosed)
                {
                    return tomorrowHours.IsHoliday 
                        ? $"We're closed tomorrow for {tomorrowHours.HolidayName}"
                        : "We're closed tomorrow";
                }

                return $"We open at {tomorrowHours.OpenTime} tomorrow";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error getting tomorrow's opening time");
                return "I'm sorry, I can't check tomorrow's hours right now";
            }
        }

        public async Task<List<StoreHours>> GetWeeklyHoursAsync()
        {
            try
            {
                _logger.LogInformation("📅 Getting weekly store hours");
                
                var weeklyHours = new List<StoreHours>();
                var startOfWeek = DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek);
                
                for (int i = 0; i < 7; i++)
                {
                    var date = startOfWeek.AddDays(i);
                    var hours = await GetHoursForDateAsync(date);
                    weeklyHours.Add(hours);
                }
                
                _logger.LogInformation($"📅 Retrieved hours for {weeklyHours.Count} days");
                return weeklyHours;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error getting weekly hours");
                return new List<StoreHours>();
            }
        }

        public string FormatStoreInfo()
        {
            var storeName = _configuration["StoreName"] ?? "Hardware Store";
            var storePhone = _configuration["StorePhone"] ?? "";
            var storeAddress = _configuration["StoreAddress"] ?? "";
            
            var info = new List<string> { storeName };
            
            if (!string.IsNullOrWhiteSpace(storeAddress))
            {
                info.Add($"We're located at {storeAddress}");
            }
            
            if (!string.IsNullOrWhiteSpace(storePhone))
            {
                info.Add($"Our phone number is {storePhone}");
            }
            
            return string.Join(". ", info);
        }

        public async Task<string> FormatCurrentStatusAsync()
        {
            try
            {
                var todaysHours = await GetTodaysHoursAsync();
                var isCurrentlyOpen = await IsCurrentlyOpenAsync();
                var storeName = _configuration["StoreName"] ?? "our store";
                
                if (todaysHours.IsClosed)
                {
                    var reopenInfo = await GetOpeningTimeForTomorrowAsync();
                    return todaysHours.IsHoliday 
                        ? $"{storeName} is closed today for {todaysHours.HolidayName}. {reopenInfo}."
                        : $"{storeName} is closed today. {reopenInfo}.";
                }
                
                if (isCurrentlyOpen)
                {
                    var now = DateTime.Now;
                    var closeTime = todaysHours.CloseTimeSpan;
                    
                    if (closeTime.HasValue)
                    {
                        var timeUntilClose = closeTime.Value - now.TimeOfDay;
                        
                        if (timeUntilClose.TotalHours < 1)
                        {
                            return $"{storeName} is open now but we close in about {timeUntilClose.Minutes} minutes at {todaysHours.CloseTime}.";
                        }
                        else
                        {
                            return $"{storeName} is open now until {todaysHours.CloseTime}.";
                        }
                    }
                    
                    return $"{storeName} is open now.";
                }
                else
                {
                    var openTime = todaysHours.OpenTimeSpan;
                    if (openTime.HasValue)
                    {
                        var now = DateTime.Now.TimeOfDay;
                        
                        if (now < openTime.Value)
                        {
                            return $"{storeName} opens at {todaysHours.OpenTime} today.";
                        }
                        else
                        {
                            return $"{storeName} closed at {todaysHours.CloseTime} today. " + await GetOpeningTimeForTomorrowAsync() + ".";
                        }
                    }
                    
                    return $"{storeName} is currently closed.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error formatting current status");
                return "I'm sorry, I can't check our current store status right now.";
            }
        }
    }
}
