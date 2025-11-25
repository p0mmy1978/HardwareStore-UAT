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
    public class DetailsModel : PageModel
    {
        private readonly ICdrTableService _cdrTableService;
        private readonly ILogger<DetailsModel> _logger;

        public CallDetailRecord? CallRecord { get; set; }

        public DetailsModel(ICdrTableService cdrTableService, ILogger<DetailsModel> logger)
        {
            _cdrTableService = cdrTableService;
            _logger = logger;
        }

        public async Task<IActionResult> OnGetAsync(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                _logger.LogWarning("Call details requested without ID");
                return RedirectToPage("/CDR/Dashboard");
            }

            try
            {
                CallRecord = await _cdrTableService.GetCdrAsync(id);

                if (CallRecord == null)
                {
                    _logger.LogWarning($"Call record not found: {id}");
                }

                return Page();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error loading call details for {id}");
                return RedirectToPage("/CDR/Dashboard");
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
