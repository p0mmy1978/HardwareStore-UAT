using Azure.Messaging;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Serilog;
using Azure.Communication.CallAutomation;
using HardwareStore.VoiceAI.Services.CDR;
using HardwareStore.VoiceAI.Services.Recording;

namespace HardwareStore.VoiceAI.Endpoints
{
    public static class RecordingEndpoints
    {
        public static void MapRecordingEndpoints(this WebApplication app)
        {
            app.MapPost("/api/recordingCallback", async (
                [FromBody] CloudEvent[] cloudEvents,
                ILogger<Program> logger) =>
            {
                foreach (var cloudEvent in cloudEvents)
                {
                    try
                    {
                        logger.LogInformation($"📼 Recording callback received - Type: {cloudEvent.Type}");
                        logger.LogInformation($"📼 Recording event data: {JsonConvert.SerializeObject(cloudEvent, Formatting.Indented)}");

                        var eventData = CallAutomationEventParser.Parse(cloudEvent);

                        if (eventData != null)
                        {
                            logger.LogInformation($"📼 Parsed event type: {eventData.GetType().Name}");
                            logger.LogInformation($"📼 Full parsed data: {JsonConvert.SerializeObject(eventData, Formatting.Indented)}");
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Error processing recording callback");
                    }
                }
                return Results.Ok();
            });

            app.MapGet("/api/recordings/{callId}", async (
                [FromRoute] string callId,
                ILogger<Program> logger,
                [FromServices] ICdrTableService cdrTableService,
                [FromServices] ICallRecordingService callRecordingService) =>
            {
                try
                {
                    var cdr = await cdrTableService.GetCdrAsync(callId);
                    if (cdr == null)
                    {
                        logger.LogWarning($"CDR not found for call ID: {callId}");
                        return Results.NotFound("Call record not found");
                    }

                    if (string.IsNullOrEmpty(cdr.RecordingUrl))
                    {
                        logger.LogWarning($"No recording URL found for call ID: {callId}");
                        return Results.NotFound("Recording not available");
                    }

                    var sasUrl = callRecordingService.GenerateSasUrl(cdr.RecordingUrl, expiryMinutes: 60);

                    logger.LogInformation($"📤 Redirecting to SAS URL for call ID: {callId}");

                    return Results.Redirect(sasUrl);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"Error serving recording for call ID: {callId}");
                    return Results.Problem("Error retrieving recording");
                }
            });

            app.MapPost("/api/admin/fix-recording-url/{callId}", async (
                [FromRoute] string callId,
                ILogger<Program> logger,
                [FromServices] ICdrTableService cdrTableService,
                [FromServices] BlobServiceClient blobServiceClient,
                IConfiguration configuration) =>
            {
                try
                {
                    logger.LogInformation($"🔧 Attempting to fix recording URL for call ID: {callId}");

                    var cdr = await cdrTableService.GetCdrAsync(callId);
                    if (cdr == null)
                    {
                        logger.LogWarning($"CDR not found for call ID: {callId}");
                        return Results.NotFound("Call record not found");
                    }

                    if (string.IsNullOrEmpty(cdr.RecordingUrl))
                    {
                        logger.LogWarning($"No recording URL in CDR for call ID: {callId}");
                        return Results.NotFound("No recording URL to fix");
                    }

                    logger.LogInformation($"Current recording URL: {cdr.RecordingUrl}");

                    var uri = new Uri(cdr.RecordingUrl);
                    var pathSegments = uri.AbsolutePath.TrimStart('/').Split('/');

                    if (pathSegments.Length < 3)
                    {
                        return Results.BadRequest("Invalid recording URL format");
                    }

                    var containerName = pathSegments[0];
                    var dateFolder = pathSegments[1];
                    var callFolder = pathSegments[2];

                    logger.LogInformation($"Searching for .wav file in: {containerName}/{dateFolder}/{callFolder}/");

                    var containerClient = blobServiceClient.GetBlobContainerClient(containerName);
                    var prefix = $"{dateFolder}/{callFolder}/";

                    string? wavFileUrl = null;
                    await foreach (var blobItem in containerClient.GetBlobsAsync(prefix: prefix))
                    {
                        if (blobItem.Name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) &&
                            !blobItem.Name.Contains("metadata", StringComparison.OrdinalIgnoreCase))
                        {
                            var storageAccountName = configuration["StorageAccountName"];
                            wavFileUrl = $"https://{storageAccountName}.blob.core.windows.net/{containerName}/{blobItem.Name}";
                            logger.LogInformation($"✅ Found .wav file: {blobItem.Name}");
                            break;
                        }
                    }

                    if (wavFileUrl == null)
                    {
                        logger.LogWarning($"No .wav file found in folder: {prefix}");
                        return Results.NotFound("No .wav file found for this recording");
                    }

                    cdr.RecordingUrl = wavFileUrl;
                    await cdrTableService.UpdateCdrAsync(cdr);

                    logger.LogInformation($"✅ Recording URL updated successfully for call ID: {callId}");
                    logger.LogInformation($"New URL: {wavFileUrl}");

                    return Results.Ok(new {
                        callId = callId,
                        oldUrl = cdr.RecordingUrl,
                        newUrl = wavFileUrl,
                        message = "Recording URL fixed successfully"
                    });
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"Error fixing recording URL for call ID: {callId}");
                    return Results.Problem("Error fixing recording URL");
                }
            }).RequireAuthorization();
        }
    }
}
