using Clloxy.Services.Abstractions;

namespace Clloxy.Services
{
    public class SecureStorageService : ISecureStorageService
    {
        public async Task<string?> GetAsync(string key)
        {
            try
            {
                return await SecureStorage.Default.GetAsync(key);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SecureStorage] Get '{key}' failed: {ex.Message}");
                return null;
            }
        }

        public async Task SetAsync(string key, string value)
        {
            try
            {
                await SecureStorage.Default.SetAsync(key, value);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SecureStorage] Set '{key}' failed: {ex.Message}");
                throw;
            }
        }

        public Task RemoveAsync(string key)
        {
            SecureStorage.Default.Remove(key);
            return Task.CompletedTask;
        }

        public Task ClearAllAsync()
        {
            SecureStorage.Default.RemoveAll();
            return Task.CompletedTask;
        }

        public async Task<bool> ContainsKeyAsync(string key)
        {
            var val = await GetAsync(key);
            return val != null;
        }
    }
}
