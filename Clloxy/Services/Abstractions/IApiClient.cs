using Clloxy.Models;

namespace Clloxy.Services.Abstractions
{
    public interface IApiClient
    {
        // Full response (with success/error metadata)
        Task<ApiResponse<T>> GetAsync<T>(string endpoint);
        Task<ApiResponse<T>> PostAsync<T>(string endpoint, object? body = null);
        Task<ApiResponse<T>> PutAsync<T>(string endpoint, object? body = null);
        Task<ApiResponse<T>> DeleteAsync<T>(string endpoint);

        // Convenience: unwraps .Data (returns null on failure)
        Task<T?> GetDataAsync<T>(string endpoint);
        Task<T?> PostDataAsync<T>(string endpoint, object? body = null);
        Task PostVoidAsync(string endpoint, object? body = null);
        Task PutVoidAsync(string endpoint, object? body = null);
        Task DeleteVoidAsync(string endpoint);

        void SetAuthToken(string token);
        void ClearAuthToken();
    }
}
