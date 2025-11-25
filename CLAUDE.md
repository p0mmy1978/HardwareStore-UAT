# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Hardware Store Voice AI Assistant - An intelligent voice assistant for hardware stores built with .NET 8.0. Features **dual-channel voice interaction** (PSTN phone calls via Azure Communication Services + web-based Avatar interface), providing natural conversation for product inquiries, store hours, and customer service. Includes comprehensive CDR (Call Detail Records) portals for monitoring both phone calls and web sessions.

**Tech Stack:** .NET 8.0, Azure Communication Services, Azure AI Voice Live (OpenAI GPT-4), Azure Table Storage, Azure Blob Storage, WebSockets, ASP.NET Core Razor Pages, Bootstrap 5

**Key Features**: Multi-channel voice (phone + web avatar), real-time AI conversation, automatic call recording, dual CDR systems, web-based log viewer, synonym-based product search, holiday detection

## Build & Development Commands

### Build and Run
```bash
# Restore dependencies
dotnet restore

# Build the project
dotnet build

# Run the application
dotnet run

# Publish for production
dotnet publish -c Release -o ./publish
```

### Configuration Setup
The application requires configuration via `appsettings.json` (for local development) or environment variables (for production). To set up:

```bash
# Copy the example configuration
cp appsettings.example.json appsettings.json

# Edit appsettings.json with your Azure credentials
# Note: appsettings.json is in .gitignore and should never be committed
```

Alternatively, use .NET User Secrets:
```bash
dotnet user-secrets init
dotnet user-secrets set "AcsConnectionString" "your-value"
# ... set other required values
```

### Testing with ngrok (Local Development)
For local testing with Azure Communication Services:
```bash
# Start the application
dotnet run

# In another terminal, expose the local endpoint
ngrok http 5001

# Update appsettings.json with the ngrok URL:
# "AppBaseUrl": "https://your-ngrok-url.ngrok.io"
```

### Azure Deployment
```bash
# Deploy to Azure App Service
dotnet publish -c Release -o ./publish
cd publish
zip -r ../deploy.zip .
cd ..
az webapp deployment source config-zip --name <app-name> --resource-group <rg-name> --src deploy.zip

# Check logs
az webapp log tail --name <app-name> --resource-group <rg-name>
```

## Architecture Overview

### Call Flow Architecture
```
Incoming Phone Call
    ↓
Azure Communication Services (ACS) - Answers call, sets up media streaming
    ↓
Event Grid - Triggers /api/incomingCall webhook
    ↓
Program.cs - Accepts call with WebSocket media streaming
    ↓
WebSocket Connection (/ws) - Bidirectional audio stream
    ↓
AcsMediaStreamingHandler - Routes audio and manages streaming
    ↓                        ↓ (initializes)
    ↓                   CdrTrackingService - Starts CDR recording
    ↓
HardwareStoreVoiceService - Orchestrates entire voice session
    ↓ (connects to)
VoiceSessionManager - Azure Voice Live WebSocket connection
    ↓ (processes via)
MessageProcessor - Handles AI responses (audio, function calls)
    ↓ (tracks)          ↓ (executes functions through)
    ↓              FunctionCallProcessor - Routes to domain services
CdrTrackingService         ↓
    ↓              [InventoryLookupService] or [StoreHoursService]
    ↓                      ↓
    ↓              Azure Table Storage - Product/hours data
    ↓
    ↓ (on call end)
CdrTableService → Azure Table Storage (CallDetailRecords table)
```

**CDR Integration Points:**
- Call start: `CdrTrackingService.StartCall()` captures caller ID and timestamp
- During call: Tracks messages, function calls, and session status
- Call end: `CdrTrackingService.EndCallAsync()` saves complete record to Azure Table Storage

