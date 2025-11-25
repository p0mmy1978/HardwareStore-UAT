using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Serilog;
using HardwareStore.VoiceAI.Services.Voice;
using HardwareStore.VoiceAI.Services.Inventory;
using HardwareStore.VoiceAI.Services.StoreHoursServices;
using HardwareStore.VoiceAI.Services.Interfaces;
using HardwareStore.VoiceAI.Services.Avatar;

namespace HardwareStore.VoiceAI.Endpoints
{
    public record SearchInventoryRequest(string SearchTerm);
    public record CheckStoreHoursRequest(string Query);
    public record StartSessionRequest(string SessionId, string UserIdentifier, string BrowserInfo);
    public record TrackFunctionRequest(string SessionId, string FunctionName);
    public record TrackMessageRequest(string SessionId);
    public record AddSummaryRequest(string SessionId, string Text);
    public record EndSessionRequest(string SessionId, string Outcome);

    public static class AvatarEndpoints
    {
        public static void MapAvatarEndpoints(this WebApplication app)
        {
            // API endpoint for avatar configuration
            app.MapGet("/api/avatar/config", (IConfiguration configuration, HttpContext httpContext) =>
            {
                var endpoint = configuration["AzureVoiceLiveEndpoint"]?.TrimEnd('/');
                var apiKey = configuration["AzureVoiceLiveApiKey"];
                var model = configuration["VoiceLiveModel"];

                if (string.IsNullOrEmpty(endpoint) || string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(model))
                {
                    return Results.Problem("Azure Voice Live configuration is missing");
                }

                // Build WebSocket URL pointing to our server proxy (not directly to Azure)
                // Check for forwarded headers (Dev Tunnel, reverse proxy, etc.)
                var host = httpContext.Request.Headers["X-Forwarded-Host"].FirstOrDefault()
                           ?? httpContext.Request.Headers["X-Original-Host"].FirstOrDefault()
                           ?? httpContext.Request.Host.ToString();

                // Check for forwarded protocol
                var proto = httpContext.Request.Headers["X-Forwarded-Proto"].FirstOrDefault();
                var scheme = !string.IsNullOrEmpty(proto) && proto == "https" ? "wss"
                             : httpContext.Request.IsHttps ? "wss"
                             : "ws";

                var wsUrl = $"{scheme}://{host}/ws/avatar";

                Log.Information($"🎭 Avatar config requested - WebSocket URL: {wsUrl}");

                return Results.Ok(new
                {
                    wsUrl = wsUrl,
                    model = model,
                    storeName = configuration["StoreName"] ?? "Hardware Store"
                });
            });

            // API endpoint for avatar session configuration
            app.MapGet("/api/avatar/session-config", (
                SessionConfigBuilder sessionConfigBuilder,
                IConfiguration configuration) =>
            {
                try
                {
                    var sessionConfig = sessionConfigBuilder.BuildSessionConfigForAvatar();

                    var payloadJson = JsonConvert.SerializeObject(sessionConfig, Formatting.Indented);
                    Log.Information("🎭 Built avatar session config with hardware store instructions\n{Payload}", payloadJson);

                    return Results.Ok(sessionConfig);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error building avatar session configuration");
                    return Results.Problem("Error building session configuration");
                }
            });

            // Avatar function execution endpoints
            app.MapPost("/api/avatar/functions/search-inventory", async (
                [FromBody] SearchInventoryRequest request,
                [FromServices] IInventoryLookupService inventoryService,
                ILogger<Program> logger) =>
            {
                try
                {
                    logger.LogInformation($"🔍 Avatar searching inventory: {request.SearchTerm}");

                    var searchResult = await inventoryService.SearchProductsAsync(request.SearchTerm);

                    return Results.Ok(new
                    {
                        success = true,
                        results = searchResult.Products.Select(p => new
                        {
                            name = p.Name,
                            brand = p.Brand,
                            price = p.Price,
                            salePrice = p.SalePrice,
                            quantity = p.Quantity,
                            aisle = p.Aisle,
                            bay = p.Bay,
                            inStock = p.Quantity > 0
                        }).ToList()
                    });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error searching inventory for avatar");
                    return Results.Ok(new { success = false, error = ex.Message });
                }
            });

            app.MapPost("/api/avatar/functions/check-store-hours", async (
                [FromBody] CheckStoreHoursRequest request,
                [FromServices] IStoreHoursService storeHoursService,
                ILogger<Program> logger) =>
            {
                try
                {
                    logger.LogInformation($"🕐 Avatar checking store hours: {request.Query}");

                    var result = request.Query.ToLower() switch
                    {
                        "today" => (await storeHoursService.GetTodaysHoursAsync()).ToString(),
                        "tomorrow" => await storeHoursService.GetOpeningTimeForTomorrowAsync(),
                        "closing_time" => await storeHoursService.GetClosingTimeForTodayAsync(),
                        "current_status" => await storeHoursService.FormatCurrentStatusAsync(),
                        _ => "Invalid query type"
                    };

                    return Results.Ok(new { success = true, result = result });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error checking store hours for avatar");
                    return Results.Ok(new { success = false, error = ex.Message });
                }
            });

            app.MapPost("/api/avatar/functions/get-store-info", (
                IConfiguration configuration,
                ILogger<Program> logger) =>
            {
                try
                {
                    logger.LogInformation("ℹ️ Avatar getting store info");

                    var storeName = configuration["StoreName"] ?? "Hardware Store";
                    var storePhone = configuration["StorePhone"] ?? "Not available";
                    var storeAddress = configuration["StoreAddress"] ?? "Not available";

                    var info = $"{storeName} is located at {storeAddress}. Phone: {storePhone}";

                    return Results.Ok(new { success = true, result = info });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error getting store info for avatar");
                    return Results.Ok(new { success = false, error = ex.Message });
                }
            });

            // Session tracking endpoints
            app.MapPost("/api/avatar/session/start", (
                [FromBody] StartSessionRequest request,
                [FromServices] IAvatarSessionTrackingService? trackingService,
                ILogger<Program> logger) =>
            {
                try
                {
                    if (trackingService == null)
                    {
                        logger.LogWarning("Avatar session tracking service not available");
                        return Results.Ok(new { success = false, message = "Tracking not available" });
                    }

                    trackingService.StartSession(request.SessionId, request.UserIdentifier, request.BrowserInfo);
                    return Results.Ok(new { success = true });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"Error starting session tracking for {request.SessionId}");
                    return Results.Ok(new { success = false, error = ex.Message });
                }
            });

