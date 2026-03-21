using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.Services
{
    public class ApiClient : IApiClient
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ISecureStorageService _secureStorage;
        private string? _accessToken;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };

        public ApiClient(IHttpClientFactory httpClientFactory, ISecureStorageService secureStorage)
        {
            _httpClientFactory = httpClientFactory;
            _secureStorage = secureStorage;
        }

        public void SetAuthToken(string token) => _accessToken = token;
        public void ClearAuthToken() => _accessToken = null;

        private HttpClient CreateClient()
        {
            var client = _httpClientFactory.CreateClient("linkup");
            if (!string.IsNullOrEmpty(_accessToken))
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", _accessToken);
            return client;
        }

        public async Task<ApiResponse<T>> GetAsync<T>(string endpoint)
        {
            try
            {
                var client = CreateClient();
                var response = await client.GetAsync(endpoint);
                return await ParseResponseAsync<T>(response);
            }
            catch (Exception ex)
            {
                return ApiResponse<T>.Fail(ex.Message);
            }
        }

        public async Task<ApiResponse<T>> PostAsync<T>(string endpoint, object? body = null)
        {
            try
            {
                var client = CreateClient();
                var content = body != null
                    ? new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json")
                    : null;
                var response = await client.PostAsync(endpoint, content);
                return await ParseResponseAsync<T>(response);
            }
            catch (Exception ex)
            {
                return ApiResponse<T>.Fail(ex.Message);
            }
        }

        public async Task<ApiResponse<T>> PutAsync<T>(string endpoint, object? body = null)
        {
            try
            {
                var client = CreateClient();
                var content = body != null
                    ? new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json")
                    : null;
                var response = await client.PutAsync(endpoint, content);
                return await ParseResponseAsync<T>(response);
            }
            catch (Exception ex)
            {
                return ApiResponse<T>.Fail(ex.Message);
            }
        }

        public async Task<ApiResponse<T>> DeleteAsync<T>(string endpoint)
        {
            try
            {
                var client = CreateClient();
                var response = await client.DeleteAsync(endpoint);
                return await ParseResponseAsync<T>(response);
            }
            catch (Exception ex)
            {
                return ApiResponse<T>.Fail(ex.Message);
            }
        }

        public async Task<T?> GetDataAsync<T>(string endpoint)
        {
            var result = await GetAsync<T>(endpoint);
            return result.IsSuccess ? result.Data : default;
        }

        public async Task<T?> PostDataAsync<T>(string endpoint, object? body = null)
        {
            var result = await PostAsync<T>(endpoint, body);
            return result.IsSuccess ? result.Data : default;
        }

        public async Task PostVoidAsync(string endpoint, object? body = null)
        {
            await PostAsync<object>(endpoint, body);
        }

        public async Task PutVoidAsync(string endpoint, object? body = null)
        {
            await PutAsync<object>(endpoint, body);
        }

        public async Task DeleteVoidAsync(string endpoint)
        {
            await DeleteAsync<object>(endpoint);
        }

        private static async Task<ApiResponse<T>> ParseResponseAsync<T>(HttpResponseMessage response)
        {
            var json = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                try
                {
                    var data = JsonSerializer.Deserialize<T>(json, JsonOptions);
                    return ApiResponse<T>.Ok(data!);
                }
                catch
                {
                    return ApiResponse<T>.Ok(default!);
                }
            }

            // Try to parse error body
            try
            {
                var err = JsonSerializer.Deserialize<ErrorBody>(json, JsonOptions);
                return ApiResponse<T>.Fail(err?.Error ?? response.ReasonPhrase ?? "Unknown error", err?.Code);
            }
            catch
            {
                return ApiResponse<T>.Fail(response.ReasonPhrase ?? "Unknown error");
            }
        }

        private class ErrorBody
        {
            public string? Error { get; set; }
            public string? Code { get; set; }
        }
    }
}
