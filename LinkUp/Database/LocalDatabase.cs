using SQLite;
using SQLitePCL;
using LinkUp.Database.Models;
using LinkUp.Services.Abstractions;
using System.Security.Cryptography;

namespace LinkUp.Database
{
    /// <summary>
    /// SQLCipher-encrypted local SQLite database.
    /// Encryption key derived from SecureStorage secret + PBKDF2.
    /// Private Signal keys are NEVER stored here — they live in SecureStorage.
    /// This DB stores: encrypted message plaintexts, Signal session state, conversations.
    /// </summary>
    public class LocalDatabase : IAsyncDisposable
    {
        private SQLiteAsyncConnection? _db;
        private readonly ISecureStorageService _secureStorage;
        private readonly SemaphoreSlim _initLock = new(1, 1);

        public LocalDatabase(ISecureStorageService secureStorage)
        {
            _secureStorage = secureStorage;
            // Initialize SQLCipher provider (bundle_e_sqlcipher)
            Batteries_V2.Init();
        }

        public async Task<SQLiteAsyncConnection> GetConnectionAsync()
        {
            await _initLock.WaitAsync();
            try
            {
                if (_db != null) return _db;

                var key = await GetOrCreateDatabaseKeyAsync();
                var dbPath = Path.Combine(FileSystem.AppDataDirectory, "linkup.db");

                var options = new SQLiteConnectionString(dbPath, storeDateTimeAsTicks: true,
                    key: key);

                _db = new SQLiteAsyncConnection(options);

                await _db.CreateTableAsync<LocalMessage>();
                await _db.CreateTableAsync<LocalConversation>();
                await _db.CreateTableAsync<SignalSessionRecord>();
                await _db.CreateTableAsync<OutboxMessage>();

                return _db;
            }
            finally
            {
                _initLock.Release();
            }
        }

        private async Task<string> GetOrCreateDatabaseKeyAsync()
        {
            var storedKey = await _secureStorage.GetAsync(Constants.SqlCipherKeyKey);
            if (!string.IsNullOrEmpty(storedKey))
                return storedKey;

            // Generate 32-byte random secret
            var secret = RandomNumberGenerator.GetBytes(32);

            // Derive database key using PBKDF2-HMAC-SHA256
            // In production: combine with hardware-backed key from Android Keystore / iOS Keychain
            var salt = RandomNumberGenerator.GetBytes(16);
            var derivedKey = Rfc2898DeriveBytes.Pbkdf2(
                secret,
                salt,
                iterations: 100_000,
                hashAlgorithm: HashAlgorithmName.SHA256,
                outputLength: 32);

            var keyHex = Convert.ToHexString(derivedKey);
            await _secureStorage.SetAsync(Constants.SqlCipherKeyKey, keyHex);
            return keyHex;
        }

        /// <summary>Close the DB connection without deleting data (for backup/restore).</summary>
        public async Task CloseAsync()
        {
            await _initLock.WaitAsync();
            try
            {
                if (_db != null)
                {
                    await _db.CloseAsync();
                    _db = null;
                }
            }
            finally
            {
                _initLock.Release();
            }
        }

        public async Task WipeAndRecreateAsync()
        {
            if (_db != null)
            {
                await _db.CloseAsync();
                _db = null;
            }
            var dbPath = Path.Combine(FileSystem.AppDataDirectory, "linkup.db");
            if (File.Exists(dbPath)) File.Delete(dbPath);
            await _secureStorage.RemoveAsync(Constants.SqlCipherKeyKey);
        }

        public async ValueTask DisposeAsync()
        {
            if (_db != null)
                await _db.CloseAsync();
        }
    }
}
