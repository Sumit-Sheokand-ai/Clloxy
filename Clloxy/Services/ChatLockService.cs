using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

namespace Clloxy.Services
{
    public class ChatLockService
    {
        private const string LockedChatIdsKey = "locked_chat_ids";
        private bool _isUnlocked;
        private readonly BiometricService _biometricService;

        public bool IsUnlocked => _isUnlocked;

        public ChatLockService(BiometricService biometricService)
        {
            _biometricService = biometricService;
        }

        public async Task<bool> UnlockAsync()
        {
            try
            {
                var authenticated = await _biometricService.AuthenticateAsync("Unlock Clloxy");
                _isUnlocked = authenticated;
                return _isUnlocked;
            }
            catch
            {
                _isUnlocked = false;
                return false;
            }
        }

        public Task LockAsync()
        {
            _isUnlocked = false;
            return Task.CompletedTask;
        }

        public async Task<List<string>> GetLockedChatIdsAsync()
        {
            var json = await SecureStorage.GetAsync(LockedChatIdsKey);
            return json != null ? JsonSerializer.Deserialize<List<string>>(json) ?? [] : [];
        }

        public async Task LockConversationAsync(string peerId)
        {
            var ids = await GetLockedChatIdsAsync();
            if (!ids.Contains(peerId)) ids.Add(peerId);
            await SecureStorage.SetAsync(LockedChatIdsKey, JsonSerializer.Serialize(ids));
        }

        public async Task UnlockConversationAsync(string peerId)
        {
            var ids = await GetLockedChatIdsAsync();
            ids.Remove(peerId);
            await SecureStorage.SetAsync(LockedChatIdsKey, JsonSerializer.Serialize(ids));
        }

        public async Task<bool> IsLockedAsync(string peerId)
        {
            var ids = await GetLockedChatIdsAsync();
            return ids.Contains(peerId);
        }
    }
}
