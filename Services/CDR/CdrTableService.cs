using Azure.Data.Tables;
using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.CDR
{
    public interface ICdrTableService
    {
        Task<bool> CreateCdrAsync(CallDetailRecord cdr);
        Task<bool> UpdateCdrAsync(CallDetailRecord cdr);
        Task<CallDetailRecord?> GetCdrAsync(string callId);
        Task<List<CallDetailRecord>> GetAllCdrsAsync(int maxResults = 100);
        Task<List<CallDetailRecord>> GetCdrsByDateRangeAsync(DateTime startDate, DateTime endDate, int maxResults = 100);
        Task<List<CallDetailRecord>> GetCdrsByPhoneNumberAsync(string phoneNumber, int maxResults = 100);
    }

    public class CdrTableService : ICdrTableService
    {
        private readonly TableClient _tableClient;
        private readonly ILogger<CdrTableService> _logger;

        public CdrTableService(IConfiguration configuration, ILogger<CdrTableService> logger)
        {
            _logger = logger;

            var storageUri = configuration["StorageUri"];
            var accountName = configuration["StorageAccountName"];
            var accountKey = configuration["StorageAccountKey"];
            var tableName = configuration["CdrTableName"] ?? "CallDetailRecords";

            if (string.IsNullOrEmpty(storageUri) || string.IsNullOrEmpty(accountName) || string.IsNullOrEmpty(accountKey))
            {
                throw new InvalidOperationException("Azure Storage configuration is missing for CDR service");
            }

            var tableServiceClient = new TableServiceClient(new Uri(storageUri), new TableSharedKeyCredential(accountName, accountKey));
            _tableClient = tableServiceClient.GetTableClient(tableName);

            // Create table if it doesn't exist
            try
            {
                _tableClient.CreateIfNotExists();
                _logger.LogInformation($"CDR table '{tableName}' ready");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to create CDR table '{tableName}'");
                throw;
            }
        }

        public async Task<bool> CreateCdrAsync(CallDetailRecord cdr)
        {
            try
            {
                var entity = cdr.ToEntity();
                await _tableClient.AddEntityAsync(entity);
                _logger.LogInformation($"CDR created for call {cdr.CallId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to create CDR for call {cdr.CallId}");
                return false;
            }
        }

        public async Task<bool> UpdateCdrAsync(CallDetailRecord cdr)
        {
            try
            {
                var entity = cdr.ToEntity();
                await _tableClient.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Replace);
                _logger.LogInformation($"CDR updated for call {cdr.CallId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to update CDR for call {cdr.CallId}");
                return false;
            }
        }

        public async Task<CallDetailRecord?> GetCdrAsync(string callId)
        {
            try
            {
                var response = await _tableClient.GetEntityAsync<CallDetailRecordEntity>("CDR", callId);
                return CallDetailRecord.FromEntity(response.Value);
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                _logger.LogWarning($"CDR not found for call {callId}");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get CDR for call {callId}");
                return null;
            }
        }

        public async Task<List<CallDetailRecord>> GetAllCdrsAsync(int maxResults = 100)
        {
            try
            {
                var cdrs = new List<CallDetailRecord>();
                var query = _tableClient.QueryAsync<CallDetailRecordEntity>(
                    filter: $"PartitionKey eq 'CDR'",
                    maxPerPage: maxResults
                );

                await foreach (var entity in query)
                {
                    cdrs.Add(CallDetailRecord.FromEntity(entity));
                    if (cdrs.Count >= maxResults)
                        break;
                }

                // Sort by call start time descending (most recent first)
                return cdrs.OrderByDescending(c => c.CallStartTime).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get all CDRs");
                return new List<CallDetailRecord>();
            }
        }

        public async Task<List<CallDetailRecord>> GetCdrsByDateRangeAsync(DateTime startDate, DateTime endDate, int maxResults = 100)
        {
            try
            {
                var cdrs = new List<CallDetailRecord>();

                // Query all CDRs and filter in memory (Azure Table Storage has limited query capabilities)
                var allCdrs = await GetAllCdrsAsync(1000); // Get more to filter

                var filtered = allCdrs
                    .Where(c => c.CallStartTime >= startDate && c.CallStartTime <= endDate)
                    .OrderByDescending(c => c.CallStartTime)
                    .Take(maxResults)
                    .ToList();

                return filtered;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get CDRs by date range {startDate} to {endDate}");
                return new List<CallDetailRecord>();
            }
        }

        public async Task<List<CallDetailRecord>> GetCdrsByPhoneNumberAsync(string phoneNumber, int maxResults = 100)
        {
            try
            {
                var cdrs = new List<CallDetailRecord>();

                // Normalize phone number for comparison
                var normalizedPhone = phoneNumber.Replace("+", "").Replace("-", "").Replace(" ", "").Replace("(", "").Replace(")", "");

                var query = _tableClient.QueryAsync<CallDetailRecordEntity>(
                    filter: $"PartitionKey eq 'CDR'",
                    maxPerPage: 1000
                );

                await foreach (var entity in query)
                {
                    var entityPhone = entity.CallerPhoneNumber.Replace("+", "").Replace("-", "").Replace(" ", "").Replace("(", "").Replace(")", "");
                    if (entityPhone.Contains(normalizedPhone) || normalizedPhone.Contains(entityPhone))
                    {
                        cdrs.Add(CallDetailRecord.FromEntity(entity));
                        if (cdrs.Count >= maxResults)
                            break;
                    }
                }

                return cdrs.OrderByDescending(c => c.CallStartTime).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get CDRs by phone number {phoneNumber}");
                return new List<CallDetailRecord>();
            }
        }
    }
}
