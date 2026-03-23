using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Models;
using LinkUp.Services;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Chat
{
    [QueryProperty(nameof(MessageText), "messageText")]
    public partial class ForwardPickerViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private readonly MessagingService _messaging;

        [ObservableProperty]
        public partial string MessageText { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SearchQuery { get; set; } = string.Empty;

        [ObservableProperty]
        public partial ObservableCollection<Conversation> FilteredConversations { get; set; } = new();

        [ObservableProperty]
        public partial ObservableCollection<string> SelectedIds { get; set; } = new();

        [ObservableProperty]
        public partial bool HasSelection { get; set; }

        private List<Conversation> _allConversations = new();

        public string ForwardButtonText => SelectedIds.Count > 0
            ? $"Forward to {SelectedIds.Count} chat(s)"
            : "Forward";

        public ForwardPickerViewModel(IApiClient apiClient, MessagingService messaging)
        {
            _apiClient = apiClient;
            _messaging = messaging;
        }

        public async Task LoadAsync()
        {
            // Load conversations from API
            try
            {
                var response = await _apiClient.GetDataAsync<List<Conversation>>("/api/conversations");
                _allConversations = response ?? new List<Conversation>();
                FilteredConversations = new ObservableCollection<Conversation>(_allConversations);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Forward] Load error: {ex.Message}");
            }
        }

        partial void OnSearchQueryChanged(string value)
        {
            var filtered = string.IsNullOrWhiteSpace(value)
                ? _allConversations
                : _allConversations.Where(c =>
                    c.PeerDisplayName.Contains(value, StringComparison.OrdinalIgnoreCase));
            FilteredConversations = new ObservableCollection<Conversation>(filtered);
        }

        [RelayCommand]
        private void ToggleSelection(Conversation conversation)
        {
            if (SelectedIds.Contains(conversation.Id))
                SelectedIds.Remove(conversation.Id);
            else
                SelectedIds.Add(conversation.Id);

            HasSelection = SelectedIds.Count > 0;
            OnPropertyChanged(nameof(ForwardButtonText));
        }

        [RelayCommand]
        private async Task ForwardAsync()
        {
            if (string.IsNullOrEmpty(MessageText) || !HasSelection) return;

            foreach (var convId in SelectedIds)
            {
                try
                {
                    // Fetch the real device ID from the prekey bundle
                    var bundle = await _apiClient.GetDataAsync<PrekeyBundleResponse>(
                        $"/api/devices/{convId}/prekey-bundle");
                    var deviceId = bundle?.DeviceId ?? convId;
                    await _messaging.SendTextAsync(convId, deviceId, $"[Forwarded] {MessageText}");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Forward] Send error for {convId}: {ex.Message}");
                }
            }

            await Shell.Current.GoToAsync("..");
        }
        private class PrekeyBundleResponse
        {
            public string DeviceId { get; set; } = string.Empty;
        }
    }
}
