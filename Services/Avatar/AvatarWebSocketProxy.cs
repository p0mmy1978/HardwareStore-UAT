using System.Net.WebSockets;
using System.Text;
using System.Net.Http.Headers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HardwareStore.VoiceAI.Services.Avatar
{
    /// <summary>
    /// WebSocket proxy that relays messages between browser and Azure Voice Live API.
    /// Handles authentication with Azure using API key from server configuration.
    /// </summary>
    public class AvatarWebSocketProxy
    {
        private readonly WebSocket _browserSocket;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AvatarWebSocketProxy> _logger;
        private ClientWebSocket? _azureSocket;
        private readonly CancellationTokenSource _cancellationTokenSource;

        public AvatarWebSocketProxy(
            WebSocket browserSocket,
            IConfiguration configuration,
            ILogger<AvatarWebSocketProxy> logger)
        {
            _browserSocket = browserSocket;
            _configuration = configuration;
            _logger = logger;
            _cancellationTokenSource = new CancellationTokenSource();
        }

        public async Task StartProxyAsync()
        {
            try
            {
                _logger.LogInformation("🎭 Starting avatar WebSocket proxy...");

                // Connect to Azure Voice Live API
                await ConnectToAzureAsync();

                // Start bidirectional relay
                var browserToAzureTask = RelayBrowserToAzureAsync();
                var azureToBrowserTask = RelayAzureToBrowserAsync();

                // Wait for either connection to close
                await Task.WhenAny(browserToAzureTask, azureToBrowserTask);

                _logger.LogInformation("🎭 Avatar proxy session ended");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in avatar WebSocket proxy");
            }
            finally
            {
                await CleanupAsync();
            }
        }

        private async Task ConnectToAzureAsync()
        {
            var endpoint = _configuration["AzureVoiceLiveEndpoint"]?.TrimEnd('/');
            var apiKey = _configuration["AzureVoiceLiveApiKey"];
            var model = _configuration["VoiceLiveModel"];

            if (string.IsNullOrEmpty(endpoint) || string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(model))
            {
                throw new InvalidOperationException("Azure Voice Live configuration is missing");
            }

            // Build WebSocket URL
            var wsEndpoint = endpoint.Replace("https://", "wss://");
            var wsUrl = $"{wsEndpoint}/voice-agent/realtime?api-version=2025-05-01-preview&model={model}";

            _logger.LogInformation($"🔗 Connecting to Azure Voice Live: {wsUrl}");

            // Create client WebSocket with authentication
            _azureSocket = new ClientWebSocket();

            // Add authentication header
            _azureSocket.Options.SetRequestHeader("api-key", apiKey);

            // Set additional headers
            _azureSocket.Options.SetRequestHeader("User-Agent", "HardwareStoreVoiceAI/1.0");

            // Connect to Azure
            await _azureSocket.ConnectAsync(new Uri(wsUrl), _cancellationTokenSource.Token);

            _logger.LogInformation("✅ Connected to Azure Voice Live API");
        }

        private async Task RelayBrowserToAzureAsync()
        {
            var buffer = new byte[1024 * 64]; // 64KB buffer

            try
            {
                while (_browserSocket.State == WebSocketState.Open &&
                       _azureSocket?.State == WebSocketState.Open)
                {
                    // Receive from browser
                    var result = await _browserSocket.ReceiveAsync(
                        new ArraySegment<byte>(buffer),
                        _cancellationTokenSource.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.LogInformation("📤 Browser closed connection");
                        break;
                    }

                    // Forward to Azure
                    if (_azureSocket != null && _azureSocket.State == WebSocketState.Open)
                    {
                        await _azureSocket.SendAsync(
                            new ArraySegment<byte>(buffer, 0, result.Count),
                            result.MessageType,
                            result.EndOfMessage,
                            _cancellationTokenSource.Token);

                        // Log message for debugging (first 200 chars)
                        if (result.MessageType == WebSocketMessageType.Text)
                        {
                            var message = Encoding.UTF8.GetString(buffer, 0, Math.Min(result.Count, 200));
                            _logger.LogDebug($"📤 Browser → Azure: {message}...");
                        }
                    }
                }
            }
            catch (WebSocketException ex)
            {
                _logger.LogWarning($"⚠️ Browser to Azure relay ended: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in browser to Azure relay");
            }
        }

        private async Task RelayAzureToBrowserAsync()
        {
            var buffer = new byte[1024 * 64]; // 64KB buffer

            try
            {
                while (_azureSocket?.State == WebSocketState.Open &&
                       _browserSocket.State == WebSocketState.Open)
                {
                    // Receive from Azure
                    var result = await _azureSocket.ReceiveAsync(
                        new ArraySegment<byte>(buffer),
                        _cancellationTokenSource.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.LogInformation("📥 Azure closed connection");
                        break;
                    }

                    // Forward to browser
                    if (_browserSocket.State == WebSocketState.Open)
                    {
                        await _browserSocket.SendAsync(
                            new ArraySegment<byte>(buffer, 0, result.Count),
                            result.MessageType,
                            result.EndOfMessage,
                            _cancellationTokenSource.Token);

                        if (result.MessageType == WebSocketMessageType.Text)
                        {
                            var message = Encoding.UTF8.GetString(buffer, 0, result.Count);

                            try
                            {
                                var json = JObject.Parse(message);
                                var type = json["type"]?.ToString();

                                if (string.Equals(type, "error", StringComparison.OrdinalIgnoreCase))
                                {
                                    _logger.LogError("🚨 Azure error payload: {Payload}", message);
                                }
                                else
                                {
                                    var preview = message.Length > 200 ? message[..200] + "..." : message;
                                    _logger.LogDebug("📥 Azure → Browser: {Payload}", preview);
                                }
                            }
                            catch (JsonException)
                            {
                                var preview = message.Length > 200 ? message[..200] + "..." : message;
                                _logger.LogDebug("📥 Azure → Browser (raw): {Payload}", preview);
                            }
                        }
                    }
                }
            }
            catch (WebSocketException ex)
            {
                _logger.LogWarning($"⚠️ Azure to browser relay ended: {ex.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in Azure to browser relay");
            }
        }

        private async Task CleanupAsync()
        {
            _logger.LogInformation("🧹 Cleaning up avatar proxy connections...");

            _cancellationTokenSource.Cancel();

            // Close Azure connection
            if (_azureSocket?.State == WebSocketState.Open)
            {
                try
                {
                    await _azureSocket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Proxy closing",
                        CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"⚠️ Error closing Azure connection: {ex.Message}");
                }
            }

            _azureSocket?.Dispose();

            // Close browser connection
            if (_browserSocket.State == WebSocketState.Open)
            {
                try
                {
                    await _browserSocket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Proxy closing",
                        CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"⚠️ Error closing browser connection: {ex.Message}");
                }
            }

            _cancellationTokenSource.Dispose();

            _logger.LogInformation("✅ Avatar proxy cleanup complete");
        }
    }
}
