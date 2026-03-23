using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings;

public partial class AwayMessageViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] bool isEnabled;
    [ObservableProperty] string message = string.Empty;
    [ObservableProperty] string audience = "ALL";
    [ObservableProperty] bool isLoading;

    public bool IsNotLoading => !IsLoading;

    partial void OnIsLoadingChanged(bool value) => OnPropertyChanged(nameof(IsNotLoading));

    public AwayMessageViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Load()
    {
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<AwayMessageResponse>("/api/away-message");
            if (result is null) return;
            IsEnabled = result.IsEnabled;
            Message = result.Message;
            Audience = result.Audience;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task Save()
    {
        if (string.IsNullOrWhiteSpace(Message) && IsEnabled)
        {
            await Shell.Current.DisplayAlert("Error", "Please enter an away message.", "OK");
            return;
        }
        IsLoading = true;
        try
        {
            await _api.PutVoidAsync("/api/away-message", new
            {
                isEnabled = IsEnabled,
                message = Message,
                audience = Audience,
            });
            await Shell.Current.DisplayAlert("Saved", "Away message settings saved.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    private record AwayMessageResponse(bool IsEnabled, string Message, string Audience, object? Schedule);
}
