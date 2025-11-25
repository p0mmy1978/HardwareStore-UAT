# Hardware Store Voice AI Assistant

> A comprehensive, production-ready AI voice assistant for hardware stores featuring both PSTN phone support and web-based avatar interactions. Built with .NET 8.0, Azure Communication Services, and Azure AI Voice Live API.

## 🎯 Project Overview

This intelligent voice assistant handles customer interactions through multiple channels - traditional phone calls and modern web-based avatar interface - providing product information, store hours, inventory inquiries, and customer service with natural conversation capabilities.

**Perfect for**: Retail businesses, customer service automation, AI voice interaction demonstrations, Azure services integration showcases.

## ✨ Key Features

### 🎤 Multi-Channel Voice Interaction
- **PSTN Phone Support**: Handle incoming calls via Azure Communication Services
- **Web Avatar Interface**: Browser-based video avatar for customer self-service
- **Unified AI Backend**: Same intelligent assistant across all channels

### 🤖 Intelligent Conversation
- **Natural Language Processing**: Powered by Azure OpenAI GPT-4 Voice Live API
- **Context-Aware Responses**: Time-of-day greetings and contextual assistance
- **Function Calling**: Real-time inventory lookup, store hours, product location
- **Multi-Turn Conversations**: Maintains context throughout interaction

### 📊 Analytics & Monitoring
- **Dual CDR Systems**: Separate tracking for phone calls and avatar sessions
- **Real-Time Statistics**: Total sessions, success rate, average duration, today's activity
- **Detailed Session Records**: Full conversation logs, function calls, timestamps
- **Web-Based Dashboard**: Filter, search, and analyze all interactions

### 🎥 Call Recording (Phone Only)
- **Automatic Recording**: All PSTN calls recorded automatically
- **Azure Blob Storage**: Secure external storage with SAS URL access
- **Web Portal Playback**: Stream and download recordings via CDR portal
- **Quality Audio**: High-fidelity WAV format recordings

### 🔍 Advanced Search & Caching
- **Synonym Support**: "nails" matches "brad", "tack", "finish nails"
- **Relevance Scoring**: Intelligent product matching and ranking
- **Multi-Layer Caching**: In-memory (5-min TTL) + Azure Table Storage
- **Fast Response Times**: Sub-second product lookups

### 🛠️ Developer-Friendly
- **Web-Based Log Viewer**: Search, filter, and download application logs
- **Real-Time Diagnostics**: Monitor WebSocket connections, function calls, errors
- **Comprehensive Documentation**: Inline code comments and external docs
- **Modular Architecture**: Clean separation of concerns, easy to extend

## 🏗️ Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                        Customer Channels                         │
├───────────────────────────┬─────────────────────────────────────┤
│   PSTN Phone Call         │     Web Browser (Avatar)            │
│   via ACS Phone Number    │     /Avatar Interface               │
└───────────────┬───────────┴──────────────┬──────────────────────┘
                │                          │
                ├──────────────────────────┤
                │  Azure Communication     │
                │  Services (ACS)          │
                │  - Call Control          │
                │  - Media Streaming       │
                └──────────┬───────────────┘
                           │
                           ▼
                ┌──────────────────────────┐
                │  WebSocket Audio Stream  │
                └──────────┬───────────────┘
                           │
                           ▼
        ┌──────────────────────────────────────────┐
        │   HardwareStoreVoiceService (Core)       │
        │   - Session Management                   │
        │   - Audio Processing (24kHz → 16kHz)     │
        │   - Function Call Routing                │
        └──────────┬───────────────────────────────┘
                   │
                   ▼
        ┌──────────────────────────────────────────┐
        │   Azure Voice Live API                   │
        │   (OpenAI GPT-4o Realtime)               │
        │   - Speech-to-Text                       │
        │   - Natural Language Understanding       │
        │   - Text-to-Speech                       │
        │   - Function Calling                     │
        └──────────┬───────────────────────────────┘
                   │
        ┌──────────┴────────────┬─────────────────┐
        │                       │                  │
        ▼                       ▼                  ▼
┌───────────────┐   ┌──────────────────┐   ┌─────────────────┐
│  Inventory    │   │  Store Hours     │   │  Store Info     │
│  Lookup       │   │  Service         │   │  Service        │
│  Service      │   │  - Current hours │   │  - Name/Address │
│  - Search     │   │  - Holiday check │   │  - Phone number │
│  - Cache      │   │  - Open/Closed   │   └─────────────────┘
│  - Synonyms   │   └──────────────────┘
└───────────────┘
        │
        ▼
