using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using HardwareStore.VoiceAI.Services.Voice;
using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI.Pages.CDR
{
    [Authorize]
    public class BotConfigModel : PageModel
    {
        private readonly SessionConfigBuilder _configBuilder;
        private readonly IConfiguration _configuration;
        private readonly ILogger<BotConfigModel> _logger;

        // Voice settings
        public string VoiceName { get; set; } = string.Empty;
        public string VoiceType { get; set; } = string.Empty;
        public double VoiceTemperature { get; set; }

        // Audio configuration
        public string InputAudioFormat { get; set; } = string.Empty;
        public string OutputAudioFormat { get; set; } = string.Empty;
        public int InputAudioSamplingRate { get; set; }

        // VAD settings
        public string VadType { get; set; } = string.Empty;
        public double VadThreshold { get; set; }
        public int VadPrefixPaddingMs { get; set; }
        public int VadSilenceDurationMs { get; set; }
        public bool VadRemoveFillerWords { get; set; }
        public int VadMinSpeechDurationMs { get; set; }
        public int VadMaxSilenceForTurnMs { get; set; }

        // Noise reduction and echo cancellation
        public string NoiseReductionType { get; set; } = string.Empty;
        public string EchoCancellationType { get; set; } = string.Empty;

        // System instructions
        public string SystemInstructions { get; set; } = string.Empty;

        // Store context
        public string StoreName { get; set; } = string.Empty;
        public string CurrentGreeting { get; set; } = string.Empty;
        public string CurrentFarewell { get; set; } = string.Empty;
        public string TimeOfDay { get; set; } = string.Empty;

        // Azure Voice Live settings
        public string AzureVoiceLiveEndpoint { get; set; } = string.Empty;
        public string VoiceLiveModel { get; set; } = string.Empty;

        public BotConfigModel(
            SessionConfigBuilder configBuilder,
            IConfiguration configuration,
            ILogger<BotConfigModel> logger)
        {
            _configBuilder = configBuilder;
            _configuration = configuration;
            _logger = logger;
        }

        public void OnGet()
        {
            try
            {
                // Get store context
                StoreName = _configuration["StoreName"] ?? "Hardware Store";
                CurrentGreeting = TimeOfDayHelper.GetGreeting();
                CurrentFarewell = TimeOfDayHelper.GetFarewell();
                TimeOfDay = TimeOfDayHelper.GetTimeOfDay();

                // Get Azure Voice Live settings
                AzureVoiceLiveEndpoint = _configuration["AzureVoiceLiveEndpoint"] ?? "Not configured";
                VoiceLiveModel = _configuration["VoiceLiveModel"] ?? "Not configured";

                // Build a session config to extract settings
                var sessionConfig = _configBuilder.BuildSessionUpdateObject();
                var sessionConfigJson = System.Text.Json.JsonSerializer.Serialize(sessionConfig, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                var configDoc = System.Text.Json.JsonDocument.Parse(sessionConfigJson);

                var session = configDoc.RootElement.GetProperty("session");

                // Extract voice settings
                if (session.TryGetProperty("voice", out var voice))
                {
                    VoiceName = voice.GetProperty("name").GetString() ?? "Not configured";
                    VoiceType = voice.GetProperty("type").GetString() ?? "Not configured";
                    VoiceTemperature = voice.GetProperty("temperature").GetDouble();
                }

                // Extract audio configuration
                InputAudioFormat = session.GetProperty("input_audio_format").GetString() ?? "Not configured";
                OutputAudioFormat = session.GetProperty("output_audio_format").GetString() ?? "Not configured";
                InputAudioSamplingRate = session.GetProperty("input_audio_sampling_rate").GetInt32();

                // Extract VAD settings
                if (session.TryGetProperty("turn_detection", out var vad))
                {
                    VadType = vad.GetProperty("type").GetString() ?? "Not configured";
                    VadThreshold = vad.GetProperty("threshold").GetDouble();
                    VadPrefixPaddingMs = vad.GetProperty("prefix_padding_ms").GetInt32();
                    VadSilenceDurationMs = vad.GetProperty("silence_duration_ms").GetInt32();
                    VadRemoveFillerWords = vad.GetProperty("remove_filler_words").GetBoolean();
                    VadMinSpeechDurationMs = vad.GetProperty("min_speech_duration_ms").GetInt32();
                    VadMaxSilenceForTurnMs = vad.GetProperty("max_silence_for_turn_ms").GetInt32();
                }

                // Extract noise reduction settings
                if (session.TryGetProperty("input_audio_noise_reduction", out var noiseReduction))
                {
                    NoiseReductionType = noiseReduction.GetProperty("type").GetString() ?? "Not configured";
                }

                // Extract echo cancellation settings
                if (session.TryGetProperty("input_audio_echo_cancellation", out var echoCancellation))
                {
                    EchoCancellationType = echoCancellation.GetProperty("type").GetString() ?? "Not configured";
                }

                // Extract system instructions
                SystemInstructions = session.GetProperty("instructions").GetString() ?? "Not configured";

                _logger.LogInformation("Bot configuration page loaded successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading bot configuration");
                SystemInstructions = "Error loading configuration";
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
