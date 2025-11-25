using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.Avatar
{
    public interface IAvatarSessionTrackingService
    {
        void StartSession(string sessionId, string userIdentifier, string browserInfo);
        void RecordFunctionCall(string sessionId, string functionName);
        void RecordMessage(string sessionId);
        void AddToSummary(string sessionId, string text);
        void SetSessionEstablished(string sessionId, bool established);
        void SetError(string sessionId, string errorMessage);
        void RecordAudioPacket(string sessionId, bool isSent);
        void SetConnectionQuality(string sessionId, string quality);
        Task EndSessionAsync(string sessionId, string outcome);
        AvatarSessionRecord? GetSession(string sessionId);
    }

    public class AvatarSessionTrackingService : IAvatarSessionTrackingService
    {
        private readonly IAvatarSessionTableService _sessionTableService;
        private readonly ILogger<AvatarSessionTrackingService> _logger;
        private readonly Dictionary<string, AvatarSessionRecord> _activeSessions;
        private readonly object _lock = new object();

        public AvatarSessionTrackingService(IAvatarSessionTableService sessionTableService, ILogger<AvatarSessionTrackingService> logger)
        {
            _sessionTableService = sessionTableService;
            _logger = logger;
            _activeSessions = new Dictionary<string, AvatarSessionRecord>();
        }

        public void StartSession(string sessionId, string userIdentifier, string browserInfo)
        {
            lock (_lock)
            {
                var session = new AvatarSessionRecord
                {
                    SessionId = sessionId,
                    UserIdentifier = userIdentifier,
                    BrowserInfo = browserInfo,
                    SessionStartTime = DateTime.UtcNow,
                    SessionStatus = "Active",
                    SessionOutcome = "InProgress",
                    FunctionsCalled = new List<string>(),
                    ConversationSummary = string.Empty,
                    MessageCount = 0,
                    FunctionCallCount = 0,
                    SessionEstablished = false,
                    AudioPacketsSent = 0,
                    AudioPacketsReceived = 0,
                    ConnectionQuality = "Good"
                };

                _activeSessions[sessionId] = session;
                _logger.LogInformation($"🎭 Avatar session tracking started: {sessionId} from {userIdentifier}");
            }
        }

        public void RecordFunctionCall(string sessionId, string functionName)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session))
                {
                    _logger.LogWarning($"Cannot record function call '{functionName}' - session {sessionId} not found");
                    return;
                }

                if (!session.FunctionsCalled.Contains(functionName))
                {
                    session.FunctionsCalled.Add(functionName);
                }
                session.FunctionCallCount++;

                _logger.LogDebug($"Recorded function call in session {sessionId}: {functionName} (total: {session.FunctionCallCount})");
            }
        }

        public void RecordMessage(string sessionId)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session))
                {
                    return;
                }

                session.MessageCount++;
            }
        }

        public void AddToSummary(string sessionId, string text)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session) || string.IsNullOrWhiteSpace(text))
                {
                    return;
                }

                // Add text to summary, keep it reasonable length (max 2000 chars)
                if (session.ConversationSummary.Length < 2000)
                {
                    if (!string.IsNullOrEmpty(session.ConversationSummary))
                    {
                        session.ConversationSummary += " ";
                    }
                    session.ConversationSummary += text;

                    // Truncate if too long
                    if (session.ConversationSummary.Length > 2000)
                    {
                        session.ConversationSummary = session.ConversationSummary.Substring(0, 2000) + "...";
                    }
                }
            }
        }

        public void SetSessionEstablished(string sessionId, bool established)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session))
                {
                    return;
                }

                session.SessionEstablished = established;
                _logger.LogDebug($"Session {sessionId} established: {established}");
            }
        }

        public void SetError(string sessionId, string errorMessage)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session))
                {
                    return;
                }

                session.ErrorMessage = errorMessage;
                session.SessionStatus = "Error";
                _logger.LogDebug($"Session {sessionId} error: {errorMessage}");
            }
        }

        public void RecordAudioPacket(string sessionId, bool isSent)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session))
                {
                    return;
                }

                if (isSent)
                {
                    session.AudioPacketsSent++;
                }
                else
                {
                    session.AudioPacketsReceived++;
                }
            }
        }

        public void SetConnectionQuality(string sessionId, string quality)
        {
            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out var session))
                {
                    return;
                }

                session.ConnectionQuality = quality;
            }
        }

        public async Task EndSessionAsync(string sessionId, string outcome)
        {
            AvatarSessionRecord? sessionToSave;

            lock (_lock)
            {
                if (!_activeSessions.TryGetValue(sessionId, out sessionToSave))
                {
                    _logger.LogWarning($"Cannot end session - session {sessionId} not found");
                    return;
                }

                sessionToSave.SessionEndTime = DateTime.UtcNow;
                sessionToSave.SessionStatus = "Ended";
                sessionToSave.SessionOutcome = outcome;

                _activeSessions.Remove(sessionId);
            }

            // Save to Azure Table Storage (outside lock to avoid blocking)
            try
            {
                var success = await _sessionTableService.CreateSessionAsync(sessionToSave);
                if (success)
                {
                    _logger.LogInformation($"🎭 Avatar session saved: {sessionId}, {outcome}, Duration: {sessionToSave.Duration.TotalSeconds:F0}s, Functions: {sessionToSave.FunctionCallCount}, Messages: {sessionToSave.MessageCount}");
                }
                else
                {
                    _logger.LogError($"Failed to save Avatar session {sessionId}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Exception while saving Avatar session {sessionId}");
            }
        }

        public AvatarSessionRecord? GetSession(string sessionId)
        {
            lock (_lock)
            {
                return _activeSessions.TryGetValue(sessionId, out var session) ? session : null;
            }
        }
    }
}
