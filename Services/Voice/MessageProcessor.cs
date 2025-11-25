using System.Text.Json;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Services.CDR;
using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI.Services.Voice
{
    public class MessageProcessor
    {
        private readonly IFunctionCallProcessor _functionCallProcessor;
        private readonly IAudioStreamProcessor _audioStreamProcessor;
        private readonly IVoiceSessionManager _voiceSessionManager;
        private readonly ILogger<MessageProcessor> _logger;
        private readonly string _callerId;
        private readonly ICdrTrackingService? _cdrTrackingService;

        // Call ending state with enhanced tracking
        private bool _isEndingCall = false;
        private bool _goodbyeMessageStarted = false;
        private bool _farewellSent = false;
        private DateTime _goodbyeStartTime;
        private DateTime _farewellTime;

        public MessageProcessor(
            IFunctionCallProcessor functionCallProcessor,
            IAudioStreamProcessor audioStreamProcessor,
            IVoiceSessionManager voiceSessionManager,
            ILogger<MessageProcessor> logger,
            string callerId,
            ICdrTrackingService? cdrTrackingService = null)
        {
            _functionCallProcessor = functionCallProcessor;
            _audioStreamProcessor = audioStreamProcessor;
            _voiceSessionManager = voiceSessionManager;
            _logger = logger;
            _callerId = callerId;
            _cdrTrackingService = cdrTrackingService;
        }

        public bool IsEndingCall => _isEndingCall;

        public async Task<bool> ProcessMessageAsync(string receivedMessage, AcsMediaStreamingHandler mediaStreaming)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(receivedMessage))
                {
                    _logger.LogDebug("📭 Received empty message, skipping...");
                    return true;
                }

                _logger.LogInformation($"📥 Processing hardware store message: {receivedMessage.Length} chars");

                // Record message in CDR
                _cdrTrackingService?.RecordMessage();

                using var jsonDoc = ParseJson(receivedMessage);
                if (jsonDoc == null) return false;

                var root = jsonDoc.RootElement;
                if (!root.TryGetProperty("type", out var typeElement))
                {
                    _logger.LogWarning("⚠️ Message missing 'type' property");
                    return false;
                }

                var messageType = typeElement.GetString();
                _logger.LogDebug($"🔄 Processing message type: {messageType}");

                return await RouteMessage(messageType!, root, mediaStreaming);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error processing hardware store message");
                return false;
            }
        }

        private JsonDocument? ParseJson(string message)
        {
            try
            {
                return JsonDocument.Parse(message);
            }
            catch (JsonException jsonEx)
            {
                _logger.LogError(jsonEx, $"❌ Invalid JSON received: '{message}'. Skipping message.");
                return null;
            }
        }

        private async Task<bool> RouteMessage(string messageType, JsonElement root, AcsMediaStreamingHandler mediaStreaming)
        {
            switch (messageType)
            {
                case "response.audio.delta":
                    return await HandleAudioDelta(root, mediaStreaming);

                case "input_audio_buffer.speech_started":
                    return await HandleSpeechStarted(mediaStreaming);

                case "response.function_call_arguments.done":
                    return await HandleFunctionCall(root);

                case "response.output_item.added":
                    return HandleOutputItemAdded();

                case "response.done":
                case "response.audio.done":
                    return await HandleResponseCompletion();

                case "error":
                    return HandleError(root);

                case "session.created":
                case "session.updated":
                case "response.created":
                case "conversation.item.created":
                case "input_audio_buffer.speech_stopped":
                case "input_audio_buffer.committed":
                    return HandleStatusMessage(messageType);

                default:
                    _logger.LogDebug($"🔄 Unhandled message type: {messageType}");
                    return true;
            }
        }

        private async Task<bool> HandleAudioDelta(JsonElement root, AcsMediaStreamingHandler mediaStreaming)
        {
            try
            {
                if (root.TryGetProperty("delta", out var deltaProperty))
                {
                    var delta = deltaProperty.GetString();
                    if (!string.IsNullOrEmpty(delta))
                    {
                        await _audioStreamProcessor.ProcessAudioDeltaAsync(delta, mediaStreaming);
                        return true;
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error handling audio delta");
                return false;
            }
        }

        private async Task<bool> HandleSpeechStarted(AcsMediaStreamingHandler mediaStreaming)
        {
            try
            {
                await _audioStreamProcessor.HandleVoiceActivityAsync(true, mediaStreaming);
                
                if (_farewellSent)
                {
                    _logger.LogInformation("🔚 Customer spoke after farewell - ending call immediately to prevent loop");
                    _isEndingCall = true;
                }
                
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error handling speech started");
                return false;
            }
        }

        private async Task<bool> HandleFunctionCall(JsonElement root)
        {
            try
            {
                var functionName = root.GetProperty("name").GetString();
                var callId = root.GetProperty("call_id").GetString();
                var args = root.GetProperty("arguments").ToString();

                _logger.LogInformation($"🔧 Hardware store function call: {functionName}, Call ID: {callId}");

                // Record function call in CDR
                _cdrTrackingService?.RecordFunctionCall(functionName!);

                var functionResult = await _functionCallProcessor.ProcessFunctionCallAsync(functionName!, args, callId!, _callerId);
                await _functionCallProcessor.SendFunctionResponseAsync(callId!, functionResult.Output, _voiceSessionManager.SendMessageAsync);

                if (functionResult.ShouldEndCall)
                {
                    _isEndingCall = true;
                    var farewell = TimeOfDayHelper.GetFarewell();
                    _logger.LogInformation($"🔚 Hardware store call ending requested - will use farewell: '{farewell}'");
                    _farewellTime = DateTime.Now;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error handling hardware store function call");
                return false;
            }
        }

        private bool HandleOutputItemAdded()
        {
            try
            {
                if (_isEndingCall && !_goodbyeMessageStarted)
                {
                    _goodbyeMessageStarted = true;
                    _farewellSent = true;
                    _farewellTime = DateTime.Now;
                    _goodbyeStartTime = DateTime.Now;
                    var farewell = TimeOfDayHelper.GetFarewell();
                    _logger.LogInformation($"🎤 Hardware store goodbye message started with farewell: '{farewell}' - call should end soon");
                }
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error handling output item");
                return false;
            }
        }

        private async Task<bool> HandleResponseCompletion()
        {
            try
            {
                if (_isEndingCall)
                {
                    if (_farewellSent)
                    {
                        var timeSinceFarewell = DateTime.Now - _farewellTime;
                        _logger.LogInformation($"🔚 Hardware store AI farewell completed ({timeSinceFarewell.TotalMilliseconds:F0}ms ago) - ending call immediately");
                        return true;
                    }
                    
                    _logger.LogInformation("🔚 Hardware store AI response completed - ending call");
                    
                    var delay = CalculateGoodbyeDelay();
                    _logger.LogInformation($"⏱️ Waiting {delay}ms for goodbye to complete");
                    
                    await Task.Delay(delay);
                    return true;
                }
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error handling response completion");
                return false;
            }
        }

        private bool HandleError(JsonElement root)
        {
            try
            {
                if (root.TryGetProperty("error", out var errorProperty))
                {
                    _logger.LogError($"❌ Hardware store Azure Voice Live error: {errorProperty}");
                }
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error handling error message");
                return false;
            }
        }

        private bool HandleStatusMessage(string messageType)
        {
            _logger.LogDebug($"ℹ️ Hardware store status message: {messageType}");
            return true;
        }

        private int CalculateGoodbyeDelay()
        {
            try
            {
                if (_farewellSent)
                {
                    var timeSinceFarewell = DateTime.Now - _farewellTime;
                    var remainingTime = TimeSpan.FromSeconds(3) - timeSinceFarewell;
                    
                    var delay = remainingTime.TotalMilliseconds > 0 
                        ? (int)remainingTime.TotalMilliseconds + 500
                        : 500;
                        
                    _logger.LogDebug($"🔚 Calculated farewell delay: {delay}ms (time since farewell: {timeSinceFarewell.TotalMilliseconds:F0}ms)");
                    return delay;
                }
                
                if (_goodbyeMessageStarted)
                {
                    var elapsed = DateTime.Now - _goodbyeStartTime;
                    var estimatedDuration = TimeSpan.FromSeconds(5);
                    var remaining = estimatedDuration - elapsed;
                    
                    return remaining.TotalMilliseconds > 0 
                        ? (int)remaining.TotalMilliseconds + 1500 
                        : 1000;
                }
                return 6000;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error calculating goodbye delay");
                return 1500;
            }
        }

        public void ResetCallEndingState()
        {
            _isEndingCall = false;
            _goodbyeMessageStarted = false;
            _farewellSent = false;
            _goodbyeStartTime = default;
            _farewellTime = default;
            _logger.LogDebug("🔄 Hardware store call ending state reset");
        }

        public (bool IsEnding, bool GoodbyeStarted, bool FarewellSent, TimeSpan ElapsedGoodbye, TimeSpan ElapsedFarewell) GetCallState()
        {
            var elapsedGoodbye = _goodbyeMessageStarted ? DateTime.Now - _goodbyeStartTime : TimeSpan.Zero;
            var elapsedFarewell = _farewellSent ? DateTime.Now - _farewellTime : TimeSpan.Zero;
            
            return (_isEndingCall, _goodbyeMessageStarted, _farewellSent, elapsedGoodbye, elapsedFarewell);
        }

        public void ForceEndCall()
        {
            _isEndingCall = true;
            _farewellSent = true;
            _farewellTime = DateTime.Now;
            _logger.LogWarning("⚠️ Force ending hardware store call - farewell bypass activated");
        }
    }
}
