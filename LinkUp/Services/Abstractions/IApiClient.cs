using LinkUp.Models;

namespace LinkUp.Services.Abstractions
{
    public interface IApiClient
    {
        Task<ApiResponse<T>> GetAsync<T>(string endpoint);
        Task<ApiResponse<T>> PostAsync<T>(string endpoint, object? body = null);
        Task<ApiResponse<T>> PutAsync<T>(string endpoint, object? body = null);
        Task<ApiResponse<T>> DeleteAsync<T>(string endpoint);
        void SetAuthToken(string token);
        void ClearAuthToken();
    }
}