### Avatar Session Flow Architecture
```
Web Browser (User visits /Avatar)
    ↓
Avatar Index.cshtml - JavaScript-based Avatar UI
    ↓ (on "Start Session" click)
    ├──> Fetch /api/avatar/config - Get WebSocket URL
    ├──> Fetch /api/avatar/session-config - Get AI session config
    └──> Connect to /ws/avatar (WebSocket)
              ↓
    AvatarProxyService (Program.cs) - WebSocket proxy
        ↓ (relays to)
    Azure Voice Live WebSocket API
        ↓ (processes via)
    VoiceSessionManager - Handles AI session messages
        ↓ (executes functions through)
    FunctionCallProcessor - Routes to domain services
        ↓
    [InventoryLookupService] or [StoreHoursService]
        ↓
    Azure Table Storage - Product/hours data

**JavaScript Client-Side Tracking:**
- Session start: Calls POST /api/avatar/session/start with sessionId, userIdentifier, browserInfo
- Function calls: POST /api/avatar/session/track-function with functionName
- Messages: POST /api/avatar/session/track-message (accumulates transcripts)
- Session end: POST /api/avatar/session/end with outcome
    ↓
**Server-Side Avatar CDR Services:**
- AvatarSessionTrackingService - Tracks session in-memory during active session
- AvatarSessionTableService - Saves complete session to Azure Table Storage (AvatarSessions table)
```

**Avatar CDR Integration Points:**
- Session start: JavaScript calls `/api/avatar/session/start` → `AvatarSessionTrackingService.StartSession()`
- During session: Tracks messages (accumulated transcripts), function calls, audio packets
- Session end: JavaScript calls `/api/avatar/session/end` → `AvatarSessionTrackingService.EndSessionAsync()` → saves to Azure Table Storage

### Service Layer Architecture

**Core Orchestration Services:**
- `HardwareStoreVoiceService` - Main orchestrator that coordinates all voice session components
- `AcsMediaStreamingHandler` - Handles WebSocket connections from ACS for audio streaming
- `VoiceSessionManager` - Manages connection to Azure Voice Live WebSocket API
- `AudioStreamProcessor` - Processes incoming audio from caller and prepares for AI
- `MessageProcessor` - Processes AI messages (text, audio deltas, function calls)
- `CallFlowManager` - Manages call lifecycle (active, ending, cleanup)

**Domain Services:**
- `InventoryLookupService` - Orchestrates inventory searches using cache/table/search services
- `StoreHoursService` - Handles store hours, holidays, open/closed status
- `FunctionCallProcessor` - Routes AI function calls to appropriate domain services

**Data Access Layer:**
- `InventoryTableService` - Azure Table Storage operations for inventory
- `InventoryCacheService` - In-memory caching with 5-minute TTL
- `ProductSearchService` - Synonym matching and relevance scoring for product searches
- `StoreHoursTableService` - Azure Table Storage operations for store hours
- `HolidayService` - Detects holidays and special hours

**CDR & Analytics Services:**
- `CdrTrackingService` - Real-time PSTN call tracking (messages, functions, duration)
- `CdrTableService` - Azure Table Storage CRUD operations for phone call detail records
  - Query by date range, phone number, or all records
  - Automatic table creation on startup
- `AvatarSessionTrackingService` - Real-time Avatar session tracking (messages, functions, duration, audio packets)
- `AvatarSessionTableService` - Azure Table Storage CRUD operations for Avatar session records
  - Query by date range, user identifier, or all sessions
  - Tracks browser info, connection quality, conversation summaries
  - Automatic table creation on startup

**Authentication & Web Portal:**
- `UserAuthenticationService` - Cookie-based authentication with SHA256 password hashing
  - Validates credentials against Azure Table Storage or configuration
  - Manages user accounts and sessions
  - Initializes default admin user on startup

**Log Viewer Services:**
- `LogViewerService` - Web-based log file viewing and analysis
  - Reads log files from ./logs/ directory with security validation
  - Parses Serilog format: `YYYY-MM-DD HH:mm:ss.fff +TZ [LEVEL] message`
  - Filters by log level (INF, WRN, ERR, DBG)
  - Full-text search across log messages
  - Reverse chronological order (newest first)
  - Download functionality with file streaming
  - Path traversal attack prevention

**Call Recording Services:**
- `CallRecordingService` - Manages call recording lifecycle
  - StartRecordingAsync: Initiates recording when call connects
  - StopRecordingAsync: Finds and returns recording URL (filters for .wav files, skips metadata)
  - GetRecordingAsync: Downloads recording from blob storage
  - GenerateSasUrl: Creates secure, time-limited SAS URLs for direct blob access
  - Integrates with Azure Communication Services recording API
  - Stores recordings in external Azure Blob Storage container

