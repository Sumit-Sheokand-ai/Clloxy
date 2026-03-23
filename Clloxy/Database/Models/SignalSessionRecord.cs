using SQLite;

namespace Clloxy.Database.Models
{
    /// <summary>
    /// Stores Signal Protocol session state (Double Ratchet chain keys, message keys).
    /// This is session state, NOT private keys — private keys stay in SecureStorage.
    /// The entire record is stored inside the SQLCipher-encrypted DB.
    /// </summary>
    [Table("signal_sessions")]
    public class SignalSessionRecord
    {
        [PrimaryKey]
        public string Id { get; set; } = string.Empty; // {userId}_{deviceId}

        public string UserId { get; set; } = string.Empty;
        public string DeviceId { get; set; } = string.Empty;

        /// <summary>Peer identifier used to look up pairwise sessions.</summary>
        public string PeerId { get; set; } = string.Empty;

        /// <summary>
        /// Serialized Signal session state (from libsignal SessionStore.StoreSession).
        /// Opaque bytes — managed entirely by the Signal Protocol library.
        /// </summary>
        public byte[] SessionData { get; set; } = Array.Empty<byte>();

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
