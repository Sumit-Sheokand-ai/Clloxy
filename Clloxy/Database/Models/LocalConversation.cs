using SQLite;

namespace Clloxy.Database.Models
{
    [Table("conversations")]
    public class LocalConversation
    {
        [PrimaryKey]
        public string Id { get; set; } = string.Empty; // peerId for 1:1, groupId for group

        public string DisplayName { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public bool IsGroup { get; set; }

        /// <summary>
        /// Preview of last message — stored as encrypted bytes for privacy.
        /// </summary>
        public byte[]? EncryptedLastPreview { get; set; }

        public DateTime? LastMessageAt { get; set; }
        public int UnreadCount { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
