using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class DisappearingMessagesViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        public ObservableCollection<TimerOption> TimerOptions { get; } = new()
        {
            new TimerOption { Label = "Off", Seconds = 0 },
            new TimerOption { Label = "24 hours", Seconds = 86400 },
            new TimerOption { Label = "7 days", Seconds = 604800 },
            new TimerOption { Label = "90 days", Seconds = 7776000 },
        };

        [ObservableProperty]
        public partial int SelectedSeconds { get; set; }

        public DisappearingMessagesViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
            SelectedSeconds = 0;
            UpdateSelection();
        }

        [RelayCommand]
        private void SelectTimer(TimerOption option)
        {
            SelectedSeconds = option.Seconds;
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            foreach (var opt in TimerOptions)
                opt.IsSelected = opt.Seconds == SelectedSeconds;
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            try
            {
                await _apiClient.PutVoidAsync("/api/users/me/privacy", new
                {
                    globalDisappearTimerSeconds = SelectedSeconds,
                });
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
            }
        }
    }

    public partial class TimerOption : ObservableObject
    {
        public string Label { get; set; } = string.Empty;
        public int Seconds { get; set; }

        [ObservableProperty]
        public partial bool IsSelected { get; set; }
    }
}
