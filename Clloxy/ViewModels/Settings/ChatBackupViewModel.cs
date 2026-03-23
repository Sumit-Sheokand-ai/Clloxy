using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Database;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class ChatBackupViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly ISecureStorageService _secureStorage;
        private readonly LocalDatabase _localDb;

        [ObservableProperty] public partial string PeerId { get; set; } = string.Empty;
        [ObservableProperty] public partial bool IsExporting { get; set; }
        [ObservableProperty] public partial bool IsBackingUp { get; set; }
        [ObservableProperty] public partial bool IsRestoring { get; set; }
        [ObservableProperty] public partial string StatusMessage { get; set; } = string.Empty;
        [ObservableProperty] public partial string? LastBackupInfo { get; set; }
        [ObservableProperty] public partial bool VoiceTranscriptsEnabled { get; set; } = true;
        [ObservableProperty] public partial bool E2eeBackupEnabled { get; set; }
        [ObservableProperty] public partial string BackupKeyOption { get; set; } = "PASSWORD"; // PASSWORD | KEY64

        private const string BackupKeySecureKey = "backup.key";

        public ChatBackupViewModel(
            IApiClient apiClient,
            ISecureStorageService secureStorage,
            LocalDatabase localDb)
        {
            _apiClient = apiClient;
            _secureStorage = secureStorage;
            _localDb = localDb;
        }

        [RelayCommand]
        private async Task LoadBackupInfoAsync()
        {
            try
            {
                var info = await _apiClient.GetDataAsync<BackupInfoResponse>("/api/backup/info");
                LastBackupInfo = info?.Backup == null
                    ? "No backup on file"
                    : $"Last backup: {info.Backup.CreatedAt:MMM d, yyyy} ({info.Backup.EncryptedSizeBytes / 1024:N0} KB)";
            }
            catch { LastBackupInfo = "Unable to check backup status"; }
        }

        /// <summary>
        /// Creates an AES-256-GCM encrypted backup of the local SQLCipher DB and uploads to R2.
        /// The backup key is stored only in SecureStorage — never sent to the server.
        /// </summary>
        [RelayCommand]
        private async Task BackupNowAsync()
        {
            IsBackingUp = true;
            StatusMessage = "Preparing backup…";
            try
            {
                // 1. Get or generate backup key
                var keyB64 = await _secureStorage.GetAsync(BackupKeySecureKey);
                byte[] backupKey;
                if (string.IsNullOrEmpty(keyB64))
                {
                    backupKey = RandomNumberGenerator.GetBytes(32);
                    await _secureStorage.SetAsync(BackupKeySecureKey, Convert.ToBase64String(backupKey));
                }
                else
                {
                    backupKey = Convert.FromBase64String(keyB64);
                }

                // 2. Close DB, read the SQLite file bytes, reopen
                StatusMessage = "Reading local database…";
                var dbPath = Path.Combine(FileSystem.AppDataDirectory, "clloxy.db");
                await _localDb.CloseAsync();
                var dbBytes = await File.ReadAllBytesAsync(dbPath);
                _ = _localDb.GetConnectionAsync(); // reopen

                // 3. Encrypt with AES-256-GCM
                StatusMessage = "Encrypting…";
                var nonce = RandomNumberGenerator.GetBytes(12);
                var ciphertext = new byte[dbBytes.Length];
                var tag = new byte[16];
                using (var aes = new AesGcm(backupKey, 16))
                    aes.Encrypt(nonce, dbBytes, ciphertext, tag);
                var encryptedBlob = new byte[nonce.Length + ciphertext.Length + tag.Length];
                nonce.CopyTo(encryptedBlob, 0);
                ciphertext.CopyTo(encryptedBlob, 12);
                tag.CopyTo(encryptedBlob, 12 + ciphertext.Length);

                // 4. Register backup + get key hash (sha256 of key, never the key itself)
                StatusMessage = "Registering backup…";
                var keyHash = Convert.ToHexString(SHA256.HashData(backupKey)).ToLowerInvariant();
                var initResp = await _apiClient.PostDataAsync<BackupInitResponse>(
                    "/api/backup/init", new { keyHash });
                if (initResp?.BackupId == null) throw new Exception("Server rejected backup init");

                // 5. Get presigned upload URL
                StatusMessage = "Getting upload URL…";
                var uploadResp = await _apiClient.PostDataAsync<BackupUploadResponse>(
                    "/api/backup/upload", new { backupId = initResp.BackupId });
                if (uploadResp?.UploadUrl == null) throw new Exception("No upload URL");

                // 6. PUT encrypted blob to R2
                StatusMessage = "Uploading…";
                using var http = new HttpClient();
                using var content = new ByteArrayContent(encryptedBlob);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                (await http.PutAsync(uploadResp.UploadUrl, content)).EnsureSuccessStatusCode();

                // 7. Finalize
                await _apiClient.PostVoidAsync("/api/backup/complete",
                    new { backupId = initResp.BackupId, encryptedSize = encryptedBlob.Length });

                StatusMessage = "Backup complete!";
                await LoadBackupInfoAsync();
            }
            catch (Exception ex)
            {
                StatusMessage = $"Backup failed: {ex.Message}";
            }
            finally
            {
                IsBackingUp = false;
            }
        }

        /// <summary>
        /// Downloads and decrypts the latest backup, then replaces the local DB.
        /// </summary>
        [RelayCommand]
        private async Task RestoreFromBackupAsync()
        {
            var confirmed = await Shell.Current.DisplayAlert(
                "Restore backup",
                "This will replace all local messages with the backup. Continue?",
                "Restore", "Cancel");
            if (!confirmed) return;

            IsRestoring = true;
            StatusMessage = "Downloading backup…";
            try
            {
                // Verify backup key exists
                var keyB64 = await _secureStorage.GetAsync(BackupKeySecureKey);
                if (string.IsNullOrEmpty(keyB64))
                    throw new Exception("No backup key found. You must have backed up on this device.");
                var backupKey = Convert.FromBase64String(keyB64);

                // Get download URL
                var dlResp = await _apiClient.GetDataAsync<BackupDownloadResponse>("/api/backup/download");
                if (dlResp?.DownloadUrl == null) throw new Exception("No backup found on server");

                // Verify key hash
                var expectedHash = Convert.ToHexString(SHA256.HashData(backupKey)).ToLowerInvariant();
                if (!string.IsNullOrEmpty(dlResp.KeyHash) && dlResp.KeyHash != expectedHash)
                    throw new CryptographicException("Backup key does not match the stored backup");

                // Download
                StatusMessage = "Downloading…";
                using var http = new HttpClient();
                var encryptedBlob = await http.GetByteArrayAsync(dlResp.DownloadUrl);

                // Decrypt AES-256-GCM
                StatusMessage = "Decrypting…";
                var nonce = encryptedBlob[..12];
                var tag = encryptedBlob[^16..];
                var ciphertext = encryptedBlob[12..^16];
                var plaintext = new byte[ciphertext.Length];
                using (var aes = new AesGcm(backupKey, 16))
                    aes.Decrypt(nonce, ciphertext, tag, plaintext);

                // Replace local DB
                StatusMessage = "Restoring database…";
                var dbPath = Path.Combine(FileSystem.AppDataDirectory, "clloxy.db");
                await _localDb.CloseAsync();
                await File.WriteAllBytesAsync(dbPath, plaintext);
                _ = _localDb.GetConnectionAsync(); // reinitialize

                StatusMessage = "Restore complete! Restart the app.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Restore failed: {ex.Message}";
            }
            finally
            {
                IsRestoring = false;
            }
        }

        [RelayCommand]
        private async Task EnableE2EEBackup()
        {
            if (BackupKeyOption == "PASSWORD")
            {
                var password = await Shell.Current.DisplayPromptAsync(
                    "Set Backup Password", "This password protects your encrypted backup.", "Set");
                if (string.IsNullOrEmpty(password)) return;
                await _apiClient.PostVoidAsync("/api/backup/setup", new { method = "password", password });
            }
            else
            {
                var key = GenerateBase10Key(64);
                await Shell.Current.DisplayAlert("Your Backup Key", key,
                    "I've saved this key safely");
                await _apiClient.PostVoidAsync("/api/backup/setup", new { method = "key64", key });
            }
            E2eeBackupEnabled = true;
        }

        private static string GenerateBase10Key(int digits)
        {
            var sb = new System.Text.StringBuilder(digits);
            var buf = new byte[1];
            while (sb.Length < digits)
            {
                System.Security.Cryptography.RandomNumberGenerator.Fill(buf);
                if (buf[0] < 250) // reject bytes 250-255 to avoid modulo bias
                    sb.Append(buf[0] % 10);
            }
            return sb.ToString();
        }

        private class BackupInitResponse { public string? BackupId { get; set; } }
        private class BackupUploadResponse { public string? UploadUrl { get; set; } }
        private class BackupDownloadResponse
        {
            public string? DownloadUrl { get; set; }
            public string? KeyHash { get; set; }
        }
        private class BackupInfoResponse
        {
            public BackupInfoDto? Backup { get; set; }
        }
        private class BackupInfoDto
        {
            public DateTime CreatedAt { get; set; }
            public long EncryptedSizeBytes { get; set; }
        }

        [RelayCommand]
        private async Task ExportAsync()
        {
            if (string.IsNullOrWhiteSpace(PeerId)) return;

            IsExporting = true;
            StatusMessage = "Fetching messages...";

            try
            {
                // Paginated fetch
                var allMessages = new List<object>();
                string? before = null;

                while (true)
                {
                    var url = $"/api/messages/export?peerId={Uri.EscapeDataString(PeerId)}"
                              + (before != null ? $"&before={Uri.EscapeDataString(before)}" : "");

                    var response = await _apiClient.GetDataAsync<ExportResponse>(url);
                    if (response?.Messages == null || response.Messages.Count == 0) break;

                    allMessages.AddRange(response.Messages);
                    if (response.Messages.Count < 50) break;
                    before = response.Messages[^1].ServerTimestamp;
                }

                StatusMessage = $"Packaging {allMessages.Count} messages...";

                // Write to ZIP in temp folder
                var tempDir = Path.Combine(Path.GetTempPath(), "clloxy_backup");
                Directory.CreateDirectory(tempDir);
                var zipPath = Path.Combine(tempDir, $"chat_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.zip");

                using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                {
                    var json = JsonSerializer.Serialize(allMessages, new JsonSerializerOptions { WriteIndented = true });
                    var entry = zip.CreateEntry("messages.json");
                    using var stream = entry.Open();
                    using var writer = new StreamWriter(stream, Encoding.UTF8);
                    await writer.WriteAsync(json);
                }

                StatusMessage = "Sharing...";
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = "Chat Export",
                    File = new ShareFile(zipPath),
                });

                StatusMessage = "Export complete.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsExporting = false;
            }
        }

        private class ExportResponse
        {
            public List<ExportedMessage> Messages { get; set; } = new();
        }

        private class ExportedMessage
        {
            public string? MessageId { get; set; }
            public string? SenderId { get; set; }
            public string? Ciphertext { get; set; }
            public string? ContentType { get; set; }
            public string? ServerTimestamp { get; set; }
        }
    }
}
