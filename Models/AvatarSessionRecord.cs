using Azure;
using Azure.Data.Tables;

namespace HardwareStore.VoiceAI.Models
{
    /// <summary>
    /// Avatar Session Record entity for Azure Table Storage
    /// </summary>
    public class AvatarSessionRecordEntity : ITableEntity
    {
        // ITableEntity properties
        public string PartitionKey { get; set; } = "AvatarSession";
        public string RowKey { get; set; } = string.Empty; // Will be SessionId
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        // Avatar Session-specific properties
        public string SessionId { get; set; } = string.Empty;
        public string UserIdentifier { get; set; } = string.Empty; // IP address or user ID
        public string BrowserInfo { get; set; } = string.Empty; // User agent
        public DateTime SessionStartTime { get; set; }
        public DateTime? SessionEndTime { get; set; }
        public int DurationSeconds { get; set; }
        public string SessionOutcome { get; set; } = string.Empty; // "Completed", "Disconnected", "Error"
        public string SessionStatus { get; set; } = string.Empty; // "Active", "Ended", "Error"
        public string FunctionsCalled { get; set; } = string.Empty; // JSON array of function names
        public string ConversationSummary { get; set; } = string.Empty;
        public int MessageCount { get; set; }
        public int FunctionCallCount { get; set; }
        public bool SessionEstablished { get; set; }
        public string? ErrorMessage { get; set; }
        public int AudioPacketsSent { get; set; }
        public int AudioPacketsReceived { get; set; }
        public string ConnectionQuality { get; set; } = string.Empty; // "Good", "Fair", "Poor"
    }

    /// <summary>
    /// Avatar Session Record model for application use
    /// </summary>
    public class AvatarSessionRecord
    {
        public string SessionId { get; set; } = string.Empty;
        public string UserIdentifier { get; set; } = string.Empty;
        public string BrowserInfo { get; set; } = string.Empty;
        public DateTime SessionStartTime { get; set; }
        public DateTime? SessionEndTime { get; set; }
        public TimeSpan Duration => SessionEndTime.HasValue
            ? SessionEndTime.Value - SessionStartTime
            : TimeSpan.Zero;
        public string SessionOutcome { get; set; } = string.Empty;
        public string SessionStatus { get; set; } = string.Empty;
        public List<string> FunctionsCalled { get; set; } = new List<string>();
        public string ConversationSummary { get; set; } = string.Empty;
        public int MessageCount { get; set; }
        public int FunctionCallCount { get; set; }
        public bool SessionEstablished { get; set; }
        public string? ErrorMessage { get; set; }
        public int AudioPacketsSent { get; set; }
        public int AudioPacketsReceived { get; set; }
        public string ConnectionQuality { get; set; } = string.Empty;

        /// <summary>
        /// Convert to Azure Table entity
        /// </summary>
        public AvatarSessionRecordEntity ToEntity()
        {
            return new AvatarSessionRecordEntity
            {
                PartitionKey = "AvatarSession",
                RowKey = SessionId,
                SessionId = SessionId,
                UserIdentifier = UserIdentifier,
                BrowserInfo = BrowserInfo,
                SessionStartTime = SessionStartTime,
                SessionEndTime = SessionEndTime,
                DurationSeconds = (int)Duration.TotalSeconds,
                SessionOutcome = SessionOutcome,
                SessionStatus = SessionStatus,
                FunctionsCalled = System.Text.Json.JsonSerializer.Serialize(FunctionsCalled),
                ConversationSummary = ConversationSummary,
                MessageCount = MessageCount,
                FunctionCallCount = FunctionCallCount,
                SessionEstablished = SessionEstablished,
                ErrorMessage = ErrorMessage,
                AudioPacketsSent = AudioPacketsSent,
                AudioPacketsReceived = AudioPacketsReceived,
                ConnectionQuality = ConnectionQuality
            };
        }

        /// <summary>
        /// Create from Azure Table entity
        /// </summary>
        public static AvatarSessionRecord FromEntity(AvatarSessionRecordEntity entity)
        {
            var functionsCalled = new List<string>();
            if (!string.IsNullOrWhiteSpace(entity.FunctionsCalled))
            {
                try
                {
                    functionsCalled = System.Text.Json.JsonSerializer.Deserialize<List<string>>(entity.FunctionsCalled)
                        ?? new List<string>();
                }
                catch
                {
                    // If JSON parsing fails, treat as empty list
                }
            }

            return new AvatarSessionRecord
            {
                SessionId = entity.SessionId,
                UserIdentifier = entity.UserIdentifier,
                BrowserInfo = entity.BrowserInfo,
                SessionStartTime = entity.SessionStartTime,
                SessionEndTime = entity.SessionEndTime,
                SessionOutcome = entity.SessionOutcome,
                SessionStatus = entity.SessionStatus,
                FunctionsCalled = functionsCalled,
                ConversationSummary = entity.ConversationSummary,
                MessageCount = entity.MessageCount,
                FunctionCallCount = entity.FunctionCallCount,
                SessionEstablished = entity.SessionEstablished,
                ErrorMessage = entity.ErrorMessage,
                AudioPacketsSent = entity.AudioPacketsSent,
                AudioPacketsReceived = entity.AudioPacketsReceived,
                ConnectionQuality = entity.ConnectionQuality
            };
        }
    }
}
