using Azure.Data.Tables;
using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.Avatar
{
    public interface IAvatarSessionTableService
    {
        Task<bool> CreateSessionAsync(AvatarSessionRecord session);
        Task<bool> UpdateSessionAsync(AvatarSessionRecord session);
        Task<AvatarSessionRecord?> GetSessionAsync(string sessionId);
        Task<List<AvatarSessionRecord>> GetAllSessionsAsync(int maxResults = 100);
        Task<List<AvatarSessionRecord>> GetSessionsByDateRangeAsync(DateTime startDate, DateTime endDate, int maxResults = 100);
        Task<List<AvatarSessionRecord>> GetSessionsByUserAsync(string userIdentifier, int maxResults = 100);
    }

    public class AvatarSessionTableService : IAvatarSessionTableService
    {
        private readonly TableClient _tableClient;
        private readonly ILogger<AvatarSessionTableService> _logger;

        public AvatarSessionTableService(IConfiguration configuration, ILogger<AvatarSessionTableService> logger)
        {
            _logger = logger;

            var storageUri = configuration["StorageUri"];
            var accountName = configuration["StorageAccountName"];
            var accountKey = configuration["StorageAccountKey"];
            var tableName = configuration["AvatarSessionTableName"] ?? "AvatarSessions";

            if (string.IsNullOrEmpty(storageUri) || string.IsNullOrEmpty(accountName) || string.IsNullOrEmpty(accountKey))
            {
                throw new InvalidOperationException("Azure Storage configuration is missing for Avatar Session service");
            }

            var tableServiceClient = new TableServiceClient(new Uri(storageUri), new TableSharedKeyCredential(accountName, accountKey));
            _tableClient = tableServiceClient.GetTableClient(tableName);

            // Create table if it doesn't exist
            try
            {
                _tableClient.CreateIfNotExists();
                _logger.LogInformation($"Avatar Session table '{tableName}' ready");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to create Avatar Session table '{tableName}'");
                throw;
            }
        }

        public async Task<bool> CreateSessionAsync(AvatarSessionRecord session)
        {
            try
            {
                var entity = session.ToEntity();
                await _tableClient.AddEntityAsync(entity);
                _logger.LogInformation($"Avatar session created: {session.SessionId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to create Avatar session {session.SessionId}");
                return false;
            }
        }

        public async Task<bool> UpdateSessionAsync(AvatarSessionRecord session)
        {
            try
            {
                var entity = session.ToEntity();
                await _tableClient.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Replace);
                _logger.LogInformation($"Avatar session updated: {session.SessionId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to update Avatar session {session.SessionId}");
                return false;
            }
        }

        public async Task<AvatarSessionRecord?> GetSessionAsync(string sessionId)
        {
            try
            {
                var response = await _tableClient.GetEntityAsync<AvatarSessionRecordEntity>("AvatarSession", sessionId);
                return AvatarSessionRecord.FromEntity(response.Value);
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                _logger.LogWarning($"Avatar session not found: {sessionId}");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get Avatar session {sessionId}");
                return null;
            }
        }

        public async Task<List<AvatarSessionRecord>> GetAllSessionsAsync(int maxResults = 100)
        {
            try
            {
                var sessions = new List<AvatarSessionRecord>();
                var query = _tableClient.QueryAsync<AvatarSessionRecordEntity>(
                    filter: $"PartitionKey eq 'AvatarSession'",
                    maxPerPage: maxResults
                );

                await foreach (var entity in query)
                {
                    sessions.Add(AvatarSessionRecord.FromEntity(entity));
                    if (sessions.Count >= maxResults)
                        break;
                }

                // Sort by session start time descending (most recent first)
                return sessions.OrderByDescending(s => s.SessionStartTime).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get all Avatar sessions");
                return new List<AvatarSessionRecord>();
            }
        }

        public async Task<List<AvatarSessionRecord>> GetSessionsByDateRangeAsync(DateTime startDate, DateTime endDate, int maxResults = 100)
        {
            try
            {
                var sessions = new List<AvatarSessionRecord>();

                // Query all sessions and filter in memory (Azure Table Storage has limited query capabilities)
                var allSessions = await GetAllSessionsAsync(1000); // Get more to filter

                var filtered = allSessions
                    .Where(s => s.SessionStartTime >= startDate && s.SessionStartTime <= endDate)
                    .OrderByDescending(s => s.SessionStartTime)
                    .Take(maxResults)
                    .ToList();

                return filtered;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get Avatar sessions by date range {startDate} to {endDate}");
                return new List<AvatarSessionRecord>();
            }
        }

        public async Task<List<AvatarSessionRecord>> GetSessionsByUserAsync(string userIdentifier, int maxResults = 100)
        {
            try
            {
                var sessions = new List<AvatarSessionRecord>();

                var query = _tableClient.QueryAsync<AvatarSessionRecordEntity>(
                    filter: $"PartitionKey eq 'AvatarSession'",
                    maxPerPage: 1000
                );

                await foreach (var entity in query)
                {
                    if (entity.UserIdentifier.Contains(userIdentifier, StringComparison.OrdinalIgnoreCase))
                    {
                        sessions.Add(AvatarSessionRecord.FromEntity(entity));
                        if (sessions.Count >= maxResults)
                            break;
                    }
                }

                return sessions.OrderByDescending(s => s.SessionStartTime).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get Avatar sessions by user {userIdentifier}");
                return new List<AvatarSessionRecord>();
            }
        }
    }
}
