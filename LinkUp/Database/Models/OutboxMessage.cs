using SQLite;

namespace LinkUp.Database.Models
{
    [Table("outbox")]
    public class OutboxMessage
    {
        [PrimaryKey]
        public string Id { get; set; } = string.Empty;

        public string RecipientId { get; set; } = string.Empty;

        /// <summary>Base64 ciphertext to resend.</summary>
        public string CiphertextBase64 { get; set; } = string.Empty;

        /// <summary>"text" | "image" | "voice_note" etc.</summary>
        public string ContentType { get; set; } = "text";

        /// <summary>null = direct message, non-null = group message</summary>
        public string? GroupId { get; set; }

        public string? ReplyToMessageId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int RetryCount { get; set; }
    }
}