┌──────────────────────────────────────────┐
│  Azure Table Storage                     │
│  - Inventory Table (Products)            │
│  - StoreHours Table (Operating Hours)    │
│  - CallDetailRecords (Phone CDRs)        │
│  - AvatarSessions (Web Session CDRs)     │
│  - UserAccounts (Portal Authentication)  │
└──────────────────────────────────────────┘
        │
        ▼
┌──────────────────────────────────────────┐
│  Azure Blob Storage                      │
│  - Call Recordings (.wav files)          │
└──────────────────────────────────────────┘
        │
        ▼
┌──────────────────────────────────────────┐
│  Web Portal (ASP.NET Core Razor Pages)   │
│  - Phone Call CDRs + Recording Playback  │
│  - Avatar Session CDRs + Conversation    │
│  - Bot Configuration                     │
│  - Application Log Viewer                │
│  - Cookie-Based Authentication           │
└──────────────────────────────────────────┘
```

## 📱 Screenshots & Demo

### Avatar Web Interface
- **Welcome Screen**: Clean UI with "Press Start Session to speak with Bob"
- **Active Session**: Live video avatar with real-time transcription
- **Session Metrics**: Connection status, microphone state, session duration

### CDR Dashboards
- **Phone Calls**: Call time, caller ID, duration, outcome, recording playback
- **Avatar Sessions**: Session time, user, browser info, connection quality, conversation log

### Analytics
- **Statistics Cards**: Total sessions, average duration, success rate, today's count
- **Detailed Views**: Function calls, message counts, error tracking, conversation summaries

## 🚀 Technology Stack

### Backend
- **.NET 8.0**: Modern C# with minimal APIs
- **ASP.NET Core**: Razor Pages for web portal
- **Azure Communication Services**: Phone call handling and media streaming
- **Azure AI Voice Live**: Real-time voice AI (OpenAI GPT-4o)
- **Azure Table Storage**: Inventory, hours, CDRs
- **Azure Blob Storage**: Call recordings
- **Serilog**: Structured logging

### Frontend
- **Razor Pages**: Server-side rendering
- **Bootstrap 5**: Responsive UI framework
- **Vanilla JavaScript**: WebSocket audio streaming
- **Font Awesome**: Icons

### DevOps & Tools
- **Azure App Service**: Production hosting
- **Event Grid**: Webhook-based call events
- **ngrok**: Local development tunneling
- **Azure CLI**: Deployment automation

## 📋 Prerequisites

- **.NET 8.0 SDK** or later
- **Azure Subscription** with the following services:
  - Azure Communication Services (with phone number)
  - Azure AI Services (Voice Live API)
  - Azure Table Storage
  - Azure Blob Storage
  - Azure Event Grid
- **Development Tools**:
  - Visual Studio 2022 / VS Code
  - ngrok (for local testing)
  - Git

## ⚙️ Configuration

### Required Settings

| Variable | Description | Example |
|----------|-------------|---------|
| `AcsConnectionString` | Azure Communication Services connection string | `endpoint=https://...` |
| `AzureVoiceLiveApiKey` | Azure Voice Live API key | `abc123...` |
| `AzureVoiceLiveEndpoint` | Azure Voice Live endpoint | `https://yourservice.openai.azure.com` |
| `VoiceLiveModel` | Deployment name | `gpt-4o-realtime-preview` |
| `StorageUri` | Table Storage URI | `https://account.table.core.windows.net/` |
| `StorageAccountName` | Storage account name | `mystorageaccount` |
| `StorageAccountKey` | Storage account key | `key123...` |
| `StoreName` | Your store name | `Bob's Hardware` |
| `StorePhone` | Store phone number | `(555) 123-4567` |
| `AppBaseUrl` | Public URL for webhooks | `https://yourdomain.com` |

### Optional Settings

