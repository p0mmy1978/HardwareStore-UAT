using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.CDR
{
    public interface ICdrTrackingService
    {
        void StartCall(string callId, string callerPhoneNumber);
        void RecordFunctionCall(string functionName);
        void RecordMessage();
        void AddToSummary(string text);
        void SetSessionEstablished(bool established);
        void SetError(string errorMessage);
        void SetRecordingId(string recordingId);
        void SetRecordingUrl(string recordingUrl);
        void SetRecordingError(string errorMessage);
        Task EndCallAsync(string outcome);
        CallDetailRecord? GetCurrentCdr();
    }

    public class CdrTrackingService : ICdrTrackingService
    {
        private readonly ICdrTableService _cdrTableService;
        private readonly ILogger<CdrTrackingService> _logger;
        private CallDetailRecord? _currentCdr;
        private readonly object _lock = new object();

        public CdrTrackingService(ICdrTableService cdrTableService, ILogger<CdrTrackingService> logger)
        {
            _cdrTableService = cdrTableService;
            _logger = logger;
        }

        public void StartCall(string callId, string callerPhoneNumber)
        {
            lock (_lock)
            {
                _currentCdr = new CallDetailRecord
                {
                    CallId = callId,
                    CallerPhoneNumber = callerPhoneNumber,
                    CallStartTime = DateTime.UtcNow,
                    CallStatus = "Active",
                    CallOutcome = "InProgress",
                    FunctionsCalled = new List<string>(),
                    ConversationSummary = string.Empty,
                    MessageCount = 0,
                    FunctionCallCount = 0,
                    SessionEstablished = false
                };

                _logger.LogInformation($"CDR tracking started for call {callId} from {callerPhoneNumber}");
            }
        }

        public void RecordFunctionCall(string functionName)
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    _logger.LogWarning($"Cannot record function call '{functionName}' - no active CDR");
                    return;
                }

                if (!_currentCdr.FunctionsCalled.Contains(functionName))
                {
                    _currentCdr.FunctionsCalled.Add(functionName);
                }
                _currentCdr.FunctionCallCount++;

                _logger.LogDebug($"Recorded function call: {functionName} (total: {_currentCdr.FunctionCallCount})");
            }
        }

        public void RecordMessage()
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    return;
                }

                _currentCdr.MessageCount++;
            }
        }

        public void AddToSummary(string text)
        {
            lock (_lock)
            {
                if (_currentCdr == null || string.IsNullOrWhiteSpace(text))
                {
                    return;
                }

                // Add text to summary, keep it reasonable length (max 2000 chars)
                if (_currentCdr.ConversationSummary.Length < 2000)
                {
                    if (!string.IsNullOrEmpty(_currentCdr.ConversationSummary))
                    {
                        _currentCdr.ConversationSummary += " ";
                    }
                    _currentCdr.ConversationSummary += text;

                    // Truncate if too long
                    if (_currentCdr.ConversationSummary.Length > 2000)
                    {
                        _currentCdr.ConversationSummary = _currentCdr.ConversationSummary.Substring(0, 2000) + "...";
                    }
                }
            }
        }

        public void SetSessionEstablished(bool established)
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    return;
                }

                _currentCdr.SessionEstablished = established;
                _logger.LogDebug($"CDR session established: {established}");
            }
        }

        public void SetError(string errorMessage)
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    return;
                }

                _currentCdr.ErrorMessage = errorMessage;
                _currentCdr.CallStatus = "Error";
                _logger.LogDebug($"CDR error set: {errorMessage}");
            }
        }

        public void SetRecordingId(string recordingId)
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    return;
                }

                _currentCdr.RecordingId = recordingId;
                _logger.LogDebug($"CDR recording ID set: {recordingId}");
            }
        }

        public void SetRecordingUrl(string recordingUrl)
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    return;
                }

                _currentCdr.RecordingUrl = recordingUrl;
                _currentCdr.RecordingAvailable = true;
                _logger.LogDebug($"CDR recording URL set: {recordingUrl}");
            }
        }

        public void SetRecordingError(string errorMessage)
        {
            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    return;
                }

                _currentCdr.RecordingErrorMessage = errorMessage;
                _currentCdr.RecordingAvailable = false;
                _logger.LogDebug($"CDR recording error set: {errorMessage}");
            }
        }

        public async Task EndCallAsync(string outcome)
        {
            CallDetailRecord? cdrToSave;

            lock (_lock)
            {
                if (_currentCdr == null)
                {
                    _logger.LogWarning("Cannot end call - no active CDR");
                    return;
                }

                _currentCdr.CallEndTime = DateTime.UtcNow;
                _currentCdr.CallStatus = "Ended";
                _currentCdr.CallOutcome = outcome;

                cdrToSave = _currentCdr;
                _currentCdr = null; // Clear current CDR
            }

            // Save to Azure Table Storage (outside lock to avoid blocking)
            try
            {
                var success = await _cdrTableService.CreateCdrAsync(cdrToSave);
                if (success)
                {
                    _logger.LogInformation($"CDR saved for call {cdrToSave.CallId}: {outcome}, Duration: {cdrToSave.Duration.TotalSeconds:F0}s, Functions: {cdrToSave.FunctionCallCount}, Messages: {cdrToSave.MessageCount}");
                }
                else
                {
                    _logger.LogError($"Failed to save CDR for call {cdrToSave.CallId}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Exception while saving CDR for call {cdrToSave.CallId}");
            }
        }

        public CallDetailRecord? GetCurrentCdr()
        {
            lock (_lock)
            {
                return _currentCdr;
            }
        }
    }
}
