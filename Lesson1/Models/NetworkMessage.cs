using System.Text.Json;

namespace BlockChainP33.Models
{
    public class NetworkMessage
    {
        public string Type { get; set; } = string.Empty;
        public JsonElement Data { get; set; }
    }
}