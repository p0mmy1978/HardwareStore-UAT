# Web-Based Avatar Interface

## Overview

The Hardware Store Voice AI includes a web-based avatar interface that allows users to interact with the AI assistant through their browser. Features real-time voice conversation, WebSocket audio streaming, and comprehensive session tracking.

## Quick Access

- **Avatar Interface**: `https://yourdomain.com/Avatar`
- **Session Dashboard**: `https://yourdomain.com/AvatarSessions/Dashboard` (requires login)

## Features

### 1. Real-Time Voice Interaction
- Browser microphone capture with noise suppression
- Echo cancellation and auto-gain control
- 24kHz audio sampling rate
- Mute/unmute toggle
- WebSocket-based audio streaming

### 2. Same AI Intelligence
- Reuses existing SessionConfigBuilder for consistent behavior
- Same AI instructions and personality as phone calls
- Access to inventory, store hours, and all functions
- Time-aware greetings (Good morning/afternoon/evening)

### 3. Session Tracking & Analytics
- **Automatic Tracking**: All sessions automatically tracked
- **CDR Dashboard**: View all avatar sessions with statistics
- **Detailed Records**: Full conversation logs, function calls, duration
- **Connection Metrics**: Audio packets, connection quality
- **Search & Filter**: By date range, user identifier

### 4. Modern UI
- Clean, responsive design with Bootstrap 5
- Real-time connection status indicators
- Session metrics display
- Welcome screen: "Bob's Hardware Store - Press Start Session to speak with Bob"

## Architecture

```
Browser Client (JavaScript)
    ↓
POST /api/avatar/session/start → AvatarSessionTrackingService
    ↓
WebSocket /ws/avatar → Azure Voice Live API
    ↓ (during session)
Track functions: POST /api/avatar/session/track-function
Track messages: POST /api/avatar/session/track-message
Add to summary: POST /api/avatar/session/add-summary
    ↓
Shared Services (SessionConfigBuilder, FunctionCallProcessor)
    ↓
POST /api/avatar/session/end → Save to Azure Table Storage (AvatarSessions table)
```

### Key Differences from PSTN Calls

| Feature | PSTN Calls | Avatar Interface |
|---------|-----------|------------------|
| **Connection** | Browser → ACS → Azure Voice Live | Browser → WebSocket Proxy → Azure Voice Live |
| **Audio Input** | Phone microphone | Browser microphone (WebRTC) |
| **Audio Output** | Phone speaker | Browser speakers |
| **Recording** | Azure Blob Storage (.wav files) | Not implemented |
| **AI Configuration** | SessionConfigBuilder | Same SessionConfigBuilder |
| **Functions** | Same (inventory, hours, etc.) | Same (inventory, hours, etc.) |
| **CDR Tracking** | CdrTrackingService | AvatarSessionTrackingService |
| **CDR Storage** | CallDetailRecords table | AvatarSessions table |

## Files Created

### Backend Services
- **Services/Avatar/AvatarSessionTrackingService.cs** - Real-time session tracking
- **Services/Avatar/AvatarSessionTableService.cs** - Azure Table Storage operations
- **Models/AvatarSessionRecord.cs** - Session data model
- **Endpoints/AvatarEndpoints.cs** - REST APIs for session tracking and configuration

### Frontend Pages
- **Pages/Avatar/Index.cshtml** - Avatar web interface (JavaScript-based)
- **Pages/AvatarSessions/Dashboard.cshtml** - Session CDR dashboard
- **Pages/AvatarSessions/Details.cshtml** - Individual session details

### API Endpoints

#### Configuration Endpoints
- `GET /api/avatar/config` - Returns WebSocket URL for browser connection
- `GET /api/avatar/session-config` - Returns AI session configuration

#### Session Tracking Endpoints
- `POST /api/avatar/session/start` - Start tracking a new session
- `POST /api/avatar/session/track-function` - Track a function call
- `POST /api/avatar/session/track-message` - Track a message
- `POST /api/avatar/session/add-summary` - Add to conversation summary
- `POST /api/avatar/session/end` - End session and save to storage

#### Session Query Endpoints
- `GET /api/avatar/sessions` - Get all sessions (supports filters)
- `GET /api/avatar/sessions/{sessionId}` - Get specific session

#### Function Endpoints (same as phone calls)
- `POST /api/avatar/functions/search-inventory` - Search products
- `POST /api/avatar/functions/check-store-hours` - Check store hours
- `POST /api/avatar/functions/get-store-info` - Get store information

## How It Works

### 1. User Visits `/Avatar`
- JavaScript loads Avatar UI
- Welcome message displayed: "Bob's Hardware Store - Press Start Session to speak with Bob"
- User clicks "Start Session"

