using Azure.Communication.CallAutomation;
using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Newtonsoft.Json;

namespace HardwareStore.VoiceAI.Services.Recording
{
    public interface ICallRecordingService
    {
        Task<(bool Success, string? RecordingId, string? ErrorMessage)> StartRecordingAsync(string serverCallId);
        Task<(bool Success, string? RecordingUrl, string? ErrorMessage)> StopRecordingAsync(string recordingId);
        Task<(bool Success, Stream? AudioStream, string? ErrorMessage)> GetRecordingAsync(string recordingUrl);
        string GenerateSasUrl(string recordingUrl, int expiryMinutes = 60);
    }

    public class CallRecordingService : ICallRecordingService
    {
        private readonly CallAutomationClient _callAutomationClient;
        private readonly BlobServiceClient _blobServiceClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<CallRecordingService> _logger;
        private readonly string _recordingsContainerName;

        public CallRecordingService(
            CallAutomationClient callAutomationClient,
            IConfiguration configuration,
            ILogger<CallRecordingService> logger)
        {
            _callAutomationClient = callAutomationClient;
            _configuration = configuration;
            _logger = logger;

            var storageAccountName = configuration["StorageAccountName"];
            var storageAccountKey = configuration["StorageAccountKey"];
            _recordingsContainerName = configuration["RecordingsContainerName"] ?? "call-recordings";

            if (string.IsNullOrEmpty(storageAccountName) || string.IsNullOrEmpty(storageAccountKey))
            {
                throw new InvalidOperationException("Storage account configuration missing for call recording");
            }

            // Create BlobServiceClient for accessing recordings
            var blobEndpoint = $"https://{storageAccountName}.blob.core.windows.net";
            var credential = new Azure.Storage.StorageSharedKeyCredential(storageAccountName, storageAccountKey);
            _blobServiceClient = new BlobServiceClient(new Uri(blobEndpoint), credential);

            _logger.LogInformation($"CallRecordingService initialized with container: {_recordingsContainerName}");
        }

