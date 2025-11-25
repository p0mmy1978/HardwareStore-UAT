using Azure.Communication.CallAutomation;
using Azure.Messaging;
using Azure.Messaging.EventGrid;
using Azure.Messaging.EventGrid.SystemEvents;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Serilog;
using System.ComponentModel.DataAnnotations;

namespace HardwareStore.VoiceAI.Endpoints
{
    public static class CallEndpoints
    {
        public static void MapCallEndpoints(
            this WebApplication app,
            CallAutomationClient client,
            Dictionary<string, string> activeCallConnections,
            Dictionary<string, string> serverCallIds,
            string appBaseUrl)
        {
            app.MapGet("/", () => "Hardware Store Voice AI - Ready for calls!");

            app.MapPost("/api/incomingCall", async (
                [FromBody] EventGridEvent[] eventGridEvents,
                ILogger<Program> logger) =>
            {
                if (eventGridEvents == null || eventGridEvents.Length == 0)
                {
                    logger.LogWarning("⚠️ Received empty or null event grid events");
                    return Results.BadRequest("Event data is required");
                }

                foreach (var eventGridEvent in eventGridEvents)
                {
                    Console.WriteLine($"Incoming call event received for hardware store.");

                    if (eventGridEvent.Data == null)
                    {
                        logger.LogWarning("⚠️ Event data is null");
                        return Results.BadRequest("Event data is required");
                    }

                    if (eventGridEvent.TryGetSystemEventData(out object eventData))
                    {
                        if (eventData is SubscriptionValidationEventData subscriptionValidationEventData)
                        {
                            var responseData = new SubscriptionValidationResponse
                            {
                                ValidationResponse = subscriptionValidationEventData.ValidationCode
                            };
                            return Results.Ok(responseData);
                        }
                    }

                    var jsonObject = Helper.GetJsonObject(eventGridEvent.Data);
                    var callerId = Helper.GetCallerId(jsonObject);
                    var incomingCallContext = Helper.GetIncomingCallContext(jsonObject);

                    if (string.IsNullOrWhiteSpace(callerId))
                    {
                        logger.LogWarning("⚠️ Caller ID is missing or invalid");
                        return Results.BadRequest("Caller ID is required");
                    }

                    if (string.IsNullOrWhiteSpace(incomingCallContext))
                    {
                        logger.LogWarning("⚠️ Incoming call context is missing");
                        return Results.BadRequest("Incoming call context is required");
                    }

                    logger.LogInformation($"Hardware Store Call - Caller ID: {callerId}");

                    var callbackUri = new Uri(new Uri(appBaseUrl), $"/api/callbacks/{Guid.NewGuid()}?callerId={callerId}");
                    var websocketUri = appBaseUrl.Replace("https", "wss") + $"/ws?callerId={callerId}";

                    logger.LogInformation($"Callback URL: {callbackUri}");
                    logger.LogInformation($"WebSocket URL: {websocketUri}");

                    var mediaStreamingOptions = new MediaStreamingOptions(MediaStreamingAudioChannel.Mixed)
                    {
                        TransportUri = new Uri(websocketUri),
                        MediaStreamingContent = MediaStreamingContent.Audio,
                        StartMediaStreaming = true,
                        EnableBidirectional = true,
                        AudioFormat = AudioFormat.Pcm24KMono
                    };

                    var options = new AnswerCallOptions(incomingCallContext, callbackUri)
                    {
                        MediaStreamingOptions = mediaStreamingOptions,
                    };

                    AnswerCallResult answerCallResult = await client.AnswerCallAsync(options);
                    var connectionId = answerCallResult.CallConnection.CallConnectionId;
                    logger.LogInformation($"Hardware store call answered - Connection ID: {connectionId}");
                }
                return Results.Ok();
            });

            app.MapPost("/api/callbacks/{contextId}", async (
                [FromBody] CloudEvent[] cloudEvents,
                [FromRoute] string contextId,
                [Required] string callerId,
                ILogger<Program> logger) =>
            {
                foreach (var cloudEvent in cloudEvents)
                {
                    CallAutomationEventBase @event = CallAutomationEventParser.Parse(cloudEvent);
                    logger.LogInformation($"Event: {JsonConvert.SerializeObject(@event, Formatting.Indented)}");

                    if (@event is CallConnected callConnectedEvent)
                    {
                        activeCallConnections[contextId] = callConnectedEvent.CallConnectionId;
                        logger.LogInformation($"Call connected: {callConnectedEvent.CallConnectionId}");

                        try
                        {
                            var callConnection = client.GetCallConnection(callConnectedEvent.CallConnectionId);
                            var properties = await callConnection.GetCallConnectionPropertiesAsync();

                            if (!string.IsNullOrEmpty(properties.Value.ServerCallId))
                            {
                                serverCallIds[callerId] = properties.Value.ServerCallId;
                                logger.LogInformation($"📼 Stored server call ID for recording: {properties.Value.ServerCallId}");
                            }
                            else
                            {
                                logger.LogWarning("⚠️ Server call ID is null in call properties");
                            }
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "❌ Failed to retrieve server call ID for recording");
                        }
                    }
                    else if (@event is CallDisconnected callDisconnectedEvent)
                    {
                        activeCallConnections.Remove(contextId);
                        logger.LogInformation($"Call disconnected: {contextId}");
                    }
                }

                return Results.Ok();
            });
        }
    }
}
