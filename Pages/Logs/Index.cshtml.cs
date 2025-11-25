using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using HardwareStore.VoiceAI.Services.Logs;

namespace HardwareStore.VoiceAI.Pages.Logs
{
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly ILogViewerService _logViewerService;
        private readonly ILogger<IndexModel> _logger;

        public IndexModel(ILogViewerService logViewerService, ILogger<IndexModel> logger)
        {
            _logViewerService = logViewerService;
            _logger = logger;
        }

        public List<LogFileInfo> LogFiles { get; set; } = new();
        public List<LogEntry> LogEntries { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string? SelectedFile { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? LevelFilter { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? SearchText { get; set; }

        [BindProperty(SupportsGet = true)]
        public int MaxLines { get; set; } = 1000;

        public string? ErrorMessage { get; set; }

        public async Task OnGetAsync()
        {
            // Get list of log files
            LogFiles = _logViewerService.GetLogFiles();

            // If no file selected, select the most recent one
            if (string.IsNullOrWhiteSpace(SelectedFile) && LogFiles.Count > 0)
            {
                SelectedFile = LogFiles.First().FileName;
            }

            // Load log entries if a file is selected
            if (!string.IsNullOrWhiteSpace(SelectedFile))
            {
                var (success, entries, errorMessage) = await _logViewerService.ReadLogFileAsync(
                    SelectedFile,
                    MaxLines,
                    LevelFilter,
                    SearchText
                );

                if (success)
                {
                    LogEntries = entries;
                }
                else
                {
                    ErrorMessage = errorMessage;
                    _logger.LogError($"Error loading log file: {errorMessage}");
                }
            }
        }

        public async Task<IActionResult> OnGetDownloadAsync(string fileName)
        {
            var (success, fileStream, errorMessage) = await _logViewerService.DownloadLogFileAsync(fileName);

            if (success && fileStream != null)
            {
                return File(fileStream, "text/plain", fileName);
            }

            ErrorMessage = errorMessage;
            return RedirectToPage();
        }
    }
}
