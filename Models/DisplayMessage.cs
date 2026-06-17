using System;

namespace ChatClient.Models
{
    public class DisplayMessage
    {
        public string Sender { get; set; } = string.Empty;
        public string SenderId { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public bool IsSystem { get; set; }
        public bool IsError { get; set; }
        public bool IsOwn { get; set; }
        public string BackgroundColor { get; set; } = "#FFFFFF";
        
        public string HorizontalAlignment => IsOwn ? "Right" : "Left";
        public string Margin => IsOwn ? "50,2,10,2" : "10,2,50,2";
        
        public string SenderDisplay => IsSystem ? "📢 Система" : Sender;
    }
}