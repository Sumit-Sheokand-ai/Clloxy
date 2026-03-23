using System.Security.Cryptography;
using System.Text;
using LinkUp.Models;
using LinkUp.Services.Abstractions;

namespace LinkUp.Services
{
    /// <summary>
    /// Syncs device contacts with LinkUp server using SHA-256 phone hashes.
    /// Only hashes leave the device — server returns only matched users.
    /// </summary>
    public class ContactSyncService
    {
        private readonly IApiClient _apiClient;
        private DateTime _lastSync = DateTime.MinValue;
        private static readonly TimeSpan SyncInterval = TimeSpan.FromDays(7);

        public List<DiscoveredContact> Contacts { get; private set; } = new();

        public ContactSyncService(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task SyncAsync(bool force = false)
        {
            if (!force && DateTime.UtcNow - _lastSync < SyncInterval) return;

            try
            {
                var status = await Permissions.RequestAsync<Permissions.ContactsRead>();
                if (status != PermissionStatus.Granted) return;

                var deviceContacts = await Microsoft.Maui.ApplicationModel.Communication.Contacts.Default.GetAllAsync();
                var hashes = deviceContacts
                    .SelectMany(c => c.Phones)
                    .Select(p => NormalizePhone(p.PhoneNumber))
                    .Where(p => p != null)
                    .Select(p => HashPhone(p!))
                    .Distinct()
                    .ToList();

                // Batch in chunks of 500
                var discovered = new List<DiscoveredContact>();
                foreach (var batch in hashes.Chunk(500))
                {
                    var result = await _apiClient.PostDataAsync<DiscoverResponse>(
                        "/api/users/discover", new { phoneHashes = batch });
                    if (result?.Users != null)
                        discovered.AddRange(result.Users.Select(u => new DiscoveredContact
                        {
                            UserId = u.UserId,
                            DisplayName = u.DisplayName,
                            PhoneHash = u.PhoneHash,
                        }));
                }

                Contacts = discovered;
                _lastSync = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ContactSync] error: {ex.Message}");
            }
        }

        /// <summary>Syncs if needed and returns contacts as AppContact list.</summary>
        public async Task<List<AppContact>> GetDiscoveredContactsAsync()
        {
            await SyncAsync();
            return Contacts.Select(c => new AppContact
            {
                UserId = c.UserId,
                DisplayName = c.DisplayName,
                PhoneNumber = "LinkUp user",
            }).ToList();
        }

        private static string? NormalizePhone(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.Length < 7) return null;
            return "+" + digits;
        }

        private static string HashPhone(string phone)
        {
            var pepper = Constants.PhoneHashPepper ?? string.Empty;
            var input = Encoding.UTF8.GetBytes(pepper + phone);
            var hash = SHA256.HashData(input);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private class DiscoverResponse
        {
            public List<UserDto> Users { get; set; } = new();
        }

        private class UserDto
        {
            public string UserId { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string PhoneHash { get; set; } = string.Empty;
        }
    }

    public class DiscoveredContact
    {
        public string UserId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string PhoneHash { get; set; } = string.Empty;
    }
}
