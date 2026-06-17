using System.Text.Json.Serialization;

namespace ChatShared;

public class Message
{
    [JsonPropertyName("type")]
    public MessageType Type { get; set; }
    
    [JsonPropertyName("senderId")]
    public string SenderId { get; set; } = string.Empty;
    
    [JsonPropertyName("recipientId")]
    public string RecipientId { get; set; } = string.Empty;
    
    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
    
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.Now;
    
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;
    
    [JsonPropertyName("fileSize")]
    public long FileSize { get; set; }
    
    [JsonPropertyName("chunkIndex")]
    public int ChunkIndex { get; set; }
    
    [JsonPropertyName("totalChunks")]
    public int TotalChunks { get; set; }
    
    [JsonPropertyName("fileData")]
    public byte[] FileData { get; set; } = Array.Empty<byte>();
    
    [JsonPropertyName("errorMessage")]
    public string ErrorMessage { get; set; } = string.Empty;

    public Message() { }

    public Message(MessageType type, string senderId, string content = "")
    {
        Type = type;
        SenderId = senderId;
        Content = content;
    }
}