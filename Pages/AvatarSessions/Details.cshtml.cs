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
    public class DetailsModel : PageModel
    {
        private readonly IAvatarSessionTableService? _sessionTableService;
        private readonly ILogger<DetailsModel> _logger;

        public AvatarSessionRecord? SessionRecord { get; set; }

        public DetailsModel(IAvatarSessionTableService? sessionTableService, ILogger<DetailsModel> logger)
        {
            _sessionTableService = sessionTableService;
            _logger = logger;
        }

        public async Task<IActionResult> OnGetAsync(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                _logger.LogWarning("Avatar session details requested without ID");
                return RedirectToPage("/AvatarSessions/Dashboard");
            }

            if (_sessionTableService == null)
            {
                _logger.LogWarning("Avatar session table service not available");
                return RedirectToPage("/AvatarSessions/Dashboard");
            }

            try
            {
                SessionRecord = await _sessionTableService.GetSessionAsync(id);

                if (SessionRecord == null)
                {
                    _logger.LogWarning($"Avatar session record not found: {id}");
                }

                return Page();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error loading avatar session details for {id}");
                return RedirectToPage("/AvatarSessions/Dashboard");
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
