namespace LinkUp.Models
{
    public class PreKeyBundle
    {
        public string DeviceId { get; set; } = string.Empty;
        public int RegistrationId { get; set; }
        public string IdentityKey { get; set; } = string.Empty; // base64
        public SignedPreKeyInfo SignedPreKey { get; set; } = new();
        public OneTimePreKeyInfo? OneTimePreKey { get; set; }
    }

    public class SignedPreKeyInfo
    {
        public int KeyId { get; set; }
        public string PublicKey { get; set; } = string.Empty; // base64
        public string Signature { get; set; } = string.Empty; // base64
    }

    public class OneTimePreKeyInfo
    {
        public int KeyId { get; set; }
        public string PublicKey { get; set; } = string.Empty; // base64
    }
}
