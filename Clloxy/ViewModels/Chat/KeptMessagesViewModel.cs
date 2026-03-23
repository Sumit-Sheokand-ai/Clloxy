using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat;

public partial class KeptMessageItem : ObservableObject
{
    [ObservableProperty] string messageId = string.Empty;
    [ObservableProperty] string senderId = string.Empty;
    [ObservableProperty] string senderName = string.Empty;
    [ObservableProperty] string preview = string.Empty;
    [ObservableProperty] DateTime keptAt;
    [ObservableProperty] string ciphertextBase64 = string.Empty;
}

public partial class KeptMessagesViewModel : ObservableObject
{
    private readonly IApiClient _api;

    [ObservableProperty] bool isLoading;
    public ObservableCollection<KeptMessageItem> KeptMessages { get; } = new();

    public KeptMessagesViewModel(IApiClient api)
    {
        _api = api;
    }

    [RelayCommand]
    async Task Load()
    {
        IsLoading = true;
        try
        {
            var result = await _api.GetDataAsync<KeptMessagesResponse>("/api/messages/kept");
            if (result?.Messages is null) return;

            KeptMessages.Clear();
            foreach (var m in result.Messages)
            {
                KeptMessages.Add(new KeptMessageItem
                {
                    MessageId = m.MessageId,
                    SenderId = m.SenderId,
                    SenderName = m.SenderId,
                    Preview = "[encrypted message]",
                    KeptAt = m.KeptAt,
                    CiphertextBase64 = m.Ciphertext,
                });
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    async Task Unkeep(string messageId)
    {
        bool confirm = await Shell.Current.DisplayAlert(
            "Unkeep Message",
            "This message may disappear again after you unkeep it.",
            "Unkeep", "Cancel");
        if (!confirm) return;

        try
        {
            await _api.DeleteVoidAsync($"/api/messages/{messageId}/keep");
            var item = KeptMessages.FirstOrDefault(m => m.MessageId == messageId);
            if (item != null) KeptMessages.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private record KeptMessagesResponse(List<KeptMessageDto> Messages);
    private record KeptMessageDto(string MessageId, string SenderId, string Ciphertext, DateTime KeptAt, DateTime ServerTimestamp);
}
