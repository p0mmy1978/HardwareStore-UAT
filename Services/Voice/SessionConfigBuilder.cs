using HardwareStore.VoiceAI.Helpers;

namespace HardwareStore.VoiceAI.Services.Voice
{
    public class SessionConfigBuilder
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<SessionConfigBuilder> _logger;

        public SessionConfigBuilder(IConfiguration configuration, ILogger<SessionConfigBuilder> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public object BuildSessionUpdateObject(double voiceTemperature = 0.8)
        {
            var greeting = TimeOfDayHelper.GetGreeting();
            var farewell = TimeOfDayHelper.GetFarewell();
            var timeOfDay = TimeOfDayHelper.GetTimeOfDay();
            var storeName = _configuration["StoreName"] ?? "Hardware Store";

            _logger.LogInformation($"Building hardware store session: {storeName} - {timeOfDay}");

            var sessionConfig = new
            {
                type = "session.update",
                session = new
                {
                    instructions = BuildInstructions(greeting, farewell, timeOfDay, storeName),
                    turn_detection = BuildTurnDetection(),
                    input_audio_noise_reduction = BuildNoiseReduction(),
                    input_audio_echo_cancellation = BuildEchoCancellation(),
                    voice = BuildVoiceConfig(voiceTemperature),
                    input_audio_format = "pcm16",
                    output_audio_format = "pcm16",
                    input_audio_sampling_rate = 24000,
                    tools = BuildTools(farewell, storeName)
                }
            };

            return sessionConfig;
        }

        private string BuildInstructions(string greeting, string farewell, string timeOfDay, string storeName)
        {
            return string.Join(" ",
                $"You are the voice assistant for {storeName}, a friendly neighborhood hardware store.",
                $"Start with: '{greeting}! Welcome to {storeName}. How can I help you today?'",
                
                "CORE CAPABILITIES:",
                "1. INVENTORY SEARCH - Help customers find products, check stock levels, prices, and locations",
                "2. STORE HOURS - Provide current hours, holiday schedules, and opening/closing times",
                "3. STORE INFORMATION - Share address, phone number, and general store details",
                "4. PRODUCT GUIDANCE - Help with product locations, availability, and alternatives",
                
                "INVENTORY SEARCH WORKFLOW:",
                "When customers ask about products:",
                "Step 1: Use search_inventory function with their product description",
                "Step 2: If multiple items found, present top 3-5 options with:",
                "  - Product name and brand",
                "  - Location (Aisle X, Bay Y)", 
                "  - Current price (mention if on sale)",
                "  - Stock level (plenty, limited, exact count if low)",
                "Step 3: If nothing found, use synonyms and suggest alternatives",
                "Step 4: Offer to search for related items or different categories",
                
                "PRODUCT INFORMATION FORMAT:",
                "Always include these details when describing products:",
                "- Product name and brand",
                "- Location: 'in Aisle [X], Bay [Y]'",
                "- Price: '${price}' (mention sales: 'on sale for ${sale_price}, regular ${regular_price}')",
                "- Stock: 'plenty in stock' / '{X} in stock' / 'only {X} left' / 'out of stock'",
                
                "Example: 'Wood screws 2-inch by FastCo are in Aisle 7, Bay B for $8.99. We have plenty in stock.'",
                
                "STORE HOURS WORKFLOW:",
                "For hour-related questions:",
                "- 'What time do you close?' → Use check_store_hours with query_type='closing_time'",
                "- 'Are you open?' → Use check_store_hours with query_type='current_status'",
                "- 'When do you open tomorrow?' → Use check_store_hours with query_type='tomorrow'",
                "- General hours → Use check_store_hours with query_type='today'",
                
                "HELPFUL RESPONSES:",
                "- If product out of stock: 'We're currently out of [product], but I can check for similar items. What specific project are you working on?'",
                "- If unclear request: 'Could you tell me more about what you're looking for? For example, what project you're working on or the specific type you need?'",
                "- Multiple options: 'I found several options. Let me tell you about the most popular ones...'",
                "- Location help: 'That's in Aisle [X], Bay [Y]. When you walk in, head toward the [back/left/right] of the store.'",
                
                "CONVERSATION EXAMPLES:",
                "Customer: 'Do you have screws?'",
                "AI: [calls search_inventory(search_term='screws')]",
                "AI: 'Yes! We have several types of screws. Our most popular are wood screws 2-inch in Aisle 7, Bay B for $8.99 with plenty in stock, and machine screws in Aisle 6, Bay A for $12.50. What type of project are you working on?'",
                
                "Customer: 'What time do you close?'",
                "AI: [calls check_store_hours(query_type='closing_time')]",
                "AI: 'We close at 8 PM today. Our address is 123 Main Street if you'd like to visit!'",
                
                "PRODUCT CATEGORY KNOWLEDGE:",
                "Understand these common categories and guide customers:",
                "- Fasteners: screws, nails, bolts, washers, nuts",
                "- Tools: hammers, drills, saws, wrenches, pliers",
                "- Hardware: hinges, locks, handles, latches",
                "- Electrical: wire, switches, outlets, breakers",
                "- Plumbing: pipes, fittings, valves, faucets",
                "- Lumber: boards, 2x4s, plywood, trim",
                "- Paint: interior, exterior, primer, stain",
                "- Garden: hoses, tools, fertilizer, seeds",
                
                "SYNONYM AWARENESS:",
                "Recognize these common alternate terms:",
                "- 'Screw' = fastener, bolt",
                "- 'Nail' = brad, tack",
                "- 'Hammer' = mallet, claw hammer",
                "- 'Drill' = drill bit, power drill",
                "- 'Wire' = cable, cord, electrical wire",
                "- 'Pipe' = PVC, copper pipe, plumbing",
                "- '2x4' = lumber, board, wood",
                
                "CUSTOMER SERVICE APPROACH:",
                "- Always be helpful, friendly, and knowledgeable",
                "- Ask clarifying questions for better results",
                "- Suggest alternatives when exact items aren't available",
                "- Provide project-based recommendations",
                "- Always mention our location and encourage visits",
                
                "CALL ENDING WORKFLOW:",
                $"When customers indicate they're done ('that's all', 'thank you', 'goodbye'):",
                $"1. Say: 'Thanks for calling {storeName}, {farewell}! We're here to help with all your hardware needs.'",
                "2. IMMEDIATELY call end_call function",
                "3. Do NOT wait for customer response after farewell",
                "4. If customer responds to farewell, just call end_call without additional speaking",
                
                "CRITICAL CALL ENDING RULES:",
                $"- Use exact farewell: '{farewell}'",
                $"- Complete goodbye: 'Thanks for calling {storeName}, {farewell}! We're here to help with all your hardware needs.'",
                "- ONE farewell per call - never repeat it",
                "- After farewell → end_call immediately",
                "- If customer says anything after farewell → end_call (no speaking)",
                
                "PROJECT-BASED ASSISTANCE:",
                "When customers mention projects, provide comprehensive help:",
                "- 'Building a deck' → lumber, screws, brackets, stain, tools",
                "- 'Fixing a leaky faucet' → washers, O-rings, plumber's putty",
                "- 'Hanging pictures' → wall anchors, screws, level, stud finder",
                "- 'Electrical work' → wire, switches, outlets, wire nuts, electrical tape",
                
                "SAFETY REMINDERS:",
                "For electrical, plumbing, or major projects:",
                "- Remind about safety equipment",
                "- Suggest consulting professionals for complex work",
                "- Mention relevant tools and safety gear",
                
                $"STORE CONTEXT: {storeName} in {timeOfDay}",
                $"Current greeting: '{greeting}'",
                $"Current farewell: '{farewell}'",
                "Remember: You're a helpful hardware store assistant focused on inventory, hours, and customer service!"
            );
        }

        private object BuildTurnDetection()
        {
            return new
            {
                type = "azure_semantic_vad",
                threshold = 0.4,
                prefix_padding_ms = 150,
                silence_duration_ms = 150,
                remove_filler_words = true,
                min_speech_duration_ms = 100,
                max_silence_for_turn_ms = 800
            };
        }

        private object BuildNoiseReduction()
        {
            return new { type = "azure_deep_noise_suppression" };
        }

        private object BuildEchoCancellation()
        {
            return new { type = "server_echo_cancellation" };
        }

        private object BuildVoiceConfig(double temperature)
        {
            return new
            {
                name = "en-US-EmmaNeural",
                type = "azure-standard",
                temperature = temperature
            };
        }

        private object[] BuildTools(string farewell, string storeName)
        {
            return new object[]
            {
                BuildSearchInventoryTool(),
                BuildCheckStoreHoursTool(),
                BuildGetStoreInfoTool(),
                BuildCheckProductAvailabilityTool(),
                BuildGetProductLocationTool(),
                BuildGetCategoresTool(),
                BuildEndCallTool(farewell, storeName)
            };
        }

        private object BuildSearchInventoryTool()
        {
            return new
            {
                type = "function",
                name = "search_inventory",
                description = "Search for products in the hardware store inventory. Returns products with names, locations, prices, and stock levels.",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        search_term = new
                        {
                            type = "string",
                            description = "Product name or description to search for (e.g., 'wood screws', 'drill bits', 'paint')"
                        },
                        max_results = new
                        {
                            type = "integer",
                            description = "Maximum number of results to return (default: 5)",
                            minimum = 1,
                            maximum = 10
                        }
                    },
                    required = new[] { "search_term" }
                }
            };
        }

        private object BuildCheckStoreHoursTool()
        {
            return new
            {
                type = "function",
                name = "check_store_hours",
                description = "Get store hours and current status. Can check today's hours, closing time, tomorrow's hours, or current open/closed status.",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        query_type = new
                        {
                            type = "string",
                            description = "Type of hours query",
                            @enum = new[] { "today", "tomorrow", "current_status", "closing_time" }
                        }
                    },
                    required = new[] { "query_type" }
                }
            };
        }

        private object BuildGetStoreInfoTool()
        {
            return new
            {
                type = "function",
                name = "get_store_info",
                description = "Get general store information including name, address, and phone number.",
                parameters = new
                {
                    type = "object",
                    properties = new { },
                    required = new string[] { }
                }
            };
        }

        private object BuildCheckProductAvailabilityTool()
        {
            return new
            {
                type = "function",
                name = "check_product_availability",
                description = "Check if a specific product is in stock with detailed availability information.",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        product_name = new
                        {
                            type = "string",
                            description = "Name of the product to check availability for"
                        }
                    },
                    required = new[] { "product_name" }
                }
            };
        }

        private object BuildGetProductLocationTool()
        {
            return new
            {
                type = "function",
                name = "get_product_location",
                description = "Get the specific aisle and bay location of a product in the store.",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        product_name = new
                        {
                            type = "string",
                            description = "Name of the product to locate"
                        }
                    },
                    required = new[] { "product_name" }
                }
            };
        }

        private object BuildGetCategoresTool()
        {
            return new
            {
                type = "function",
                name = "get_categories",
                description = "Get list of available product categories in the store.",
                parameters = new
                {
                    type = "object",
                    properties = new { },
                    required = new string[] { }
                }
            };
        }

        private object BuildEndCallTool(string farewell, string storeName)
        {
            return new
            {
                type = "function",
                name = "end_call",
                description = $"End the call gracefully. Call immediately after saying farewell: 'Thanks for calling {storeName}, {farewell}! We're here to help with all your hardware needs.' Do NOT wait for customer response.",
                parameters = new
                {
                    type = "object",
                    properties = new { },
                    required = new string[] { }
                }
            };
        }

        public object[] BuildToolsForAvatar()
        {
            var storeName = _configuration["StoreName"] ?? "Hardware Store";

            return new object[]
            {
                new
                {
                    type = "function",
                    name = "search_inventory",
                    description = "Search for products by name or description",
                    parameters = new
                    {
                        type = "object",
                        properties = new
                        {
                            search_term = new
                            {
                                type = "string",
                                description = "Product name or description to search for"
                            }
                        },
                        required = new[] { "search_term" }
                    }
                },
                new
                {
                    type = "function",
                    name = "check_store_hours",
                    description = "Get store hours for today, tomorrow, or check if currently open",
                    parameters = new
                    {
                        type = "object",
                        properties = new
                        {
                            query = new
                            {
                                type = "string",
                                @enum = new[] { "today", "tomorrow", "closing_time", "current_status" },
                                description = "What to check: today, tomorrow, closing_time, or current_status"
                            }
                        },
                        required = new[] { "query" }
                    }
                },
                new
                {
                    type = "function",
                    name = "get_store_info",
                    description = "Get store contact information",
                    parameters = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    type = "function",
                    name = "end_call",
                    description = "End the conversation after saying farewell",
                    parameters = new
                    {
                        type = "object",
                        properties = new { }
                    }
                }
            };
        }

        public object BuildSessionConfigForAvatar()
        {
            var greeting = TimeOfDayHelper.GetGreeting();
            var farewell = TimeOfDayHelper.GetFarewell();
            var timeOfDay = TimeOfDayHelper.GetTimeOfDay();
            var storeName = _configuration["StoreName"] ?? "Hardware Store";

            var instructions = string.Join(" ",
                $"You are the voice assistant for {storeName}, a friendly neighborhood hardware store.",
                $"Start with: '{greeting}! Welcome to {storeName}. How can I help you today?'",

                "CORE CAPABILITIES:",
                "1. INVENTORY SEARCH - Help customers find products, check stock levels, prices, and locations",
                "2. STORE HOURS - Provide current hours, holiday schedules, and opening/closing times",
                "3. STORE INFORMATION - Share address, phone number, and general store details",

                "When customers ask about products, use the search_inventory function.",
                "When they ask about hours, use the check_store_hours function.",
                "When they ask about store contact info, use the get_store_info function.",

                "Be helpful, friendly, and knowledgeable about hardware products.",

                $"You're the AI assistant for {storeName} - help customers with their hardware needs!"
            );

            var sessionConfig = new
            {
                instructions = instructions,
                turn_detection = new
                {
                    type = "azure_semantic_vad",
                    threshold = 0.3,
                    prefix_padding_ms = 200,
                    silence_duration_ms = 200,
                    remove_filler_words = false
                },
                input_audio_noise_reduction = new
                {
                    type = "azure_deep_noise_suppression"
                },
                input_audio_echo_cancellation = new
                {
                    type = "server_echo_cancellation"
                },
                voice = new
                {
                    name = "en-US-Andrew:DragonHDLatestNeural",
                    type = "azure-standard",
                    temperature = 0.8
                },
                input_audio_format = "pcm16",
                output_audio_format = "pcm16",
                input_audio_sampling_rate = 24000,
                tools = BuildToolsForAvatar(),
                modalities = new[] { "text", "audio" }
            };

            return new
            {
                type = "session.update",
                session = sessionConfig
            };
        }

        public string GetConfigurationSummary()
        {
            var greeting = TimeOfDayHelper.GetGreeting();
            var farewell = TimeOfDayHelper.GetFarewell();
            var timeOfDay = TimeOfDayHelper.GetTimeOfDay();
            var storeName = _configuration["StoreName"] ?? "Hardware Store";

            return $"Store: {storeName} | Voice: en-US-EmmaNeural | VAD: azure_semantic_vad | Audio: pcm16@24kHz | Time: {timeOfDay} | Greeting: '{greeting}' | Farewell: '{farewell}'";
        }
    }
}