| Variable | Description | Default |
|----------|-------------|---------|
| `InventoryTableName` | Inventory table name | `Inventory` |
| `StoreHoursTableName` | Store hours table | `StoreHours` |
| `CdrTableName` | Phone call CDRs | `CallDetailRecords` |
| `AvatarSessionTableName` | Avatar session CDRs | `AvatarSessions` |
| `RecordingsContainerName` | Blob container for recordings | `call-recordings` |
| `WebAuth:Username` | Portal admin username | `admin` |
| `WebAuth:Password` | Portal admin password | *(change in production!)* |

## 🎬 Quick Start

### 1. Clone & Configure

```bash
git clone https://github.com/yourusername/HardwareStore_VoiceAI.git
cd HardwareStore_VoiceAI

# Copy example config
cp appsettings.example.json appsettings.json

# Edit with your Azure credentials
code appsettings.json  # or nano/vim
```

### 2. Run Locally

```bash
dotnet restore
dotnet build
dotnet run
```

Application starts at `https://localhost:5001`

### 3. Expose for Testing (Optional)

```bash
# In another terminal
ngrok http 5001

# Update appsettings.json with ngrok URL
# Update Event Grid webhook to: https://your-ngrok-url.ngrok.io/api/incomingCall
```

### 4. Access Features

- **Avatar Interface**: `https://localhost:5001/Avatar`
- **CDR Portal**: `https://localhost:5001/Login` (default: admin/admin123)
- **Phone Calls**: Call your ACS phone number

## 📞 Usage Examples

### Phone Call Interactions

**Customer**: "Hi, do you have hammers?"
**AI**: "Good afternoon! Welcome to Bob's Hardware. Yes, we have several hammers in stock. We have a 16 oz Claw Hammer from Strike Force priced at $23.99, and we have 18 in stock. You can find them in aisle 1, bay A."

**Customer**: "What are your store hours?"
**AI**: "We're open Monday through Friday from 8 AM to 8 PM, Saturday from 9 AM to 6 PM, and Sunday from 10 AM to 5 PM."

### Avatar Web Interactions

1. Navigate to `/Avatar`
2. Click "Start Session"
3. Grant microphone permission
4. Speak naturally: "Where can I find paint brushes?"
5. AI responds with voice and displays transcript
6. End session automatically or click "End Session"

## 📊 Monitoring & Analytics

### CDR Portal Features

**Phone Call Dashboard** (`/CDR/Dashboard`):
- Total calls, avg duration, success rate, today's calls
- Filter by date range or phone number
- View call details, play/download recordings
- See conversation transcripts and function calls

**Avatar Session Dashboard** (`/AvatarSessions/Dashboard`):
- Total sessions, avg duration, success rate, today's sessions
- Filter by date range or user identifier
- View session details, conversation summaries
- Connection quality metrics, audio packet stats

**Application Logs** (`/Logs`):
- Real-time log viewing with search/filter
- Color-coded log levels (INFO/WARNING/ERROR)
- Download full log files
- Reverse chronological order (newest first)

## 🏢 Deployment to Azure

### Option 1: Azure CLI

```bash
# Create resources
az group create --name rg-hardware-voice --location eastus
az appservice plan create --name plan-hardware-voice --resource-group rg-hardware-voice --sku B1 --is-linux
az webapp create --name hardware-voice-bot --resource-group rg-hardware-voice --plan plan-hardware-voice --runtime "DOTNETCORE:8.0"

# Enable WebSocket
az webapp config set --name hardware-voice-bot --resource-group rg-hardware-voice --web-sockets-enabled true

# Configure settings
az webapp config appsettings set --name hardware-voice-bot --resource-group rg-hardware-voice --settings \
  AcsConnectionString="..." \
  AzureVoiceLiveApiKey="..." \
  # ... (add all required settings)

# Deploy
dotnet publish -c Release -o ./publish
cd publish && zip -r ../deploy.zip . && cd ..
az webapp deployment source config-zip --name hardware-voice-bot --resource-group rg-hardware-voice --src deploy.zip
```

### Option 2: Visual Studio

1. Right-click project → **Publish**
2. Select **Azure** → **Azure App Service (Linux)**
3. Configure App Service
4. Click **Publish**

## 🛠️ Project Structure

