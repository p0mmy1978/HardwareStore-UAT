using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.Avatar;

namespace HardwareStore.VoiceAI.Pages.AvatarSessions
{
    [Authorize]
    public class DashboardModel : PageModel
    {
        private readonly IAvatarSessionTableService? _sessionTableService;
        private readonly ILogger<DashboardModel> _logger;

        public List<AvatarSessionRecord> SessionRecords { get; set; } = new List<AvatarSessionRecord>();
        public int TotalSessions { get; set; }
        public string AverageDuration { get; set; } = "0:00";
        public string SuccessRate { get; set; } = "0%";
        public int TodaysSessions { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? StartDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? EndDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? UserIdentifier { get; set; }

        public DashboardModel(IAvatarSessionTableService? sessionTableService, ILogger<DashboardModel> logger)
        {
            _sessionTableService = sessionTableService;
            _logger = logger;
        }

        public async Task OnGetAsync()
        {
            try
            {
                if (_sessionTableService == null)
                {
                    _logger.LogWarning("Avatar session table service not available");
                    SessionRecords = new List<AvatarSessionRecord>();
                    return;
                }

                // Load session records based on filters
                if (!string.IsNullOrWhiteSpace(UserIdentifier))
                {
                    SessionRecords = await _sessionTableService.GetSessionsByUserAsync(UserIdentifier, 100);
                }
                else if (StartDate.HasValue || EndDate.HasValue)
                {
                    var start = StartDate ?? DateTime.UtcNow.AddDays(-30);
                    var end = EndDate ?? DateTime.UtcNow;
                    SessionRecords = await _sessionTableService.GetSessionsByDateRangeAsync(start, end.AddDays(1), 100);
                }
                else
                {
                    SessionRecords = await _sessionTableService.GetAllSessionsAsync(100);
                }

                // Calculate statistics
                TotalSessions = SessionRecords.Count;

                var completedSessions = SessionRecords.Where(s => s.SessionEndTime.HasValue).ToList();
                if (completedSessions.Any())
                {
                    var avgDuration = TimeSpan.FromSeconds(completedSessions.Average(s => s.Duration.TotalSeconds));
                    AverageDuration = $"{(int)avgDuration.TotalMinutes}:{avgDuration.Seconds:D2}";

                    var successfulSessions = completedSessions.Count(s =>
                        s.SessionOutcome.Contains("Completed", StringComparison.OrdinalIgnoreCase) &&
                        !s.SessionOutcome.Contains("Error", StringComparison.OrdinalIgnoreCase));
                    SuccessRate = $"{(successfulSessions * 100.0 / completedSessions.Count):F0}%";
                }

                var today = DateTime.UtcNow.Date;
                TodaysSessions = SessionRecords.Count(s => s.SessionStartTime.Date == today);

                _logger.LogInformation($"Avatar Sessions Dashboard loaded: {TotalSessions} sessions, {TodaysSessions} today");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading avatar sessions dashboard");
                SessionRecords = new List<AvatarSessionRecord>();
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
