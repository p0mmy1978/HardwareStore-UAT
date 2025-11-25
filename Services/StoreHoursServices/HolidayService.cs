using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.Interfaces;

namespace HardwareStore.VoiceAI.Services.StoreHoursServices
{
    public class HolidayService : IHolidayService
    {
        private readonly ILogger<HolidayService> _logger;
        private readonly Dictionary<DateTime, string> _holidays;

        public HolidayService(ILogger<HolidayService> logger)
        {
            _logger = logger;
            _holidays = InitializeHolidays();
        }

        public async Task<Holiday?> GetHolidayAsync(DateTime date)
        {
            try
            {
                _logger.LogDebug($"Checking for holiday on: {date:yyyy-MM-dd}");
                
                var dateOnly = date.Date;
                
                if (_holidays.TryGetValue(dateOnly, out var holidayName))
                {
                    _logger.LogInformation($"Found holiday: {holidayName} on {date:yyyy-MM-dd}");
                    return new Holiday
                    {
                        Date = dateOnly,
                        HolidayName = holidayName,
                        IsClosed = true
                    };
                }
                
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error checking for holiday on: {date:yyyy-MM-dd}");
                return null;
            }
        }

        public bool IsHoliday(DateTime date)
        {
            return _holidays.ContainsKey(date.Date);
        }

        private Dictionary<DateTime, string> InitializeHolidays()
        {
            var currentYear = DateTime.Now.Year;
            var holidays = new Dictionary<DateTime, string>();

            holidays[new DateTime(currentYear, 1, 1)] = "New Year's Day";
            holidays[new DateTime(currentYear, 7, 4)] = "Independence Day";
            holidays[new DateTime(currentYear, 12, 25)] = "Christmas Day";

            return holidays;
        }
    }

    public class Holiday
    {
        public DateTime Date { get; set; }
        public string HolidayName { get; set; } = string.Empty;
        public bool IsClosed { get; set; } = true;
    }
}
