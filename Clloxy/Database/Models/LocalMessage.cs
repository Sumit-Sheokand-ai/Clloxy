using SQLite;

namespace Clloxy.Database.Models
{
    [Table("messages")]
    public class LocalMessage
    {
        [PrimaryKey]
        public string Id { get; set; } = string.Empty;

        [Indexed]
        public string ConversationId { get; set; } = string.Empty;

        public string SenderId { get; set; } = string.Empty;
        public bool IsSentByMe { get; set; }

        /// <summary>
        /// Plaintext re-encrypted with AES-256-GCM local storage key.
        /// Format: nonce(12) + ciphertext + authTag(16)
        /// Key stored in SecureStorage, NEVER in this DB.
        /// </summary>
        public byte[] EncryptedPlaintext { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Message type: "text", "voice_note", "image", "video"
        /// </summary>
        public string Type { get; set; } = "text";

        /// <summary>
        /// Status: "sending", "sent", "delivered", "read", "failed"
        /// </summary>
        public string Status { get; set; } = "sending";

        public DateTime Timestamp { get; set; }

        /// <summary>
        /// For voice notes / media: the mediaId (S3/R2 key).
        /// The mediaKey itself travels in the E2EE Signal message — NEVER stored here.
        /// </summary>
        public string? MediaId { get; set; }

        public int? VoiceNoteDurationSeconds { get; set; }
    }
}
