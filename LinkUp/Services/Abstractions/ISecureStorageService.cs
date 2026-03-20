namespace LinkUp.Services.Abstractions
{
    public interface ISecureStorageService
    {
        Task<string?> GetAsync(string key);
        Task SetAsync(string key, string value);
        Task RemoveAsync(string key);
        Task ClearAllAsync();
        Task<bool> ContainsKeyAsync(string key);
    }
}
