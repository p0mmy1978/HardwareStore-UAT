using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authorization;

namespace HardwareStore.VoiceAI.Pages.Avatar
{
    [AllowAnonymous]  // Avatar interface is public-facing
    public class IndexModel : PageModel
    {
        public void OnGet()
        {
            // Page initialization
        }
    }
}
