using Serilog;
using HardwareStore.VoiceAI.Diagnostics;
using Azure.Communication.CallAutomation;
using Azure.Messaging;
using Azure.Messaging.EventGrid;
using Azure.Messaging.EventGrid.SystemEvents;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;
using System.ComponentModel.DataAnnotations;
using HardwareStore.VoiceAI;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Services;
using HardwareStore.VoiceAI.Services.Inventory;
using HardwareStore.VoiceAI.Services.StoreHoursServices;
using HardwareStore.VoiceAI.Services.Voice;
using HardwareStore.VoiceAI.Services.CDR;
using HardwareStore.VoiceAI.Services.Auth;
using HardwareStore.VoiceAI.Helpers;
using HardwareStore.VoiceAI.Endpoints;

// Configure Serilog with file rotation and size limits
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/hardware-store-log-.txt",
        rollingInterval: RollingInterval.Day,
        fileSizeLimitBytes: 10 * 1024 * 1024,
        rollOnFileSizeLimit: true,
        retainedFileCountLimit: 10,
        shared: true)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// Get ACS Connection String from appsettings.json
var acsConnectionString = builder.Configuration.GetValue<string>("AcsConnectionString");
ArgumentNullException.ThrowIfNullOrEmpty(acsConnectionString);

// Call Automation Client
var client = new CallAutomationClient(acsConnectionString);

// Register CallAutomationClient in DI container for services that need it
builder.Services.AddSingleton(client);

// Register BlobServiceClient for recording access
var storageAccountName = builder.Configuration["StorageAccountName"];
var storageAccountKey = builder.Configuration["StorageAccountKey"];
if (!string.IsNullOrEmpty(storageAccountName) && !string.IsNullOrEmpty(storageAccountKey))
{
    var blobEndpoint = $"https://{storageAccountName}.blob.core.windows.net";
    var credential = new Azure.Storage.StorageSharedKeyCredential(storageAccountName, storageAccountKey);
    var blobServiceClient = new Azure.Storage.Blobs.BlobServiceClient(new Uri(blobEndpoint), credential);
    builder.Services.AddSingleton(blobServiceClient);
}

// Register core services for dependency injection
builder.Services.AddScoped<IInventoryLookupService, InventoryLookupService>();
builder.Services.AddScoped<IStoreHoursService, StoreHoursService>();
builder.Services.AddScoped<ICallManagementService, CallManagementService>();
builder.Services.AddScoped<IFunctionCallProcessor, FunctionCallProcessor>();
builder.Services.AddScoped<IAudioStreamProcessor, AudioStreamProcessor>();
builder.Services.AddScoped<IVoiceSessionManager, VoiceSessionManager>();

// Register inventory-specific services
builder.Services.AddScoped<InventoryCacheService>();
builder.Services.AddScoped<InventoryTableService>();
builder.Services.AddScoped<ProductSearchService>();

// Register store hours services
builder.Services.AddScoped<StoreHoursTableService>();
builder.Services.AddScoped<IHolidayService, HolidayService>();

// Register voice configuration services
builder.Services.AddScoped<SessionConfigBuilder>();

// Register CDR and authentication services
builder.Services.AddScoped<ICdrTableService, CdrTableService>();
builder.Services.AddScoped<ICdrTrackingService, CdrTrackingService>();
builder.Services.AddScoped<IUserAuthenticationService, UserAuthenticationService>();

// Register Avatar session tracking services
builder.Services.AddScoped<HardwareStore.VoiceAI.Services.Avatar.IAvatarSessionTableService, HardwareStore.VoiceAI.Services.Avatar.AvatarSessionTableService>();
builder.Services.AddSingleton<HardwareStore.VoiceAI.Services.Avatar.IAvatarSessionTrackingService, HardwareStore.VoiceAI.Services.Avatar.AvatarSessionTrackingService>();

