using System.ComponentModel.DataAnnotations;

namespace HardwareStore.VoiceAI.Models
{
    public class Product
    {
        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Category { get; set; } = string.Empty;

        [Required]
        [MaxLength(10)]
        public string Aisle { get; set; } = string.Empty;

        [Required]
        [MaxLength(10)]
        public string Bay { get; set; } = string.Empty;

        [Range(0, int.MaxValue)]
        public int Quantity { get; set; }

        [Range(0, double.MaxValue)]
        public decimal Price { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? SalePrice { get; set; }

        [MaxLength(1000)]
        public string Description { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Brand { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string SKU { get; set; } = string.Empty;

        [MaxLength(100)]
        public string RowKey { get; set; } = string.Empty;

        public bool IsInStock => Quantity > 0;
        public bool IsOnSale => SalePrice.HasValue && SalePrice < Price;
        public decimal CurrentPrice => SalePrice ?? Price;
        public string LocationDescription => $"Aisle {Aisle}, Bay {Bay}";
    }

    public class StoreHours
    {
        [Required]
        [MaxLength(20)]
        public string DayOfWeek { get; set; } = string.Empty;

        [MaxLength(10)]
        [RegularExpression(@"^([0-1][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Time must be in HH:mm format")]
        public string OpenTime { get; set; } = string.Empty;

        [MaxLength(10)]
        [RegularExpression(@"^([0-1][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Time must be in HH:mm format")]
        public string CloseTime { get; set; } = string.Empty;

        public bool IsClosed { get; set; }
        public bool IsHoliday { get; set; }

        [MaxLength(100)]
        public string? HolidayName { get; set; }

        public TimeSpan? OpenTimeSpan => TimeSpan.TryParse(OpenTime, out var open) ? open : null;
        public TimeSpan? CloseTimeSpan => TimeSpan.TryParse(CloseTime, out var close) ? close : null;
        
        public bool IsOpenNow()
        {
            if (IsClosed) return false;
            
            var now = DateTime.Now.TimeOfDay;
            return OpenTimeSpan.HasValue && CloseTimeSpan.HasValue &&
                   now >= OpenTimeSpan.Value && now <= CloseTimeSpan.Value;
        }

        public string GetHoursDisplay()
        {
            if (IsClosed)
                return IsHoliday ? $"Closed - {HolidayName}" : "Closed";
            
            return $"{OpenTime} - {CloseTime}";
        }
    }

    public class InventorySearchResult
    {
        public List<Product> Products { get; set; } = new();
        public string SearchTerm { get; set; } = string.Empty;
        public bool HasResults => Products.Any();
        public int TotalResults => Products.Count;
        public bool HasMultipleResults => Products.Count > 1;
        
        public Product? BestMatch => Products.FirstOrDefault();
        public List<Product> InStockProducts => Products.Where(p => p.IsInStock).ToList();
        public List<Product> OutOfStockProducts => Products.Where(p => !p.IsInStock).ToList();
    }

    public class FunctionCallResult
    {
        public bool Success { get; set; }
        public string Output { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
        public bool ShouldEndCall { get; set; } = false;
    }

    public class SessionConfig
    {
        [Required]
        [MaxLength(10000)]
        public string Instructions { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string VoiceName { get; set; } = "en-US-Emma:DragonHDLatestNeural";

        [Range(0.0, 2.0)]
        public double VoiceTemperature { get; set; } = 0.8;

        [Range(0.0, 1.0)]
        public double VadThreshold { get; set; } = 0.5;

        [Range(0, 10000)]
        public int PrefixPaddingMs { get; set; } = 200;

        [Range(0, 10000)]
        public int SilenceDurationMs { get; set; } = 200;

        public bool RemoveFillerWords { get; set; } = true;
        public bool UseDeepNoiseSuppression { get; set; } = true;
        public bool UseEchoCancellation { get; set; } = true;

        [Required]
        [MaxLength(20)]
        public string AudioFormat { get; set; } = "pcm16";

        [Range(0.5, 2.0)]
        public double SpeakingRate { get; set; } = 1.0;

        [Range(-1.0, 1.0)]
        public double VoicePitch { get; set; } = 0.0;
    }

    public class ProductCategory
    {
        public const string FASTENERS = "Fasteners";
        public const string TOOLS = "Tools";
        public const string HARDWARE = "Hardware";
        public const string ELECTRICAL = "Electrical";
        public const string PLUMBING = "Plumbing";
        public const string LUMBER = "Lumber";
        public const string PAINT = "Paint";
        public const string LAWN_GARDEN = "Lawn & Garden";
        public const string AUTOMOTIVE = "Automotive";
        public const string SAFETY = "Safety";
    }

    public class ProductSynonyms
    {
        public static readonly Dictionary<string, string[]> Synonyms = new()
        {
            ["screws"] = ["screw", "fastener", "bolt"],
            ["nails"] = ["nail", "brad", "tack"],
            ["hammer"] = ["claw hammer", "ball peen", "mallet"],
            ["drill"] = ["drill bit", "power drill", "cordless drill"],
            ["saw"] = ["circular saw", "hand saw", "reciprocating saw"],
            ["wrench"] = ["spanner", "socket wrench", "adjustable wrench"],
            ["pliers"] = ["needle nose", "wire cutters", "cutting pliers"],
            ["paint"] = ["primer", "stain", "coating"],
            ["wire"] = ["electrical wire", "cable", "cord"],
            ["pipe"] = ["pvc pipe", "copper pipe", "plumbing"],
            ["lumber"] = ["wood", "board", "timber", "2x4"],
            ["hinges"] = ["hinge", "door hinge", "cabinet hinge"],
            ["locks"] = ["lock", "deadbolt", "door lock"],
            ["light"] = ["bulb", "led", "fixture", "lighting"],
            ["switch"] = ["electrical switch", "light switch", "outlet"]
        };

        public static string[] GetSynonyms(string term)
        {
            var normalized = term.ToLowerInvariant();
            
            // Direct lookup
            if (Synonyms.ContainsKey(normalized))
                return Synonyms[normalized];
            
            // Reverse lookup - find key where term is in values
            foreach (var kvp in Synonyms)
            {
                if (kvp.Value.Contains(normalized))
                    return new[] { kvp.Key }.Concat(kvp.Value).ToArray();
            }
            
            return new[] { term };
        }
    }
}