**Configuration:**
- `SessionConfigBuilder` - Builds Azure Voice Live session configuration with:
  - Time-aware greetings/farewells
  - Detailed AI instructions for hardware store assistance
  - Function/tool definitions
  - Voice settings (en-US-EmmaNeural, semantic VAD)

### Key Design Patterns

1. **Session Initialization with Audio Buffering** (HardwareStoreVoiceService:78-141)
   - AI session initializes asynchronously while call audio arrives
   - Audio packets buffered (max 100) until session ready
   - Prevents audio loss during connection setup

2. **Three-Layer Caching Strategy** (InventoryLookupService)
   - L1: In-memory cache (5-minute TTL)
   - L2: Azure Table Storage direct lookup
   - L3: Full table scan with synonym matching

3. **Synonym-Based Search** (ProductSearchService)
   - Expands search terms with synonyms (e.g., "nails" → ["nail", "brad", "tack", "finish"])
   - Relevance scoring based on name/description/brand/category matches
   - Returns ranked results with in-stock items prioritized

4. **Time-Aware Configuration** (SessionConfigBuilder, TimeOfDayHelper)
   - Greetings/farewells adapt based on time of day
   - "Good morning" (5AM-11:59AM), "Good afternoon" (12PM-4:59PM), "Good evening" (5PM-11:59PM), "Hello" (12AM-4:59AM)

5. **Azure Voice Live Integration**
   - Session update with comprehensive instructions and tools
   - Handles function calls (search_inventory, check_store_hours, etc.)
   - Processes audio deltas for real-time voice streaming back to caller

6. **CDR Tracking with Minimal Overhead** (CdrTrackingService)
   - Tracks call metrics in-memory during active calls
   - Single database write on call completion
   - Optional dependency - voice calls work without CDR enabled

