namespace LinkUp.Models
{
    public enum MessageType
    {
        Text,
        VoiceNote,
        Image,
        Video
    }

    public enum MessageStatus
    {
        Sending,
        Sent,
        Delivered,
        Read,
        Failed
    }

    public class ChatMessage
    {
        public string Id { get; set; } = string.Empty;
        public string ConversationId { get; set; } = string.Empty;
        public string SenderId { get; set; } = string.Empty;
        public bool IsSentByMe { get; set; }
        public string DecryptedText { get; set; } = string.Empty;
        public MessageType Type { get; set; } = MessageType.Text;
        public MessageStatus Status { get; set; } = MessageStatus.Sending;
        public DateTime Timestamp { get; set; }
        public string? MediaId { get; set; }
        public int? VoiceNoteDurationSeconds { get; set; }
        public string? SenderName { get; set; }
    }

    public class Conversation
    {
        public string Id { get; set; } = string.Empty;
        public string PeerId { get; set; } = string.Empty;
        public string PeerDisplayName { get; set; } = string.Empty;
        public string? PeerAvatarUrl { get; set; }
        public string? LastMessagePreview { get; set; }
        public DateTime? LastMessageAt { get; set; }
        public int UnreadCount { get; set; }
        public bool IsGroup { get; set; }
        public bool IsOnline { get; set; }
    }
}
