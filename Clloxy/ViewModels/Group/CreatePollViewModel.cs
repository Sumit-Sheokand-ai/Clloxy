using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Group
{
    [QueryProperty(nameof(GroupId), "GroupId")]
    public partial class CreatePollViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial string GroupId { get; set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanCreate))]
        public partial string Question { get; set; } = string.Empty;

        [ObservableProperty]
        public partial ObservableCollection<string> Options { get; set; } = new() { "", "" };

        [ObservableProperty]
        public partial bool AllowMultiple { get; set; }

        [ObservableProperty]
        public partial bool IsBusy { get; set; }

        public bool CanCreate => !string.IsNullOrWhiteSpace(Question) && Options.Count >= 2 && !IsBusy;

        public CreatePollViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private void AddOption()
        {
            if (Options.Count < 12)
                Options.Add(string.Empty);
        }

        [RelayCommand]
        private async Task CreatePollAsync()
        {
            IsBusy = true;
            try
            {
                var opts = Options.Where(o => !string.IsNullOrWhiteSpace(o))
                    .Select((text, i) => new { id = Guid.NewGuid().ToString(), text })
                    .ToList();

                await _apiClient.PostAsync<object>($"/api/groups/{GroupId}/polls", new
                {
                    question = Question,
                    options = opts,
                    allowMultiple = AllowMultiple,
                });
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CreatePoll] Error: {ex.Message}");
            }
            finally { IsBusy = false; }
        }
    }
}
