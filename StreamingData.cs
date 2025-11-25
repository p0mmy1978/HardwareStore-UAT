namespace HardwareStore.VoiceAI
{
    public abstract class StreamingData
    {
        public static StreamingData Parse(string json)
        {
            // Simple JSON parsing for audio data
            if (json.Contains("\"kind\":\"AudioData\""))
            {
                return AudioData.Parse(json);
            }
            return new UnknownData();
        }
    }

    public class AudioData : StreamingData
    {
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public bool IsSilent => Data.Length == 0;

        public new static AudioData Parse(string json)
        {
            try
            {
                // Extract base64 audio data from JSON
                var startIndex = json.IndexOf("\"data\":\"") + 8;
                var endIndex = json.IndexOf("\"", startIndex);
                
                if (startIndex > 7 && endIndex > startIndex)
                {
                    var base64Data = json.Substring(startIndex, endIndex - startIndex);
                    return new AudioData { Data = Convert.FromBase64String(base64Data) };
                }
            }
            catch (Exception)
            {
                // Return silent audio on parse error
            }
            
            return new AudioData();
        }
    }

    public class UnknownData : StreamingData
    {
    }
}