// Register call recording services
builder.Services.AddScoped<HardwareStore.VoiceAI.Services.Recording.ICallRecordingService, HardwareStore.VoiceAI.Services.Recording.CallRecordingService>();

// Register log viewer service
builder.Services.AddScoped<HardwareStore.VoiceAI.Services.Logs.ILogViewerService, HardwareStore.VoiceAI.Services.Logs.LogViewerService>();

// Add Razor Pages support
builder.Services.AddRazorPages();

// Configure antiforgery for Razor Pages
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "X-CSRF-TOKEN-COOKIE";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

// Add authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.LogoutPath = "/Logout";
        options.AccessDeniedPath = "/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });

builder.Services.AddAuthorization();

// Validate required configuration at startup
Log.Information("🔍 Validating required configuration...");
var configErrors = new List<string>();

// Required configuration values (reads from environment variables OR appsettings.json)
var requiredConfigs = new Dictionary<string, string?>
{
    ["AcsConnectionString"] = builder.Configuration["AcsConnectionString"],
    ["AzureVoiceLiveApiKey"] = builder.Configuration["AzureVoiceLiveApiKey"],
    ["AzureVoiceLiveEndpoint"] = builder.Configuration["AzureVoiceLiveEndpoint"],
    ["VoiceLiveModel"] = builder.Configuration["VoiceLiveModel"],
    ["StorageUri"] = builder.Configuration["StorageUri"],
    ["StorageAccountName"] = builder.Configuration["StorageAccountName"],
    ["StorageAccountKey"] = builder.Configuration["StorageAccountKey"],
    ["InventoryTableName"] = builder.Configuration["InventoryTableName"],
    ["StoreHoursTableName"] = builder.Configuration["StoreHoursTableName"],
    ["StoreName"] = builder.Configuration["StoreName"],
    ["StorePhone"] = builder.Configuration["StorePhone"],
    ["StoreAddress"] = builder.Configuration["StoreAddress"],
    ["AppBaseUrl"] = builder.Configuration["AppBaseUrl"]
};

foreach (var config in requiredConfigs)
{
    var validation = InputValidationHelper.ValidateRequiredEnvironmentVariable(config.Value, config.Key);
    if (!validation.IsValid)
    {
        configErrors.Add(validation.ErrorMessage!);
        Log.Error($"❌ {validation.ErrorMessage}");
    }
}

// Validate connection string formats
if (!string.IsNullOrEmpty(requiredConfigs["AcsConnectionString"]))
{
    var validation = InputValidationHelper.ValidateConnectionString(
        requiredConfigs["AcsConnectionString"],
        "Azure Communication Services"
    );
    if (!validation.IsValid)
    {
        configErrors.Add(validation.ErrorMessage!);
        Log.Error($"❌ {validation.ErrorMessage}");
    }
}

// Validate URL formats
if (!string.IsNullOrEmpty(requiredConfigs["AzureVoiceLiveEndpoint"]))
{
    var validation = InputValidationHelper.ValidateUrl(
        requiredConfigs["AzureVoiceLiveEndpoint"],
        "Azure Voice Live Endpoint",
        requireHttps: true
    );
    if (!validation.IsValid)
    {
        configErrors.Add(validation.ErrorMessage!);
        Log.Error($"❌ {validation.ErrorMessage}");
    }
}

if (!string.IsNullOrEmpty(requiredConfigs["StorageUri"]))
{
    var validation = InputValidationHelper.ValidateUrl(
        requiredConfigs["StorageUri"],
        "Storage URI",
        requireHttps: true
    );
    if (!validation.IsValid)
    {
        configErrors.Add(validation.ErrorMessage!);
        Log.Error($"❌ {validation.ErrorMessage}");
    }
}

if (configErrors.Any())
{
    var errorMessage = $"Configuration validation failed with {configErrors.Count} error(s). Please check your environment variables.";
    Log.Fatal(errorMessage);
    throw new InvalidOperationException(errorMessage + "\n" + string.Join("\n", configErrors));
}

