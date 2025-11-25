using HardwareStore.VoiceAI.Models;

namespace HardwareStore.VoiceAI.Services.Interfaces
{
    public interface IInventoryLookupService
    {
        Task<InventorySearchResult> SearchProductsAsync(string searchTerm);
        Task<Product?> GetProductBySkuAsync(string sku);
        Task<List<Product>> GetProductsByCategoryAsync(string category);
        Task<List<string>> GetAvailableCategoriesAsync();
        Task<bool> IsProductInStockAsync(string productName);
        string FormatProductsForVoice(List<Product> products, int maxResults = 3);
        string FormatStockLevels(Product product);
    }

    public interface IStoreHoursService
    {
        Task<StoreHours> GetTodaysHoursAsync();
        Task<StoreHours> GetHoursForDateAsync(DateTime date);
        Task<bool> IsCurrentlyOpenAsync();
        Task<string> GetClosingTimeForTodayAsync();
        Task<string> GetOpeningTimeForTomorrowAsync();
        Task<List<StoreHours>> GetWeeklyHoursAsync();
        string FormatStoreInfo();
        Task<string> FormatCurrentStatusAsync();
    }

    public interface IFunctionCallProcessor
    {
        Task<FunctionCallResult> ProcessFunctionCallAsync(string functionName, string arguments, string callId, string callerId);
        Task<bool> SendFunctionResponseAsync(string callId, string output, Func<string, CancellationToken, Task> sendMessageCallback);
    }

    public interface ICallManagementService
    {
        void Initialize(Azure.Communication.CallAutomation.CallAutomationClient callAutomationClient, Dictionary<string, string> activeCallConnections);
        Task<bool> HangUpCallAsync(string callerId);
        bool IsCallActive(string callerId);
        string? GetCallConnectionId(string callerId);
    }

    public interface IAudioStreamProcessor
    {
        Task<bool> ProcessAudioDeltaAsync(string deltaData, AcsMediaStreamingHandler mediaStreaming);
        Task<bool> HandleVoiceActivityAsync(bool isStarted, AcsMediaStreamingHandler mediaStreaming);
        Task<bool> SendAudioToExternalAIAsync(byte[] audioData, Func<string, CancellationToken, Task> sendMessageCallback);
    }

    public interface IVoiceSessionManager
    {
        Task<bool> ConnectAsync(string endpoint, string apiKey, string model);
        Task<bool> UpdateSessionAsync(SessionConfig config);
        Task<bool> StartResponseAsync();
        Task<bool> SendMessageAsync(string message, CancellationToken cancellationToken = default);
        Task<string?> ReceiveMessageAsync(CancellationToken cancellationToken = default);
        bool IsConnected { get; }
        Task<bool> CloseAsync();
    }
}
