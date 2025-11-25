using System.Text.RegularExpressions;

namespace HardwareStore.VoiceAI.Services.Logs
{
    public interface ILogViewerService
    {
        List<LogFileInfo> GetLogFiles();
        Task<(bool Success, List<LogEntry> Entries, string? ErrorMessage)> ReadLogFileAsync(string fileName, int maxLines = 1000, string? levelFilter = null, string? searchText = null);
        Task<(bool Success, Stream? FileStream, string? ErrorMessage)> DownloadLogFileAsync(string fileName);
    }

    public class LogFileInfo
    {
        public string FileName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public long SizeBytes { get; set; }
        public string SizeFormatted => FormatFileSize(SizeBytes);

        private static string FormatFileSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }
    }

    public class LogEntry
    {
        public DateTime Timestamp { get; set; }
        public string Level { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string FullLine { get; set; } = string.Empty;
        public string LevelClass => Level switch
        {
            "ERR" or "FTL" => "danger",
            "WRN" => "warning",
            "INF" => "info",
            "DBG" => "secondary",
            _ => "secondary"
        };
    }

    public class LogViewerService : ILogViewerService
    {
        private readonly ILogger<LogViewerService> _logger;
        private readonly string _logsDirectory;

        public LogViewerService(ILogger<LogViewerService> logger)
        {
            _logger = logger;
            _logsDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs");

            if (!Directory.Exists(_logsDirectory))
            {
                _logger.LogWarning($"Logs directory not found: {_logsDirectory}");
                Directory.CreateDirectory(_logsDirectory);
            }
        }

        public List<LogFileInfo> GetLogFiles()
        {
            try
            {
                var logFiles = Directory.GetFiles(_logsDirectory, "hardware-store-log-*.txt")
                    .Select(filePath =>
                    {
                        var fileInfo = new FileInfo(filePath);
                        var fileName = Path.GetFileName(filePath);

                        // Parse date from filename: hardware-store-log-20251119.txt
                        var dateMatch = Regex.Match(fileName, @"(\d{8})");
                        DateTime fileDate = DateTime.MinValue;

                        if (dateMatch.Success && dateMatch.Groups.Count > 1)
                        {
                            var dateStr = dateMatch.Groups[1].Value;
                            DateTime.TryParseExact(dateStr, "yyyyMMdd", null,
                                System.Globalization.DateTimeStyles.None, out fileDate);
                        }

                        return new LogFileInfo
                        {
                            FileName = fileName,
                            Date = fileDate != DateTime.MinValue ? fileDate : fileInfo.LastWriteTime.Date,
                            SizeBytes = fileInfo.Length
                        };
                    })
                    .OrderByDescending(f => f.Date)
                    .ToList();

                return logFiles;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting log files");
                return new List<LogFileInfo>();
            }
        }

        public async Task<(bool Success, List<LogEntry> Entries, string? ErrorMessage)> ReadLogFileAsync(
            string fileName,
            int maxLines = 1000,
            string? levelFilter = null,
            string? searchText = null)
        {
            try
            {
                // Validate filename to prevent path traversal
                if (string.IsNullOrWhiteSpace(fileName) ||
                    fileName.Contains("..") ||
                    fileName.Contains("/") ||
                    fileName.Contains("\\"))
                {
                    return (false, new List<LogEntry>(), "Invalid file name");
                }

                var filePath = Path.Combine(_logsDirectory, fileName);

                if (!File.Exists(filePath))
                {
                    return (false, new List<LogEntry>(), "Log file not found");
                }

                var entries = new List<LogEntry>();

                // Read file in reverse order to get most recent entries first
                var lines = await File.ReadAllLinesAsync(filePath);
                var reversedLines = lines.Reverse().ToList();

                // Regex pattern for Serilog format: 2025-11-19 21:02:37.730 +11:00 [INF] message
                var logPattern = new Regex(@"^(\d{4}-\d{2}-\d{2})\s+(\d{2}:\d{2}:\d{2}\.\d{3})\s+[+-]\d{2}:\d{2}\s+\[(\w{3})\]\s+(.+)$");

                foreach (var line in reversedLines)
                {
                    if (entries.Count >= maxLines)
                        break;

                    var match = logPattern.Match(line);

                    if (match.Success)
                    {
                        var dateStr = match.Groups[1].Value;
                        var timeStr = match.Groups[2].Value;
                        var level = match.Groups[3].Value;
                        var message = match.Groups[4].Value;

                        // Apply level filter
                        if (!string.IsNullOrWhiteSpace(levelFilter) &&
                            !level.Equals(levelFilter, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // Apply search filter
                        if (!string.IsNullOrWhiteSpace(searchText) &&
                            !message.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // Parse timestamp
                        DateTime timestamp = DateTime.Today;
                        if (DateTime.TryParse($"{dateStr} {timeStr}", out var parsedTime))
                        {
                            timestamp = parsedTime;
                        }

                        entries.Add(new LogEntry
                        {
                            Timestamp = timestamp,
                            Level = level,
                            Message = message,
                            FullLine = line
                        });
                    }
                    else
                    {
                        // Multi-line log entry or continuation
                        if (entries.Count > 0)
                        {
                            entries[entries.Count - 1].Message += "\n" + line;
                            entries[entries.Count - 1].FullLine += "\n" + line;
                        }
                    }
                }

                return (true, entries, null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error reading log file: {fileName}");
                return (false, new List<LogEntry>(), ex.Message);
            }
        }

        public async Task<(bool Success, Stream? FileStream, string? ErrorMessage)> DownloadLogFileAsync(string fileName)
        {
            try
            {
                // Validate filename to prevent path traversal
                if (string.IsNullOrWhiteSpace(fileName) ||
                    fileName.Contains("..") ||
                    fileName.Contains("/") ||
                    fileName.Contains("\\"))
                {
                    return (false, null, "Invalid file name");
                }

                var filePath = Path.Combine(_logsDirectory, fileName);

                if (!File.Exists(filePath))
                {
                    return (false, null, "Log file not found");
                }

                var memoryStream = new MemoryStream();
                using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    await fileStream.CopyToAsync(memoryStream);
                }

                memoryStream.Position = 0;
                return (true, memoryStream, null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error downloading log file: {fileName}");
                return (false, null, ex.Message);
            }
        }
    }
}