Log.Information("✅ Configuration validation passed!");

var app = builder.Build();

// Run Azure Storage diagnostics
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    logger.LogInformation("🔍 Running Azure Storage diagnostics...");
    await StorageDiagnostic.RunDiagnosticsAsync(builder.Configuration, logger);

    // If diagnostics pass, populate tables with sample data
    logger.LogInformation("🔄 Populating tables with sample data...");
    await StorageDiagnostic.PopulateTablesFromJsonAsync(builder.Configuration, logger);

    // Initialize default users for web portal
    logger.LogInformation("🔐 Initializing authentication users...");
    var authService = scope.ServiceProvider.GetRequiredService<IUserAuthenticationService>();
    await authService.InitializeDefaultUsersAsync();

    logger.LogInformation("✅ Initialization complete!");
}

// Configure middleware
app.UseAuthentication();
app.UseAuthorization();

var appBaseUrl = builder.Configuration["AppBaseUrl"]?.TrimEnd('/');

// Dictionary to track active call connections
var activeCallConnections = new Dictionary<string, string>();

// Dictionary to track server call IDs for recording
var serverCallIds = new Dictionary<string, string>();

if (string.IsNullOrEmpty(appBaseUrl))
{
    appBaseUrl = $"https://{Environment.GetEnvironmentVariable("WEBSITE_HOSTNAME")}";
    Log.Information($"App base URL: {appBaseUrl}");
}

// Map all API endpoints
app.MapCallEndpoints(client, activeCallConnections, serverCallIds, appBaseUrl);
app.MapRecordingEndpoints();
app.MapAvatarEndpoints();

app.UseWebSockets();

// WebSocket handler for avatar sessions (browser to Azure proxy)
app.Use(async (context, next) =>
{
    if (context.Request.Path == "/ws/avatar")
    {
        if (context.WebSockets.IsWebSocketRequest)
        {
            try
            {
                var webSocket = await context.WebSockets.AcceptWebSocketAsync();
                Log.Information("🎭 Avatar WebSocket connection established from browser");

                var loggerFactory = app.Services.GetRequiredService<ILoggerFactory>();
                var proxyLogger = loggerFactory.CreateLogger<HardwareStore.VoiceAI.Services.Avatar.AvatarWebSocketProxy>();

                var proxy = new HardwareStore.VoiceAI.Services.Avatar.AvatarWebSocketProxy(
                    webSocket,
                    builder.Configuration,
                    proxyLogger);

                await proxy.StartProxyAsync();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "❌ Avatar WebSocket proxy error");
            }
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
    }
    else
    {
        await next(context);
    }
});

// WebSocket handler for real-time audio processing (PSTN calls)
app.Use(async (context, next) =>
{
    if (context.Request.Path == "/ws")
    {
        if (context.WebSockets.IsWebSocketRequest)
        {
            try
            {
                var webSocket = await context.WebSockets.AcceptWebSocketAsync();
                var callerId = context.Request.Query["callerId"].FirstOrDefault() ?? "Unknown";
                
                Log.Information($"Hardware store WebSocket connection established - Caller: {callerId}");

                var loggerFactory = app.Services.GetRequiredService<ILoggerFactory>();
                var aiLogger = loggerFactory.CreateLogger<HardwareStoreVoiceService>();
                
                using var scope = app.Services.CreateScope();
                var serviceProvider = scope.ServiceProvider;
                
                var mediaService = new AcsMediaStreamingHandler(
                    webSocket,
                    builder.Configuration,
                    aiLogger,
                    callerId,
                    client,
                    activeCallConnections,
                    serverCallIds,
                    serviceProvider);

                await mediaService.ProcessWebSocketAsync();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Hardware store WebSocket error");
            }
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
    }
    else
    {
        await next(context);
    }
});

// Map Razor Pages for CDR web portal
app.MapRazorPages();

await app.RunAsync();
