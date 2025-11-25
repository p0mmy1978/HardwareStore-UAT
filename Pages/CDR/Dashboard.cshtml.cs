using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.CDR;

namespace HardwareStore.VoiceAI.Pages.CDR
{
    [Authorize]
    public class DashboardModel : PageModel
    {
        private readonly ICdrTableService _cdrTableService;
        private readonly ILogger<DashboardModel> _logger;

        public List<CallDetailRecord> CallRecords { get; set; } = new List<CallDetailRecord>();
        public int TotalCalls { get; set; }
        public string AverageDuration { get; set; } = "0:00";
        public string SuccessRate { get; set; } = "0%";
        public int TodaysCalls { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? StartDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? EndDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? PhoneNumber { get; set; }

        public DashboardModel(ICdrTableService cdrTableService, ILogger<DashboardModel> logger)
        {
            _cdrTableService = cdrTableService;
            _logger = logger;
        }

        public async Task OnGetAsync()
        {
            try
            {
                // Load call records based on filters
                if (!string.IsNullOrWhiteSpace(PhoneNumber))
                {
                    CallRecords = await _cdrTableService.GetCdrsByPhoneNumberAsync(PhoneNumber, 100);
                }
                else if (StartDate.HasValue || EndDate.HasValue)
                {
                    var start = StartDate ?? DateTime.UtcNow.AddDays(-30);
                    var end = EndDate ?? DateTime.UtcNow;
                    CallRecords = await _cdrTableService.GetCdrsByDateRangeAsync(start, end.AddDays(1), 100);
                }
                else
                {
                    CallRecords = await _cdrTableService.GetAllCdrsAsync(100);
                }

                // Calculate statistics
                TotalCalls = CallRecords.Count;

                var completedCalls = CallRecords.Where(c => c.CallEndTime.HasValue).ToList();
                if (completedCalls.Any())
                {
                    var avgDuration = TimeSpan.FromSeconds(completedCalls.Average(c => c.Duration.TotalSeconds));
                    AverageDuration = $"{(int)avgDuration.TotalMinutes}:{avgDuration.Seconds:D2}";

                    var successfulCalls = completedCalls.Count(c =>
                        c.CallOutcome.Contains("Completed", StringComparison.OrdinalIgnoreCase) &&
                        !c.CallOutcome.Contains("Failed", StringComparison.OrdinalIgnoreCase));
                    SuccessRate = $"{(successfulCalls * 100.0 / completedCalls.Count):F0}%";
                }

                var today = DateTime.UtcNow.Date;
                TodaysCalls = CallRecords.Count(c => c.CallStartTime.Date == today);

                _logger.LogInformation($"Dashboard loaded: {TotalCalls} calls, {TodaysCalls} today");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading dashboard");
                CallRecords = new List<CallDetailRecord>();
            }
        }

        public async Task<IActionResult> OnPostLogoutAsync()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            _logger.LogInformation($"User '{User.Identity?.Name}' logged out");
            return RedirectToPage("/Login");
        }
    }
}
