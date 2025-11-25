using Azure.Communication.CallAutomation;
using HardwareStore.VoiceAI.Models;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Services.Voice;
using HardwareStore.VoiceAI.Services.CDR;
using HardwareStore.VoiceAI.Services.Recording;
using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI
{
    public class HardwareStoreVoiceService
    {
        private readonly AcsMediaStreamingHandler _mediaStreaming;
        private readonly IConfiguration _configuration;
        private readonly ILogger<HardwareStoreVoiceService> _logger;
        private readonly string _callerId;
        private readonly string _callId;

        // Core services
        private readonly IVoiceSessionManager _voiceSessionManager;
        private readonly IAudioStreamProcessor _audioStreamProcessor;
        private readonly MessageProcessor _messageProcessor;
        private readonly CallFlowManager _callFlowManager;
        private readonly ICdrTrackingService? _cdrTrackingService;
        private readonly ICallRecordingService? _callRecordingService;
        private readonly Dictionary<string, string>? _serverCallIds;
        private string? _recordingId;

        // Processing control
        private readonly CancellationTokenSource _cancellationTokenSource;
        
        // Session state management
        private volatile bool _sessionReady = false;
        private readonly object _sessionLock = new object();
        private readonly Queue<byte[]> _pendingAudioBuffer = new Queue<byte[]>();
        private const int MAX_PENDING_AUDIO_PACKETS = 100;

        public HardwareStoreVoiceService(
            AcsMediaStreamingHandler mediaStreaming,
            IConfiguration configuration,
            ILogger<HardwareStoreVoiceService> logger,
            string callerId,
            CallAutomationClient callAutomationClient,
            Dictionary<string, string> activeCallConnections,
            IInventoryLookupService inventoryLookupService,
            IStoreHoursService storeHoursService,
            ICallManagementService callManagementService,
            IFunctionCallProcessor functionCallProcessor,
            IAudioStreamProcessor audioStreamProcessor,
            IVoiceSessionManager voiceSessionManager,
            ILoggerFactory loggerFactory,
            ICdrTrackingService? cdrTrackingService = null,
            ICallRecordingService? callRecordingService = null,
            Dictionary<string, string>? serverCallIds = null)
        {
            _mediaStreaming = mediaStreaming;
            _configuration = configuration;
            _logger = logger;
            _callerId = callerId;
            _callId = Guid.NewGuid().ToString();
            _voiceSessionManager = voiceSessionManager;
            _audioStreamProcessor = audioStreamProcessor;
            _cdrTrackingService = cdrTrackingService;
            _callRecordingService = callRecordingService;
            _serverCallIds = serverCallIds;
            _cancellationTokenSource = new CancellationTokenSource();

            var storeName = _configuration["StoreName"] ?? "Hardware Store";
            _logger.LogInformation($"{storeName} Voice Service initializing for caller: {_callerId}, CallId: {_callId}");

            // Start CDR tracking
            _cdrTrackingService?.StartCall(_callId, _callerId);

            // Initialize call management
            callManagementService.Initialize(callAutomationClient, activeCallConnections);

            // Create specialized processors with correctly typed loggers
            _messageProcessor = new MessageProcessor(
                functionCallProcessor,
                audioStreamProcessor,
                voiceSessionManager,
                loggerFactory.CreateLogger<MessageProcessor>(),
                callerId,
                cdrTrackingService);

            _callFlowManager = new CallFlowManager(
                callManagementService,
                voiceSessionManager,
                loggerFactory.CreateLogger<CallFlowManager>(),
                callerId);

            // Start the AI session initialization
            _ = Task.Run(async () => await InitializeAISessionAsync());
        }

        private async Task InitializeAISessionAsync()
        {
            try
            {
                var storeName = _configuration["StoreName"] ?? "Hardware Store";
                _logger.LogInformation($"Starting {storeName} AI session initialization...");
                
                // Get configuration
                var config = GetVoiceConfiguration();
                if (!ValidateConfiguration(config.ApiKey, config.Endpoint, config.Model))
                {
                    throw new InvalidOperationException("Invalid Azure Voice Live configuration");
                }

                // Connect to Azure Voice Live
                _logger.LogInformation("Connecting to Azure Voice Live...");
                var connected = await _voiceSessionManager.ConnectAsync(config.Endpoint!, config.ApiKey!, config.Model!);
                if (!connected)
                {
                    throw new InvalidOperationException("Failed to connect to Azure Voice Live");
                }

                // Configure session
                _logger.LogInformation($"Configuring {storeName} AI session...");
                var sessionConfig = CreateSessionConfig();
                var sessionUpdated = await _voiceSessionManager.UpdateSessionAsync(sessionConfig);
                if (!sessionUpdated)
                {
                    throw new InvalidOperationException("Failed to update Azure Voice Live session");
                }

                // Wait a moment for session to be fully established
                await Task.Delay(500);

                // Mark session as ready BEFORE starting conversation processing
                lock (_sessionLock)
                {
                    _sessionReady = true;
                    _logger.LogInformation("Hardware store session ready - audio processing enabled");
                }

                // Mark session established in CDR
                _cdrTrackingService?.SetSessionEstablished(true);

                // Start call recording if service is available
                if (_callRecordingService != null && _serverCallIds != null)
                {
                    try
                    {
                        // Look up server call ID from dictionary (it may have been added after service creation)
                        string? serverCallId = null;
                        if (_serverCallIds.TryGetValue(_callerId, out serverCallId) && !string.IsNullOrEmpty(serverCallId))
                        {
                            _logger.LogInformation($"🎙️ Starting call recording for server call ID: {serverCallId}");
                            var (success, recordingId, errorMessage) = await _callRecordingService.StartRecordingAsync(serverCallId);
                            if (success && recordingId != null)
                            {
                                _recordingId = recordingId;
                                _cdrTrackingService?.SetRecordingId(recordingId);
                                _logger.LogInformation($"🎙️ Call recording started: {recordingId}");
                            }
                            else
                            {
                                _cdrTrackingService?.SetRecordingError(errorMessage ?? "Failed to start recording");
                                _logger.LogWarning($"⚠️ Failed to start recording: {errorMessage}");
                            }
                        }
                        else
                        {
                            _logger.LogWarning($"⚠️ Server call ID not yet available for caller {_callerId}, recording will not start");
                            _cdrTrackingService?.SetRecordingError("Server call ID not available when attempting to start recording");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error starting call recording");
                        _cdrTrackingService?.SetRecordingError($"Exception starting recording: {ex.Message}");
                    }
                }
                else
                {
                    _logger.LogDebug("Call recording not available - service or server call IDs dictionary missing");
                }

                // Process any buffered audio data
                await ProcessPendingAudioAsync();

                // Start conversation processing
                _logger.LogInformation($"Starting {storeName} conversation processing...");
                StartConversationProcessing();
                
                // Start initial response
                await Task.Delay(200); // Brief pause for stability
                var responseStarted = await _voiceSessionManager.StartResponseAsync();
                if (!responseStarted)
                {
                    _logger.LogWarning("Failed to start initial response, but continuing...");
                }
                
                _logger.LogInformation($"{storeName} AI session initialization completed successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Hardware store AI session initialization failed");
                _cdrTrackingService?.SetError($"Session initialization failed: {ex.Message}");
                throw;
            }
        }

        private async Task ProcessPendingAudioAsync()
        {
            lock (_sessionLock)
            {
                if (_pendingAudioBuffer.Count > 0)
                {
                    _logger.LogInformation($"Processing {_pendingAudioBuffer.Count} buffered audio packets");
                }
            }

            var processedCount = 0;
            while (true)
            {
                byte[]? audioData;
                lock (_sessionLock)
                {
                    if (_pendingAudioBuffer.Count == 0)
                        break;
                    audioData = _pendingAudioBuffer.Dequeue();
                }

                try
                {
                    await _audioStreamProcessor.SendAudioToExternalAIAsync(audioData, _voiceSessionManager.SendMessageAsync);
                    processedCount++;
                    
                    // Small delay to avoid overwhelming the API
                    if (processedCount % 10 == 0)
                    {
                        await Task.Delay(10);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing buffered audio data");
                    break;
                }
            }

            if (processedCount > 0)
            {
                _logger.LogInformation($"Processed {processedCount} buffered audio packets");
            }
        }

        private (string? ApiKey, string? Endpoint, string? Model) GetVoiceConfiguration()
        {
            return (
                _configuration.GetValue<string>("AzureVoiceLiveApiKey"),
                _configuration.GetValue<string>("AzureVoiceLiveEndpoint"),
                _configuration.GetValue<string>("VoiceLiveModel")
            );
        }

        private bool ValidateConfiguration(string? apiKey, string? endpoint, string? model)
        {
            _logger.LogInformation("Validating hardware store configuration...");
            
            var isValid = true;
            
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogError("AzureVoiceLiveApiKey is missing");
                isValid = false;
            }
            else
            {
                _logger.LogInformation($"API Key: {apiKey.Substring(0, Math.Min(8, apiKey.Length))}... ({apiKey.Length} chars)");
            }
            
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                _logger.LogError("AzureVoiceLiveEndpoint is missing");
                isValid = false;
            }
            else if (!endpoint.StartsWith("https://"))
            {
                _logger.LogError("AzureVoiceLiveEndpoint should start with https://");
                isValid = false;
            }
            else
            {
                _logger.LogInformation($"Endpoint: {endpoint}");
            }
            
            if (string.IsNullOrWhiteSpace(model))
            {
                _logger.LogError("VoiceLiveModel is missing");
                isValid = false;
            }
            else
            {
                _logger.LogInformation($"Model: {model}");
            }
            
            return isValid;
        }

        private SessionConfig CreateSessionConfig()
        {
            var greeting = TimeOfDayHelper.GetGreeting();
            var farewell = TimeOfDayHelper.GetFarewell();
            var timeOfDay = TimeOfDayHelper.GetTimeOfDay();
            var storeName = _configuration["StoreName"] ?? "Hardware Store";

            _logger.LogInformation($"Session config - Store: {storeName}, Time: {timeOfDay}, Greeting: '{greeting}', Farewell: '{farewell}'");

            return new SessionConfig
            {
                VoiceTemperature = 0.8,
                Instructions = $"AI assistant for {storeName}. Time: {timeOfDay}. Greeting: '{greeting}'. Farewell: '{farewell}'."
            };
        }

        public void StartConversationProcessing()
        {
            _ = Task.Run(async () => await ProcessMessagesAsync(_cancellationTokenSource.Token));
        }

        private async Task ProcessMessagesAsync(CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("Starting hardware store message processing loop...");
                
                while (_voiceSessionManager.IsConnected && !cancellationToken.IsCancellationRequested)
                {
                    var receivedMessage = await _voiceSessionManager.ReceiveMessageAsync(cancellationToken);
                    
                    if (string.IsNullOrWhiteSpace(receivedMessage))
                    {
                        continue;
                    }

                    // Process the message using MessageProcessor
                    var processed = await _messageProcessor.ProcessMessageAsync(receivedMessage, _mediaStreaming);
                    
                    // Check if call should end after processing
                    if (_messageProcessor.IsEndingCall && processed)
                    {
                        _logger.LogInformation("Hardware store call should end");
                        await _callFlowManager.EndCallAsync();
                        break;
                    }
                }
                
                _logger.LogInformation("Hardware store message processing loop ended");
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Hardware store message processing cancelled");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in hardware store message processing");
                
                // Try to reconnect if connection was lost
                if (!_voiceSessionManager.IsConnected)
                {
                    _logger.LogWarning("Connection lost, attempting graceful close");
                    await Close();
                }
            }
        }

        public async Task SendAudioToExternalAI(byte[] data)
        {
            try
            {
                // Check if session is ready
                lock (_sessionLock)
                {
                    if (!_sessionReady)
                    {
                        // Buffer audio data until session is ready
                        if (_pendingAudioBuffer.Count < MAX_PENDING_AUDIO_PACKETS)
                        {
                            _pendingAudioBuffer.Enqueue(data);
                            _logger.LogDebug($"Buffered audio packet (queue size: {_pendingAudioBuffer.Count})");
                        }
                        else
                        {
                            // Remove oldest packet to make room for new one
                            _pendingAudioBuffer.Dequeue();
                            _pendingAudioBuffer.Enqueue(data);
                            _logger.LogDebug($"Buffered audio packet (queue full, replaced oldest)");
                        }
                        return;
                    }
                }

                // Session is ready, process audio immediately
                await _audioStreamProcessor.SendAudioToExternalAIAsync(data, _voiceSessionManager.SendMessageAsync);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending audio to external AI");
            }
        }

        public async Task Close()
        {
            try
            {
                var storeName = _configuration["StoreName"] ?? "Hardware Store";
                _logger.LogInformation($"Closing {storeName} Voice Service...");

                // Determine call outcome
                var outcome = "Completed";
                if (_messageProcessor.IsEndingCall)
                {
                    outcome = "CompletedNormally";
                }
                else if (!_sessionReady)
                {
                    outcome = "FailedToEstablish";
                }

                // Mark session as not ready
                lock (_sessionLock)
                {
                    _sessionReady = false;
                    _pendingAudioBuffer.Clear(); // Clear any pending audio
                }

                _cancellationTokenSource.Cancel();

                // Stop call recording if it was started
                if (_callRecordingService != null && !string.IsNullOrEmpty(_recordingId))
                {
                    try
                    {
                        _logger.LogInformation($"📼 Stopping call recording: {_recordingId}");
                        var (success, recordingUrl, errorMessage) = await _callRecordingService.StopRecordingAsync(_recordingId);
                        if (success && recordingUrl != null)
                        {
                            _cdrTrackingService?.SetRecordingUrl(recordingUrl);
                            _logger.LogInformation($"📼 Call recording stopped: {recordingUrl}");
                        }
                        else
                        {
                            _cdrTrackingService?.SetRecordingError(errorMessage ?? "Failed to stop recording");
                            _logger.LogWarning($"⚠️ Failed to stop recording: {errorMessage}");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error stopping call recording");
                        _cdrTrackingService?.SetRecordingError($"Exception stopping recording: {ex.Message}");
                    }
                }

                // Use CallFlowManager for proper cleanup
                await _callFlowManager.EndCallAsync();

                // End CDR tracking
                await (_cdrTrackingService?.EndCallAsync(outcome) ?? Task.CompletedTask);

                _cancellationTokenSource.Dispose();

                _logger.LogInformation($"{storeName} Voice Service closed successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error closing Hardware Store Voice Service");
                await (_cdrTrackingService?.EndCallAsync("Error") ?? Task.CompletedTask);
            }
        }

        /// <summary>
        /// Get service status for debugging
        /// </summary>
        public (bool IsConnected, bool IsCallActive, bool IsEndingCall, bool SessionReady, int BufferedPackets) GetServiceStatus()
        {
            lock (_sessionLock)
            {
                return (
                    _voiceSessionManager.IsConnected,
                    _callFlowManager.IsCallActive(),
                    _messageProcessor.IsEndingCall,
                    _sessionReady,
                    _pendingAudioBuffer.Count
                );
            }
        }

        /// <summary>
        /// Get hardware store specific information for debugging
        /// </summary>
        public (string StoreName, string StorePhone, string StoreAddress) GetStoreInfo()
        {
            return (
                _configuration["StoreName"] ?? "Hardware Store",
                _configuration["StorePhone"] ?? "Unknown",
                _configuration["StoreAddress"] ?? "Unknown"
            );
        }

        /// <summary>
        /// Emergency call termination for hardware store
        /// </summary>
        public async Task<bool> EmergencyEndCallAsync(string reason = "Emergency termination")
        {
            try
            {
                _logger.LogWarning($"Emergency call termination requested: {reason}");
                
                // Force message processor to end call state
                _messageProcessor.ForceEndCall();
                
                // Attempt graceful close
                await _callFlowManager.EndCallAsync();
                
                _logger.LogInformation("Emergency call termination completed");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during emergency call termination");
                return false;
            }
        }
    }
}
