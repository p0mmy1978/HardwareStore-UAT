using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using HardwareStore.VoiceAI.Services.Auth;

namespace HardwareStore.VoiceAI.Pages
{
    public class LoginModel : PageModel
    {
        private readonly IUserAuthenticationService _authService;
        private readonly ILogger<LoginModel> _logger;

        [BindProperty]
        [Required]
        public string Username { get; set; } = string.Empty;

        [BindProperty]
        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public string? ErrorMessage { get; set; }

        public LoginModel(IUserAuthenticationService authService, ILogger<LoginModel> logger)
        {
            _authService = authService;
            _logger = logger;
        }

        public void OnGet()
        {
            // Display login page
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                ErrorMessage = "Please enter both username and password.";
                return Page();
            }

            try
            {
                // Validate credentials
                var isValid = await _authService.ValidateCredentialsAsync(Username, Password);

                if (!isValid)
                {
                    ErrorMessage = "Invalid username or password.";
                    _logger.LogWarning($"Failed login attempt for username: {Username}");
                    return Page();
                }

                // Get user details
                var user = await _authService.GetUserAsync(Username);
                var role = user?.Role ?? "User";

                // Create claims
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, Username),
                    new Claim(ClaimTypes.Role, role)
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                };

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity),
                    authProperties);

                _logger.LogInformation($"User '{Username}' logged in successfully");

                return RedirectToPage("/CDR/Dashboard");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login");
                ErrorMessage = "An error occurred during login. Please try again.";
                return Page();
            }
        }
    }
}