7. **Call Recording with SAS URL Generation** (CallRecordingService)
   - Automatic recording start on call connect
   - External blob storage (user's container)
   - Smart .wav file detection (skips metadata.json)
   - SAS URL generation for secure, time-limited access (1-hour expiry)
   - Direct browser-to-blob streaming (no server bandwidth usage)
   - Admin endpoint for fixing incorrect recording URLs

8. **Web-Based Log Viewing** (LogViewerService)
   - File-based log access from ./logs/ directory
   - Regex parsing of Serilog format with full timestamp
   - Real-time filtering and search without page reload
   - Configurable line limits (100/500/1000/5000 entries)
   - Color-coded terminal-style display (dark theme)
   - Secure file access with path validation

### Web Portal Architecture

The application includes a web-based CDR portal for viewing and analyzing call records.

**Authentication Flow:**
```
User → /Login → UserAuthenticationService
                      ↓ (validates)
               Azure Table Storage (UserAccounts)
                      ↓ (on success)
               Cookie Authentication (8-hour session)
                      ↓
               Redirect to /CDR/Dashboard
```

**Razor Pages:**
- `/Login` - Authentication page with username/password
- `/CDR/Dashboard` - Main CDR view with statistics, filters, and call list
  - Statistics cards: Total calls, average duration, success rate, today's calls
  - Filters: Date range, phone number search
  - Call list: Sortable table with call details
- `/CDR/Details/{id}` - Individual call detail view
  - Complete call information (times, duration, outcome)
  - Functions called during the call
  - Conversation summary (first 2000 chars)
  - Call recording player (if available)
  - Download recording button
  - Error details (if applicable)
- `/Logs` - Application log viewer
  - Log file list with dates and sizes
  - Real-time log viewing with filtering
  - Log level filter (All/INFO/WARNING/ERROR/DEBUG)
  - Text search functionality
  - Configurable display limit (100-5000 lines)
  - Download log file button
  - Dark theme terminal-style display

**Recording API Endpoints:**
- `GET /api/recordings/{callId}` - Generates SAS URL and redirects to recording
  - Retrieves CDR to get recording URL
  - Creates 1-hour SAS token for blob access
  - Redirects browser to SAS URL for direct blob streaming
- `POST /api/admin/fix-recording-url/{callId}` - Admin endpoint to fix incorrect URLs
  - Parses existing recording URL to find blob folder
  - Searches for .wav files (skips metadata.json)
  - Updates CDR with correct .wav file URL
  - Requires authentication

**Log Viewer Endpoints:**
- `GET /Logs?selectedFile={fileName}&levelFilter={level}&searchText={text}&maxLines={count}` - View logs
  - Lists all available log files from ./logs/ directory
  - Displays selected log file with filters applied
  - Returns most recent entries first (reverse chronological)
- `GET /Logs?handler=Download&fileName={fileName}` - Download log file
  - Streams log file directly to browser
  - Sets Content-Type: text/plain
  - Includes proper file name in response

**Web Portal Features:**
- Cookie-based authentication with automatic 8-hour expiration
- Antiforgery token protection on all forms
- Bootstrap 5 responsive UI
- Real-time statistics calculated from CDR data
- Server-side filtering and pagination

**Access the Web Portal:**
1. Navigate to `https://your-app-url/Login`
2. Default credentials: username `admin`, password from `WebAuth:DefaultAdminPassword` config
3. After login, redirected to CDR Dashboard

**Security Notes:**
- Passwords hashed with SHA256 before storage
- HttpOnly cookies prevent XSS attacks
- SameSite cookie policy prevents CSRF
- Change default credentials immediately in production

## Critical Configuration Requirements

All configuration values can be set via `appsettings.json` OR environment variables (env vars take precedence):

**Required Azure Services:**
- `AcsConnectionString` - Azure Communication Services connection string
- `AzureVoiceLiveApiKey` - Azure OpenAI API key for Voice Live
- `AzureVoiceLiveEndpoint` - WebSocket endpoint (format: `https://yourservice.openai.azure.com`)
- `VoiceLiveModel` - Deployment name (e.g., `gpt-4o-realtime-preview`)
- `StorageUri` - Azure Table Storage URI
- `StorageAccountName` - Storage account name
- `StorageAccountKey` - Storage account key
- `InventoryTableName` - Table name for products (default: "Inventory")
- `StoreHoursTableName` - Table name for hours (default: "StoreHours")

**Store Information:**
- `StoreName` - Your hardware store name (used in greetings)
- `StorePhone` - Store phone number
- `StoreAddress` - Store physical address
- `AppBaseUrl` - Public URL for webhooks (e.g., ngrok URL for local, App Service URL for production)

**CDR & Web Portal Configuration:**
- `CdrTableName` - Table name for phone call detail records (default: "CallDetailRecords")
- `AvatarSessionTableName` - Table name for avatar session records (default: "AvatarSessions")
- `UserAccountsTableName` - Table name for user authentication (default: "UserAccounts")
- `WebAuth:Username` - Admin username for web portal (default: "admin")
- `WebAuth:Password` - Admin password for web portal (CHANGE IN PRODUCTION!)
- `WebAuth:DefaultAdminPassword` - Fallback admin password (default: "admin123")

**Call Recording Configuration:**
- `RecordingsContainerName` - Blob container name for recordings (default: "call-recordings")
- Storage account credentials (StorageAccountName, StorageAccountKey) used for both Table and Blob storage
- Recording callback URL: `{AppBaseUrl}/api/recordingCallback`

**Configuration Validation:**
- Program.cs validates all required config on startup
- Application will throw InvalidOperationException if any required values missing
- Diagnostics run automatically on startup to verify Azure Storage connectivity
- Default admin user created automatically if not exists

## Data Models

### Inventory Schema (Azure Table Storage)
```csharp
PartitionKey: "Product"
RowKey: SKU (unique product identifier)
Fields:
  - Name: Product name (indexed for search)
  - Brand: Brand/manufacturer
  - Category: Product category
  - Description: Detailed description
  - Price: Decimal price
  - SalePrice: Optional sale price
  - Quantity: Stock quantity
  - Aisle: Aisle location
  - Bay: Bay location
  - Synonyms: Comma-separated search terms
```

### Store Hours Schema (Azure Table Storage)
```csharp
PartitionKey: "Hours"
RowKey: DayOfWeek (Monday-Sunday)
Fields:
  - DayOfWeek: Day name
  - OpenTime: "HH:mm" format (24-hour)
  - CloseTime: "HH:mm" format (24-hour)
  - IsClosed: Boolean
  - IsHoliday: Boolean (optional)
  - HolidayName: String (optional)
```

### Call Detail Record Schema (Azure Table Storage)
```csharp
PartitionKey: "CDR"
RowKey: CallId (GUID)
Fields:
  - CallId: Unique call identifier
  - CallerPhoneNumber: Phone number of caller
  - CallStartTime: UTC timestamp when call started
  - CallEndTime: UTC timestamp when call ended (nullable)
  - DurationSeconds: Total call duration in seconds
  - CallOutcome: "Completed", "CompletedNormally", "Failed", "FailedToEstablish", "Error"
  - CallStatus: "Active", "Ended", "Error"
  - FunctionsCalled: JSON array of function names called during call
  - ConversationSummary: First 2000 chars of conversation
  - MessageCount: Total AI messages processed
  - FunctionCallCount: Total AI functions executed
  - SessionEstablished: Boolean - whether AI session connected
  - ErrorMessage: Error details (if applicable)
  - RecordingId: Recording ID from ACS (nullable)
  - RecordingUrl: Blob storage URL to .wav file (nullable)
  - RecordingAvailable: Boolean - whether recording can be played
  - RecordingErrorMessage: Error message if recording failed (nullable)
```

**CDR Data Collection:**
- Automatically created when call connects
- Tracks in real-time: messages, function calls, session status
- Single write to Azure Table on call completion
- Queryable by: date range, phone number, call ID

### User Account Schema (Azure Table Storage)
```csharp
PartitionKey: "User"
RowKey: Username
Fields:
  - Username: Login username
  - PasswordHash: SHA256 hash of password
  - Role: "Admin" or "User"
  - IsActive: Boolean
  - CreatedAt: UTC timestamp
  - LastLoginAt: UTC timestamp of last successful login (nullable)
```

### Avatar Session Record Schema (Azure Table Storage)
```csharp
PartitionKey: "AvatarSession"
RowKey: SessionId (unique session identifier, format: "avatar-{timestamp}-{random}")
Fields:
  - SessionId: Unique session identifier
  - UserIdentifier: User ID from browser (stored in sessionStorage)
  - BrowserInfo: User-Agent string (up to 200 chars)
  - SessionStartTime: UTC timestamp when session started
  - SessionEndTime: UTC timestamp when session ended (nullable)
  - DurationSeconds: Total session duration in seconds
  - SessionOutcome: "Completed", "Disconnected", "Error"
  - SessionStatus: "Active", "Ended", "Error"
  - FunctionsCalled: JSON array of function names called during session
  - ConversationSummary: Accumulated conversation (first 2000 chars)
  - MessageCount: Total AI messages processed
  - FunctionCallCount: Total AI functions executed
  - SessionEstablished: Boolean - whether AI session connected
  - ErrorMessage: Error details (if applicable)
  - AudioPacketsSent: Count of audio packets sent to AI
  - AudioPacketsReceived: Count of audio packets received from AI
  - ConnectionQuality: "Good", "Fair", "Poor" (based on connection stability)
```

**Avatar Session Data Collection:**
- Automatically tracked when user clicks "Start Session" in web interface
- Tracks in real-time: messages (accumulated transcripts), function calls, audio packets
- Client-side JavaScript calls REST APIs to track session lifecycle
- Single write to Azure Table on session end
- Queryable by: date range, user identifier, session ID

## WebSocket Integration Details

### Azure Communication Services (ACS) Media Streaming
- **Endpoint:** `/ws?callerId={callerId}`
- **Format:** JSON packets with audio data
- **Audio Format:** PCM 24kHz mono (from ACS), converted to 16kHz for Azure Voice Live
- **Packet Types:** `AudioMetadata`, `AudioData`, `StreamingStarted`, `StreamingStopped`

### Azure Voice Live WebSocket
- **Endpoint:** `wss://{endpoint}/voice-agent/realtime?api-version=2025-05-01-preview&model={model}&api-key={key}`
- **Message Types:**
  - Send: `session.update`, `input_audio_buffer.append`, `response.create`, `conversation.item.create`
  - Receive: `response.audio.delta`, `response.function_call_arguments.delta`, `response.function_call_arguments.done`
- **Audio Format:** PCM 16kHz (base64 encoded in JSON)

## Function Calling (AI Tools)

The AI assistant has access to these functions (defined in SessionConfigBuilder:195-355):

1. **search_inventory** - Search products by name/description
2. **check_store_hours** - Get hours (today/tomorrow/closing_time/current_status)
3. **get_store_info** - Store name, address, phone
4. **check_product_availability** - Detailed availability for specific product
5. **get_product_location** - Aisle/bay location for product
6. **get_categories** - List product categories
7. **end_call** - Gracefully end the conversation

Function calls flow: AI → MessageProcessor → FunctionCallProcessor → Domain Service → Azure Table Storage

## Common Debugging Scenarios

### Call Not Answered
1. Check Event Grid subscription pointing to correct `{AppBaseUrl}/api/incomingCall`
2. Verify ACS connection string valid
3. Check logs: `az webapp log tail` or local `./logs/`

### No Audio Response
1. Verify WebSocket enabled in App Service: `az webapp config set --web-sockets-enabled true`
2. Check Azure Voice Live endpoint/key/model correct
3. Look for "session ready" log message in HardwareStoreVoiceService:116

### Product Search Not Working
1. Verify InventoryTableName matches actual table
2. Check StorageUri/AccountName/AccountKey correct
3. Ensure products have PartitionKey="Product"
4. Review ProductSearchService for synonym matches

### Configuration Issues
- Run: `dotnet run` and watch for validation errors
- Check: StorageDiagnostic logs for Azure Table connectivity
- Verify: appsettings.json copied from appsettings.example.json

### Web Portal Login Issues
**Problem**: Cannot log in to CDR portal

**Solutions**:
1. Check default credentials in `appsettings.json` under `WebAuth` section
2. Verify UserAccountsTableName table exists and has admin user
3. Check application logs for authentication errors
4. Clear browser cookies and try again
5. Verify antiforgery token cookie is being set (check browser dev tools)

### CDR Records Not Appearing
**Problem**: Call records not showing in dashboard

**Solutions**:
1. Verify CdrTableName configuration matches actual table name
2. Check that CdrTrackingService is registered in DI (Program.cs)
3. Ensure calls are completing successfully (check voice call logs)
4. Verify Azure Table Storage connectivity
5. Check application logs for CDR save errors

### Web Portal Not Loading
**Problem**: 404 errors when accessing /Login or /CDR/Dashboard

**Solutions**:
1. Verify Razor Pages are registered: `builder.Services.AddRazorPages()` in Program.cs
2. Check that `app.MapRazorPages()` is called before `app.RunAsync()`
3. Ensure Pages/ folder exists with .cshtml and .cshtml.cs files
4. Rebuild the application: `dotnet clean && dotnet build`

### Call Recording Not Working
**Problem**: Recordings not appearing or playing in CDR portal

**Solutions**:
1. Check RecordingsContainerName configuration matches actual blob container
2. Verify storage account credentials have blob access permissions
3. Check ACS recording callback URL is set: `{AppBaseUrl}/api/recordingCallback`
4. Review logs for "Recording started successfully" and "Found .wav file" messages
5. Verify blob container exists in Azure Portal → Storage Account → Containers

### Recording Downloads Metadata Instead of Audio
**Problem**: Download button gets metadata.json instead of .wav file

**Solutions**:
1. This indicates wrong RecordingUrl in CDR (fixed in recent update)
2. Use admin endpoint to fix: `POST /api/admin/fix-recording-url/{callId}` (requires auth)
3. Check StopRecordingAsync logs - should show "Skipping metadata file"
4. Verify .wav files exist in blob storage alongside metadata.json
5. For bulk fix, iterate through CDRs and call fix endpoint for each

### Recording SAS URL Expired
**Problem**: Recording was working but now shows access denied

**Solutions**:
1. SAS URLs expire after 1 hour - refresh the page to get new URL
2. Check system clock sync (clock skew can cause premature expiry)
3. Verify StorageAccountKey hasn't been rotated (update config if changed)
4. Check blob still exists (not deleted by lifecycle policy)

### Log Viewer Shows Zero Entries
**Problem**: Log viewer displays "Showing 0 entries" despite log file existing

**Solutions**:
1. Check Serilog log format matches regex: `YYYY-MM-DD HH:mm:ss.fff +TZ [LEVEL] message`
2. Verify regex pattern in LogViewerService.cs line 137
3. Check logs directory exists and is readable: `./logs/`
4. Test regex with sample log line: `2025-11-19 21:02:37.730 +11:00 [INF] message`
5. Restart application after fixing regex pattern
6. Check file permissions: logs should be readable by application user

## Logging Strategy

- **Framework:** Serilog with file and console output
- **Log Location:** `./logs/hardware-store-log-{date}.txt`
- **Rotation:** Daily, max 10MB per file, retain 10 files
- **Key Emojis:** 🔗 (connection), ✅ (success), ❌ (error), 🔧 (processing), 🎤 (audio), 📤/📥 (messages)

## Important Implementation Notes

1. **Never commit appsettings.json** - It contains secrets and is in .gitignore
2. **WebSocket buffering** - Audio buffered during session init to prevent packet loss
3. **Cache invalidation** - InventoryCacheService uses 5-minute sliding expiration
4. **Call ending** - Must call `end_call` function after farewell, managed by CallFlowManager
5. **Audio format conversion** - ACS uses 24kHz, Azure Voice Live uses 16kHz (AudioStreamProcessor handles conversion)
6. **Session configuration** - Built with time-aware greetings via TimeOfDayHelper
7. **Startup diagnostics** - StorageDiagnostic runs automatically and populates sample data from `Data/SampleInventory.json`
8. **CDR tracking is optional** - Voice calls work even if CdrTrackingService not registered (uses null-conditional operators)
9. **Change default web portal password** - Update `WebAuth:Password` in appsettings.json for production
10. **Antiforgery tokens required** - All POST forms must include `@Html.AntiForgeryToken()` directive
11. **CDR tables auto-create** - CallDetailRecords and UserAccounts tables created automatically on first run
12. **Password hashing** - Uses SHA256 (consider bcrypt/Argon2 for production)
13. **Recording URL detection** - StopRecordingAsync filters for .wav files and skips metadata.json
14. **SAS URL security** - Recording SAS tokens expire after 1 hour (configurable in GenerateSasUrl)
15. **Recording is external storage** - Recordings stored in your blob container (not ACS managed storage)
16. **Admin endpoint requires auth** - /api/admin/fix-recording-url requires cookie authentication
17. **Recording delay** - 5-second delay in StopRecordingAsync to ensure blob is written before lookup
18. **Log viewer security** - Path traversal protection prevents accessing files outside ./logs/ directory
19. **Log parsing format** - Regex must match exact Serilog format including timezone: `YYYY-MM-DD HH:mm:ss.fff +TZ [LEVEL]`
20. **Log viewer reverse order** - Displays newest entries first for easier troubleshooting

## File Structure Highlights

```
/
├── Program.cs                          - DI setup, webhooks, WebSocket routing, auth/Razor Pages config
├── HardwareStoreVoiceService.cs        - Main voice session orchestrator (CDR integration)
├── AcsMediaStreamingHandler.cs         - ACS WebSocket handler, creates HardwareStoreVoiceService
├── Services/
│   ├── VoiceSessionManager.cs          - Azure Voice Live WebSocket client
│   ├── AudioStreamProcessor.cs         - Audio format conversion (24kHz→16kHz)
│   ├── FunctionCallProcessor.cs        - Routes AI function calls
│   ├── CallManagementService.cs        - ACS call control (hangup)
│   ├── Voice/
│   │   ├── SessionConfigBuilder.cs     - Builds AI session config with tools/instructions
│   │   ├── MessageProcessor.cs         - Handles AI messages (audio/functions), CDR tracking
│   │   └── CallFlowManager.cs          - Call lifecycle management
│   ├── Inventory/
│   │   ├── InventoryLookupService.cs   - Orchestrates inventory operations
│   │   ├── InventoryCacheService.cs    - In-memory caching
│   │   ├── InventoryTableService.cs    - Azure Table operations
│   │   └── ProductSearchService.cs     - Synonym matching & scoring
│   ├── StoreHoursServices/
│   │   ├── StoreHoursService.cs        - Orchestrates store hours
│   │   ├── StoreHoursTableService.cs   - Azure Table operations
│   │   └── HolidayService.cs           - Holiday detection
│   ├── CDR/
│   │   ├── CdrTrackingService.cs       - Real-time phone call tracking (in-memory)
│   │   └── CdrTableService.cs          - Azure Table CRUD for phone call records
│   ├── Avatar/
│   │   ├── AvatarSessionTrackingService.cs - Real-time avatar session tracking (in-memory)
│   │   └── AvatarSessionTableService.cs    - Azure Table CRUD for avatar session records
│   ├── Recording/
│   │   └── CallRecordingService.cs     - Call recording lifecycle & SAS URL generation
│   ├── Logs/
│   │   └── LogViewerService.cs         - Log file reading, parsing, filtering & download
│   └── Auth/
│       └── AuthenticationService.cs    - User authentication with SHA256 hashing
├── Endpoints/
│   ├── AvatarEndpoints.cs              - Avatar API endpoints (config, session tracking)
│   └── RecordingEndpoints.cs           - Recording endpoints
├── Models/
│   ├── InventoryModels.cs              - Inventory data models
│   ├── CallDetailRecord.cs             - Phone call CDR entity and model
│   ├── AvatarSessionRecord.cs          - Avatar session CDR entity and model
│   └── UserAccount.cs                  - User authentication entity and model
├── Pages/
│   ├── _ViewImports.cshtml             - Razor Pages global imports
│   ├── Login.cshtml(.cs)               - Authentication page
│   ├── Logs/
│   │   └── Index.cshtml(.cs)           - Log viewer with filter/search/download
│   ├── CDR/
│   │   ├── Dashboard.cshtml(.cs)       - Phone call CDR list with statistics and filters
│   │   ├── Details.cshtml(.cs)         - Individual phone call detail view
│   │   └── BotConfig.cshtml(.cs)       - Bot configuration page
│   ├── AvatarSessions/
│   │   ├── Dashboard.cshtml(.cs)       - Avatar session CDR list with statistics and filters
│   │   └── Details.cshtml(.cs)         - Individual avatar session detail view
│   └── Avatar/
│       └── Index.cshtml(.cs)           - Avatar web interface (JavaScript-based UI)
├── Helpers/
│   ├── TimeOfDayHelper.cs              - Time-based greetings/farewells
│   └── InputValidationHelper.cs        - Configuration validation
├── Diagnostics/StorageDiagnostic.cs    - Startup diagnostics & sample data population
└── Data/SampleInventory.json           - Sample products for testing
```

**Key Additions for CDR System:**
- `Services/CDR/` - Phone call tracking and storage services
- `Services/Avatar/` - Avatar session tracking and storage services
- `Services/Recording/` - Call recording with SAS URL generation
- `Services/Auth/` - Web portal authentication
- `Pages/CDR/` - Razor Pages for phone call CDR UI
- `Pages/AvatarSessions/` - Razor Pages for avatar session CDR UI
- `Pages/Avatar/` - Avatar web interface (client-side voice interaction)
- `Endpoints/AvatarEndpoints.cs` - Avatar API endpoints
- `Models/CallDetailRecord.cs` - Phone call CDR data model (includes recording metadata)
- `Models/AvatarSessionRecord.cs` - Avatar session CDR data model
- `Models/UserAccount.cs` - User authentication model

**Avatar System Highlights:**
- `Pages/Avatar/Index.cshtml` - JavaScript-based web interface with WebSocket audio streaming
- `AvatarSessionTrackingService` - Tracks sessions in-memory, accumulates conversation transcripts
- `AvatarEndpoints.cs` - REST APIs for session tracking (start/track-function/track-message/end)
- Client-side tracking: Accumulates AI response deltas before sending to summary (prevents fragmentation)
- Welcome message: "Bob's Hardware Store - Press Start Session to speak with Bob"

**Recording System Highlights:**
- `CallRecordingService` - Start/stop recording, .wav file detection, SAS URL generation
- `Program.cs` - Admin endpoint for fixing incorrect recording URLs
- `Program.cs` - Recording endpoint with SAS redirect
- `Pages/CDR/Details.cshtml` - Audio player and download button

**Log Viewer System Highlights:**
- `LogViewerService` - File reading, Serilog parsing, filtering, search, download
- `Pages/Logs/Index.cshtml` - Dark theme terminal-style log viewer UI
- Regex pattern: `^(\d{4}-\d{2}-\d{2})\s+(\d{2}:\d{2}:\d{2}\.\d{3})\s+[+-]\d{2}:\d{2}\s+\[(\w{3})\]\s+(.+)$`
- Navigation integrated in all CDR portal pages
