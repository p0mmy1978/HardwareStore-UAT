using Azure;
using Azure.Data.Tables;

namespace HardwareStore.VoiceAI.Models
{
    /// <summary>
    /// Call Detail Record entity for Azure Table Storage
    /// </summary>
    public class CallDetailRecordEntity : ITableEntity
    {
        // ITableEntity properties
        public string PartitionKey { get; set; } = "CDR";
        public string RowKey { get; set; } = string.Empty; // Will be CallId
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        // CDR-specific properties
        public string CallId { get; set; } = string.Empty;
        public string CallerPhoneNumber { get; set; } = string.Empty;
        public DateTime CallStartTime { get; set; }
        public DateTime? CallEndTime { get; set; }
        public int DurationSeconds { get; set; }
        public string CallOutcome { get; set; } = string.Empty; // "Completed", "Failed", "Disconnected", "NoAnswer"
        public string CallStatus { get; set; } = string.Empty; // "Active", "Ended", "Error"
        public string FunctionsCalled { get; set; } = string.Empty; // JSON array of function names
        public string ConversationSummary { get; set; } = string.Empty;
        public int MessageCount { get; set; }
        public int FunctionCallCount { get; set; }
        public bool SessionEstablished { get; set; }
        public string? ErrorMessage { get; set; }

        // Recording metadata
        public string? RecordingId { get; set; }
        public string? RecordingUrl { get; set; }
        public bool RecordingAvailable { get; set; }
        public string? RecordingErrorMessage { get; set; }
    }

    /// <summary>
    /// Call Detail Record model for application use
    /// </summary>
    public class CallDetailRecord
    {
        public string CallId { get; set; } = string.Empty;
        public string CallerPhoneNumber { get; set; } = string.Empty;
        public DateTime CallStartTime { get; set; }
        public DateTime? CallEndTime { get; set; }
        public TimeSpan Duration => CallEndTime.HasValue
            ? CallEndTime.Value - CallStartTime
            : TimeSpan.Zero;
        public string CallOutcome { get; set; } = string.Empty;
        public string CallStatus { get; set; } = string.Empty;
        public List<string> FunctionsCalled { get; set; } = new List<string>();
        public string ConversationSummary { get; set; } = string.Empty;
        public int MessageCount { get; set; }
        public int FunctionCallCount { get; set; }
        public bool SessionEstablished { get; set; }
        public string? ErrorMessage { get; set; }

        // Recording metadata
        public string? RecordingId { get; set; }
        public string? RecordingUrl { get; set; }
        public bool RecordingAvailable { get; set; }
        public string? RecordingErrorMessage { get; set; }

        /// <summary>
        /// Convert to Azure Table entity
        /// </summary>
        public CallDetailRecordEntity ToEntity()
        {
            return new CallDetailRecordEntity
            {
                PartitionKey = "CDR",
                RowKey = CallId,
                CallId = CallId,
                CallerPhoneNumber = CallerPhoneNumber,
                CallStartTime = CallStartTime,
                CallEndTime = CallEndTime,
                DurationSeconds = (int)Duration.TotalSeconds,
                CallOutcome = CallOutcome,
                CallStatus = CallStatus,
                FunctionsCalled = System.Text.Json.JsonSerializer.Serialize(FunctionsCalled),
                ConversationSummary = ConversationSummary,
                MessageCount = MessageCount,
                FunctionCallCount = FunctionCallCount,
                SessionEstablished = SessionEstablished,
                ErrorMessage = ErrorMessage,
                RecordingId = RecordingId,
                RecordingUrl = RecordingUrl,
                RecordingAvailable = RecordingAvailable,
                RecordingErrorMessage = RecordingErrorMessage
            };
        }

        /// <summary>
        /// Create from Azure Table entity
        /// </summary>
        public static CallDetailRecord FromEntity(CallDetailRecordEntity entity)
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

            return new CallDetailRecord
            {
                CallId = entity.CallId,
                CallerPhoneNumber = entity.CallerPhoneNumber,
                CallStartTime = entity.CallStartTime,
                CallEndTime = entity.CallEndTime,
                CallOutcome = entity.CallOutcome,
                CallStatus = entity.CallStatus,
                FunctionsCalled = functionsCalled,
                ConversationSummary = entity.ConversationSummary,
                MessageCount = entity.MessageCount,
                FunctionCallCount = entity.FunctionCallCount,
                SessionEstablished = entity.SessionEstablished,
                ErrorMessage = entity.ErrorMessage,
                RecordingId = entity.RecordingId,
                RecordingUrl = entity.RecordingUrl,
                RecordingAvailable = entity.RecordingAvailable,
                RecordingErrorMessage = entity.RecordingErrorMessage
            };
        }
    }
}