### 2. Session Initialization
```javascript
// Generate unique session ID
sessionId = 'avatar-' + Date.now() + '-' + randomString();

// Start tracking
POST /api/avatar/session/start
{
  "sessionId": "avatar-1234567890-abc123",
  "userIdentifier": "user-xyz",
  "browserInfo": "Mozilla/5.0..."
}

// Fetch config
GET /api/avatar/config → { wsUrl: "wss://..." }
GET /api/avatar/session-config → { session config }

// Connect WebSocket
ws = new WebSocket(wsUrl);
```

### 3. During Session
```javascript
// When AI calls a function
onFunctionCall(functionName) {
  POST /api/avatar/session/track-function
  { "sessionId": "...", "functionName": "search_inventory" }
}

// When messages exchanged
onMessage() {
  POST /api/avatar/session/track-message
  { "sessionId": "..." }
}

// Accumulate conversation
onTranscriptComplete(text) {
  POST /api/avatar/session/add-summary
  { "sessionId": "...", "text": "User: ... Assistant: ..." }
}
```

### 4. Session End
```javascript
// User clicks "End Session" or disconnects
POST /api/avatar/session/end
{
  "sessionId": "...",
  "outcome": "Completed"
}

// Session saved to Azure Table Storage (AvatarSessions table)
```

## Session Data Tracked

Each avatar session tracks:
- **Session ID**: Unique identifier
- **User Identifier**: Browser-based user ID (stored in sessionStorage)
- **Browser Info**: User agent string
- **Start/End Times**: UTC timestamps
- **Duration**: Calculated from start/end times
- **Outcome**: Completed, Disconnected, Error
- **Status**: Active, Ended, Error
- **Functions Called**: Array of function names
- **Conversation Summary**: Full conversation (up to 2000 chars)
- **Message Count**: Total messages exchanged
- **Function Call Count**: Total functions executed
- **Session Established**: Boolean flag
- **Audio Packets**: Sent and received counts
- **Connection Quality**: Good/Fair/Poor
- **Error Message**: If applicable

## Viewing Sessions

### Dashboard (`/AvatarSessions/Dashboard`)
- **Statistics Cards**: Total sessions, avg duration, success rate, today's sessions
- **Filters**: Date range, user identifier
- **Table**: Session time, user, duration, outcome, functions, messages, connection quality
- **Actions**: View button for each session

### Details Page (`/AvatarSessions/Details/{sessionId}`)
- **Basic Information**: Session ID, user, browser, times, duration
- **Metrics**: Outcome, status, session established, message/function counts, connection quality
- **Audio Stats**: Packets sent/received
- **Functions Called**: Badge list of all functions used
- **Conversation Summary**: Full conversation log (scrollable)
- **Errors**: Error details if applicable

## Configuration

Add to `appsettings.json`:

```json
{
  "AvatarSessionTableName": "AvatarSessions",
  "StorageUri": "https://youraccount.table.core.windows.net/",
  "StorageAccountName": "youraccount",
  "StorageAccountKey": "your-key"
}
```

The `AvatarSessions` table will be created automatically on first run.

## Troubleshooting

### Avatar Not Connecting
1. Check browser console for errors
2. Verify `/api/avatar/config` returns correct WebSocket URL
3. Ensure WebSocket endpoint `/ws/avatar` is accessible
4. Check Azure Voice Live credentials in configuration

### Sessions Not Tracking
1. Verify `AvatarSessionTableName` is configured
2. Check Azure Table Storage credentials
3. Review application logs for tracking errors
4. Ensure services are registered in Program.cs:
   ```csharp
   builder.Services.AddScoped<IAvatarSessionTableService, AvatarSessionTableService>();
   builder.Services.AddSingleton<IAvatarSessionTrackingService, AvatarSessionTrackingService>();
   ```

### Conversation Summary Fragmented
- This was fixed in the latest version
- Ensure JavaScript accumulates AI response deltas before sending to summary
- Check for `response.audio_transcript.done` event handler

## Security Notes

- User identifiers are browser-based (not authenticated)
- Sessions tracked by IP/browser fingerprint
- No sensitive data stored in session records
- Web portal requires authentication to view sessions
- Consider adding user authentication for production use

## Future Enhancements

- [ ] Add user authentication for avatar sessions
- [ ] Implement session recording (audio only)
- [ ] Add real-time session monitoring
- [ ] Export session data to CSV
- [ ] Add session replay functionality
- [ ] Implement rate limiting per user
- [ ] Add session analytics (popular times, common queries)

---

For more information, see the main [README.md](README.md) and [CLAUDE.md](CLAUDE.md)