            app.MapPost("/api/avatar/session/track-function", (
                [FromBody] TrackFunctionRequest request,
                [FromServices] IAvatarSessionTrackingService? trackingService,
                ILogger<Program> logger) =>
            {
                try
                {
                    trackingService?.RecordFunctionCall(request.SessionId, request.FunctionName);
                    return Results.Ok(new { success = true });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"Error tracking function for session {request.SessionId}");
                    return Results.Ok(new { success = false, error = ex.Message });
                }
            });

            app.MapPost("/api/avatar/session/track-message", (
                [FromBody] TrackMessageRequest request,
                [FromServices] IAvatarSessionTrackingService? trackingService) =>
            {
                trackingService?.RecordMessage(request.SessionId);
                return Results.Ok(new { success = true });
            });

            app.MapPost("/api/avatar/session/add-summary", (
                [FromBody] AddSummaryRequest request,
                [FromServices] IAvatarSessionTrackingService? trackingService) =>
            {
                trackingService?.AddToSummary(request.SessionId, request.Text);
                return Results.Ok(new { success = true });
            });

            app.MapPost("/api/avatar/session/end", async (
                [FromBody] EndSessionRequest request,
                [FromServices] IAvatarSessionTrackingService? trackingService,
                ILogger<Program> logger) =>
            {
                try
                {
                    if (trackingService == null)
                    {
                        logger.LogWarning("Avatar session tracking service not available");
                        return Results.Ok(new { success = false, message = "Tracking not available" });
                    }

                    await trackingService.EndSessionAsync(request.SessionId, request.Outcome);
                    return Results.Ok(new { success = true });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"Error ending session tracking for {request.SessionId}");
                    return Results.Ok(new { success = false, error = ex.Message });
                }
            });

            // Session query endpoints for dashboard
            app.MapGet("/api/avatar/sessions", async (
                [FromServices] IAvatarSessionTableService? sessionTableService,
                [FromQuery] DateTime? startDate,
                [FromQuery] DateTime? endDate,
                [FromQuery] string? userIdentifier,
                [FromQuery] int maxResults = 100) =>
            {
                if (sessionTableService == null)
                {
                    return Results.Ok(new { success = false, sessions = new List<object>() });
                }

                try
                {
                    var sessions = !string.IsNullOrEmpty(userIdentifier)
                        ? await sessionTableService.GetSessionsByUserAsync(userIdentifier, maxResults)
                        : startDate.HasValue && endDate.HasValue
                            ? await sessionTableService.GetSessionsByDateRangeAsync(startDate.Value, endDate.Value, maxResults)
                            : await sessionTableService.GetAllSessionsAsync(maxResults);

                    return Results.Ok(new { success = true, sessions });
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error retrieving avatar sessions");
                    return Results.Ok(new { success = false, error = ex.Message, sessions = new List<object>() });
                }
            });

            app.MapGet("/api/avatar/sessions/{sessionId}", async (
                string sessionId,
                [FromServices] IAvatarSessionTableService? sessionTableService) =>
            {
                if (sessionTableService == null)
                {
                    return Results.NotFound();
                }

                try
                {
                    var session = await sessionTableService.GetSessionAsync(sessionId);
                    return session != null ? Results.Ok(session) : Results.NotFound();
                }
                catch (Exception ex)
                {
                    Log.Error(ex, $"Error retrieving avatar session {sessionId}");
                    return Results.Problem("Error retrieving session");
                }
            });
        }
    }
}
