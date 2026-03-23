using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Group
{
    public partial class CreateCommunityViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty] public partial string Name { get; set; } = string.Empty;
        [ObservableProperty] public partial string Description { get; set; } = string.Empty;

        public CreateCommunityViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [RelayCommand]
        private async Task CreateAsync()
        {
            if (string.IsNullOrWhiteSpace(Name)) return;
            try
            {
                var response = await _apiClient.PostDataAsync<CreateResponse>("/api/communities", new
                {
                    name = Name,
                    description = string.IsNullOrWhiteSpace(Description) ? null : Description,
                });
                if (response?.CommunityId != null)
                    await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
            }
        }

        private class CreateResponse
        {
            public string? CommunityId { get; set; }
        }
    }
}