        public async Task<(bool Success, string? RecordingId, string? ErrorMessage)> StartRecordingAsync(string serverCallId)
        {
            try
            {
                _logger.LogInformation($"🎙️ Starting call recording for serverCallId: {serverCallId}");

                // Get the recording content (server call locator)
                var callLocator = new ServerCallLocator(serverCallId);

                // Configure external blob storage for recordings
                var storageAccountName = _configuration["StorageAccountName"];
                var storageContainerUrl = $"https://{storageAccountName}.blob.core.windows.net/{_recordingsContainerName}/";

                _logger.LogInformation($"📦 Configuring external blob storage for recordings");
                _logger.LogInformation($"📦 Storage container URL: {storageContainerUrl}");

                // Configure recording options with external blob storage
                var recordingOptions = new StartRecordingOptions(callLocator)
                {
                    RecordingContent = RecordingContent.Audio,
                    RecordingChannel = RecordingChannel.Mixed,
                    RecordingFormat = RecordingFormat.Wav,
                    RecordingStateCallbackUri = new Uri($"{_configuration["AppBaseUrl"]}/api/recordingCallback"),
                    RecordingStorage = RecordingStorage.CreateAzureBlobContainerRecordingStorage(new Uri(storageContainerUrl))
                };

                // Start the recording
                var response = await _callAutomationClient.GetCallRecording().StartAsync(recordingOptions);
                var recordingId = response.Value.RecordingId;

                _logger.LogInformation($"✅ Recording started successfully. RecordingId: {recordingId}");
                return (true, recordingId, null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Failed to start recording for serverCallId: {serverCallId}");
                return (false, null, ex.Message);
            }
        }

        public async Task<(bool Success, string? RecordingUrl, string? ErrorMessage)> StopRecordingAsync(string recordingId)
        {
            try
            {
                _logger.LogInformation($"🛑 Checking recording status and finding blob URL: {recordingId}");

                // Note: Server-side recordings stop automatically when the call ends.
                // With external blob storage configured, the recording is saved directly to our container.
                // We need to find the blob file and return its URL.

                // Wait for recording to be finalized and written to blob storage
                await Task.Delay(5000); // Increased delay to ensure blob is written

                // Search for the recording blob in our storage container
                try
                {
                    var containerClient = _blobServiceClient.GetBlobContainerClient(_recordingsContainerName);
                    var storageAccountName = _configuration["StorageAccountName"];

                    _logger.LogInformation($"🔍 Searching for recording blob in container: {_recordingsContainerName}");

                    // List blobs ordered by LastModified descending to find the most recent one
                    var blobs = containerClient.GetBlobsAsync(Azure.Storage.Blobs.Models.BlobTraits.Metadata);

                    string? foundWavUrl = null;
                    DateTimeOffset? newestWavTime = null;

                    await foreach (var blobItem in blobs)
                    {
                        // The most recently created blob should be our recording
                        // Azure typically names them like "0-audiowav.wav", "0-audioSegment_0.wav", etc.
                        if (blobItem.Properties.CreatedOn.HasValue)
                        {
                            var timeSinceCreation = DateTimeOffset.UtcNow - blobItem.Properties.CreatedOn.Value;

                            // If blob was created in the last 30 seconds, it's likely our recording
                            if (timeSinceCreation.TotalSeconds < 30)
                            {
                                _logger.LogInformation($"🔍 Found recent blob: {blobItem.Name} (created {timeSinceCreation.TotalSeconds:F1}s ago)");

                                // Skip metadata files - we only want audio files
                                if (blobItem.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                                    blobItem.Name.Contains("metadata", StringComparison.OrdinalIgnoreCase))
                                {
                                    _logger.LogInformation($"⏭️ Skipping metadata file: {blobItem.Name}");
                                    continue;
                                }

                                // Prefer .wav files
                                if (blobItem.Name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                                {
                                    // Keep track of the newest .wav file
                                    if (!newestWavTime.HasValue || blobItem.Properties.CreatedOn.Value > newestWavTime.Value)
                                    {
                                        newestWavTime = blobItem.Properties.CreatedOn.Value;
                                        foundWavUrl = $"https://{storageAccountName}.blob.core.windows.net/{_recordingsContainerName}/{blobItem.Name}";
                                        _logger.LogInformation($"🎵 Found WAV file: {blobItem.Name}");
                                    }
                                }
                            }
                        }
                    }

                    // Return the newest .wav file found
                    if (foundWavUrl != null)
                    {
                        _logger.LogInformation($"✅ Using recording URL: {foundWavUrl}");
                        return (true, foundWavUrl, null);
                    }

                    _logger.LogWarning($"⚠️ No recent .wav recording blob found for recording ID: {recordingId}");
                    return (false, null, "Recording .wav file not found in storage. It may still be processing.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error searching for recording blob");
                    return (false, null, $"Error finding recording blob: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Failed to check recording status: {recordingId}");
                return (false, null, ex.Message);
            }
        }

        public async Task<(bool Success, Stream? AudioStream, string? ErrorMessage)> GetRecordingAsync(string recordingIdOrUrl)
        {
            try
            {
                _logger.LogInformation($"📥 Fetching recording from: {recordingIdOrUrl}");

                // Check if this is an HTTP(S) URL or a recording ID
                if (recordingIdOrUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    recordingIdOrUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    var storageAccountName = _configuration["StorageAccountName"];

                    // Check if this is a blob storage URL (our external storage)
                    if (recordingIdOrUrl.Contains($"{storageAccountName}.blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
                    {
                        // Download from our blob storage
                        _logger.LogInformation($"📥 Downloading from blob storage: {recordingIdOrUrl}");

                        var blobUri = new Uri(recordingIdOrUrl);
                        var blobClient = new BlobClient(blobUri, new Azure.Storage.StorageSharedKeyCredential(
                            storageAccountName,
                            _configuration["StorageAccountKey"]!));

                        var memoryStream = new MemoryStream();
                        await blobClient.DownloadToAsync(memoryStream);
                        memoryStream.Position = 0;

                        _logger.LogInformation($"✅ Recording downloaded from blob storage: {memoryStream.Length} bytes");
                        return (true, memoryStream, null);
                    }
                    else
                    {
                        // Download from Azure ACS managed storage URL
                        _logger.LogInformation($"📥 Downloading from Azure ACS managed storage: {recordingIdOrUrl}");

                        var downloadResponse = await _callAutomationClient.GetCallRecording().DownloadStreamingAsync(new Uri(recordingIdOrUrl));
                        var memoryStream = new MemoryStream();
                        await downloadResponse.Value.CopyToAsync(memoryStream);
                        memoryStream.Position = 0;

                        _logger.LogInformation($"✅ Recording downloaded from ACS managed storage: {memoryStream.Length} bytes");
                        return (true, memoryStream, null);
                    }
                }
                else
                {
                    // Try to find recording in our blob storage by listing blobs
                    _logger.LogInformation($"📥 Searching for recording in blob storage: {recordingIdOrUrl}");

                    var containerClient = _blobServiceClient.GetBlobContainerClient(_recordingsContainerName);

                    // List all blobs and find one matching the recording ID
                    await foreach (var blobItem in containerClient.GetBlobsAsync())
                    {
                        if (blobItem.Name.Contains(recordingIdOrUrl, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation($"📦 Found recording blob: {blobItem.Name}");

                            var blobClient = containerClient.GetBlobClient(blobItem.Name);
                            var memoryStream = new MemoryStream();
                            await blobClient.DownloadToAsync(memoryStream);
                            memoryStream.Position = 0;

                            _logger.LogInformation($"✅ Recording downloaded from blob: {memoryStream.Length} bytes");
                            return (true, memoryStream, null);
                        }
                    }

                    _logger.LogWarning($"⚠️ Recording not found in blob storage: {recordingIdOrUrl}");
                    return (false, null, "Recording not found in blob storage. It may still be processing.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Failed to fetch recording: {recordingIdOrUrl}");
                return (false, null, ex.Message);
            }
        }

        public string GenerateSasUrl(string recordingUrl, int expiryMinutes = 60)
        {
            try
            {
                _logger.LogInformation($"🔐 Generating SAS URL for: {recordingUrl}");

                // Parse the blob URL to extract container and blob name
                var uri = new Uri(recordingUrl);
                var storageAccountName = _configuration["StorageAccountName"];

                // Verify this is our blob storage URL
                if (!uri.Host.Contains($"{storageAccountName}.blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning($"⚠️ URL is not from our blob storage: {recordingUrl}");
                    return recordingUrl; // Return original URL if not from our storage
                }

                // Extract container name and blob path from URL
                // URL format: https://{account}.blob.core.windows.net/{container}/{blobPath}
                var pathSegments = uri.AbsolutePath.TrimStart('/').Split('/', 2);
                if (pathSegments.Length < 2)
                {
                    _logger.LogWarning($"⚠️ Invalid blob URL format: {recordingUrl}");
                    return recordingUrl;
                }

                var containerName = pathSegments[0];
                var blobPath = pathSegments[1];

                _logger.LogInformation($"📦 Container: {containerName}, Blob: {blobPath}");

                // Create a BlobClient with shared key credentials
                var credential = new Azure.Storage.StorageSharedKeyCredential(
                    storageAccountName!,
                    _configuration["StorageAccountKey"]!);

                var blobClient = new BlobClient(uri, credential);

                // Generate SAS token with read permissions
                var sasBuilder = new BlobSasBuilder
                {
                    BlobContainerName = containerName,
                    BlobName = blobPath,
                    Resource = "b", // b = blob
                    StartsOn = DateTimeOffset.UtcNow.AddMinutes(-5), // Start 5 minutes ago to account for clock skew
                    ExpiresOn = DateTimeOffset.UtcNow.AddMinutes(expiryMinutes)
                };

                // Set read permissions
                sasBuilder.SetPermissions(BlobSasPermissions.Read);

                // Generate the SAS token
                var sasToken = blobClient.GenerateSasUri(sasBuilder);
                var sasUrl = sasToken.ToString();

                _logger.LogInformation($"✅ SAS URL generated successfully, expires in {expiryMinutes} minutes");
                return sasUrl;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Failed to generate SAS URL for: {recordingUrl}");
                return recordingUrl; // Return original URL on error
            }
        }
    }
}
