namespace Clloxy
{
    public static class Constants
    {
        // App identity
        public const string AppName = "Clloxy";
        public const string AppDomain = "clloxy.com";

        public const string ApiBaseUrl = "https://clloxy-production.up.railway.app";
        public const string WsBaseUrl  = "wss://clloxy-production.up.railway.app";

        // SecureStorage keys
        public const string AccessTokenKey = "auth.access_token";
        public const string RefreshTokenKey = "auth.refresh_token";
        public const string AccessExpiryKey = "auth.access_expiry";
        public const string RefreshExpiryKey = "auth.refresh_expiry";
        public const string DeviceIdKey = "device.id";
        public const string IdentityPrivateKeyKey = "signal.identity_private_key";
        public const string SignedPreKeyPrivateKeyKey = "signal.signed_prekey_private_key";
        public const string SqlCipherKeyKey = "db.sqlcipher_key";

        // Signal Protocol constants
        public const int OneTimePreKeyBatchSize = 100;
        public const int LowPreKeyThreshold = 10;

        // Signal Protocol constants
        // Auth storage keys
        public const string AuthDisplayName = "auth.display_name";
        public const string AuthPhone = "auth.phone";
        public const string AuthAvatarUrl = "auth.avatar_url";

        // Preference keys
        public const string PrefAppLock = "pref.app_lock";
        public const string PrefAppLockSetupComplete = "pref.app_lock_setup_done";
        public const string PrefReadReceipts = "pref.read_receipts";
        public const string PrefMessagePreview = "pref.message_preview";
        public const string PrefNotifMessages = "pref.notif_messages";
        public const string PrefNotifGroups = "pref.notif_groups";
        public const string PrefTheme = "pref.theme"; // "dark" | "light" | "system"
        public const string PrefChatWallpaper = "pref.chat_wallpaper"; // preset name or file path
        public const string PrefAutoDownloadWifi = "pref.auto_download_wifi";
        public const string PrefAutoDownloadMobile = "pref.auto_download_mobile";

        // Contact discovery
        public const string? PhoneHashPepper = null; // Set via secure config in production

        // Media
        public const long MaxMediaBytes = 100L * 1024 * 1024; // 100 MB

        // App lock
        public const int AppLockGraceSeconds = 30;
    }
}