```
/HardwareStore_VoiceAI
├── Program.cs                          # DI, endpoints, middleware
├── HardwareStoreVoiceService.cs        # Core voice orchestration
├── AcsMediaStreamingHandler.cs         # WebSocket audio handler
├── Models/
│   ├── InventoryModels.cs              # Product data models
│   ├── CallDetailRecord.cs             # Phone CDR model
│   └── AvatarSessionRecord.cs          # Avatar session CDR model
├── Services/
│   ├── Inventory/                      # Product search & caching
│   ├── StoreHoursServices/             # Hours & holiday logic
│   ├── Voice/                          # Voice session management
│   ├── CDR/                            # Phone call tracking
│   ├── Avatar/                         # Avatar session tracking
│   ├── Recording/                      # Call recording & SAS URLs
│   ├── Auth/                           # Portal authentication
│   └── Logs/                           # Log viewer service
├── Endpoints/
│   ├── AvatarEndpoints.cs              # Avatar API endpoints
│   └── RecordingEndpoints.cs           # Recording endpoints
├── Pages/
│   ├── Login.cshtml(.cs)               # Authentication
│   ├── CDR/
│   │   ├── Dashboard.cshtml(.cs)       # Phone CDR list
│   │   ├── Details.cshtml(.cs)         # Phone CDR details
│   │   └── BotConfig.cshtml(.cs)       # Bot configuration
│   ├── AvatarSessions/
│   │   ├── Dashboard.cshtml(.cs)       # Avatar session list
│   │   └── Details.cshtml(.cs)         # Avatar session details
│   ├── Avatar/
│   │   └── Index.cshtml(.cs)           # Avatar web interface
│   └── Logs/
│       └── Index.cshtml(.cs)           # Log viewer
├── Helpers/
│   ├── TimeOfDayHelper.cs              # Time-based greetings
│   └── InputValidationHelper.cs        # Config validation
├── Diagnostics/
│   └── StorageDiagnostic.cs            # Startup diagnostics
└── Data/
    └── SampleInventory.json            # Sample products
```

## 🐛 Troubleshooting

### Phone Calls Not Working
- Verify Event Grid webhook points to `{AppBaseUrl}/api/incomingCall`
- Check ACS connection string is valid
- Ensure WebSocket is enabled in App Service
- Review logs: `az webapp log tail`

### Avatar Not Connecting
- Verify Azure Voice Live endpoint and API key
- Check browser console for WebSocket errors
- Ensure `/ws/avatar` endpoint is accessible
- Test with: `https://yourdomain.com/api/avatar/config`

### Products Not Found
- Verify inventory table exists with name matching `InventoryTableName`
- Check products have `PartitionKey = "Product"`
- Ensure storage credentials are correct
- Test Azure Table Storage connection in Azure Portal

### Sessions Not Tracking
- Check Azure Table Storage tables are created (`AvatarSessions`, `CallDetailRecords`)
- Verify services are registered in DI container (Program.cs)
- Review logs for CDR save errors
- Ensure storage account has correct permissions

## 🔒 Security Best Practices

- ✅ Never commit `appsettings.json` (use User Secrets/Key Vault)
- ✅ Use Azure Managed Identity instead of storage keys
- ✅ Change default admin password immediately
- ✅ Enable HTTPS-only in App Service
- ✅ Restrict CORS policies for production
- ✅ Rotate API keys quarterly
- ✅ Monitor for unusual activity with Application Insights
- ✅ Use SAS tokens for blob access (not direct keys)

## 🎓 Skills Demonstrated

This project showcases:
- **Azure Cloud Services**: Communication Services, AI Services, Storage, App Service
- **Real-Time Systems**: WebSocket audio streaming, low-latency voice processing
- **.NET Development**: Clean architecture, dependency injection, async/await patterns
- **AI Integration**: OpenAI GPT-4 function calling, voice interaction design
- **Full-Stack Development**: Backend APIs + frontend Razor Pages
- **DevOps**: Azure CLI deployment, CI/CD-ready architecture
- **Security**: Authentication, secure credential management, SAS URLs
- **Monitoring**: Structured logging, CDR analytics, real-time diagnostics

## 📄 License

This project is licensed under the MIT License - see the LICENSE file for details.

## 🤝 Contributing

Contributions are welcome! Please feel free to submit a Pull Request.

## 📧 Contact

For questions or collaboration opportunities:
- GitHub Issues: [Project Issues](https://github.com/yourusername/HardwareStore_VoiceAI/issues)
- LinkedIn: [Your Profile](https://linkedin.com/in/yourprofile)

---

**Built with passion to showcase modern Azure AI capabilities** 🚀
