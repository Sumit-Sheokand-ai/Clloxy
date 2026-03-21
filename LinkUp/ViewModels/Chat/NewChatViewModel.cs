using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Models;
using LinkUp.Services;

namespace LinkUp.ViewModels.Chat
{
    public partial class NewChatViewModel : ObservableObject
    {
        private readonly ContactSyncService _contactSync;
        private List<AppContact> _allContacts = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(FilteredContacts))]
        public partial string SearchQuery { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        public ObservableCollection<AppContact> FilteredContacts { get; } = new();

        public NewChatViewModel(ContactSyncService contactSync)
        {
            _contactSync = contactSync;
        }

        [RelayCommand]
        private async Task LoadContactsAsync()
        {
            IsLoading = true;
            try
            {
                _allContacts = await _contactSync.GetDiscoveredContactsAsync();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[NewChat] Load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        partial void OnSearchQueryChanged(string value) => ApplyFilter();

        private void ApplyFilter()
        {
            FilteredContacts.Clear();
            var filtered = string.IsNullOrWhiteSpace(SearchQuery)
                ? _allContacts
                : _allContacts.Where(c =>
                    c.DisplayName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
                    c.PhoneNumber.Contains(SearchQuery));

            foreach (var c in filtered.OrderBy(c => c.DisplayName))
                FilteredContacts.Add(c);
        }

        [RelayCommand]
        private async Task OpenChatAsync(AppContact contact)
        {
            await Shell.Current.GoToAsync(
                $"ChatPage?peerId={contact.UserId}&peerName={Uri.EscapeDataString(contact.DisplayName)}");
        }

        [RelayCommand]
        private async Task GoToNewGroupAsync()
        {
            await Shell.Current.GoToAsync("CreateGroupPage");
        }
    }
}
