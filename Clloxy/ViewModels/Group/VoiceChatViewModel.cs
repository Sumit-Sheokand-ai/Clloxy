using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Group;

public partial class VoiceChatParticipant : ObservableObject
{
    [ObservableProperty] string userId = string.Empty;
    [ObservableProperty] string displayName = string.Empty;
    [ObservableProperty] string? avatarUrl;
    [ObservableProperty] bool isMuted;
    [ObservableProperty] bool isSpeaking;
}

[QueryProperty(nameof(GroupId), "groupId")]
[QueryProperty(nameof(GroupName), "groupName")]
public partial class VoiceChatViewModel : ObservableObject
{
    private readonly IApiClient _api;
    private bool _hasJoined;

    [ObservableProperty] string groupId = string.Empty;
    [ObservableProperty] string groupName = string.Empty;
    [ObservableProperty] bool isMuted;
    [ObservableProperty] bool isLoading;

    public ObservableCollection<VoiceChatParticipant> Participants { get; } = new();
    public int ParticipantCount => Participants.Count;
    public string MuteLabel => IsMuted ? "🔇" : "🎙";

    partial void OnIsMutedChanged(bool value) => OnPropertyChanged(nameof(MuteLabel));

    public VoiceChatViewModel(IApiClient api)
    {
        _api = api;
    }

    public async Task JoinAsync()
    {
        if (_hasJoined || string.IsNullOrEmpty(GroupId)) return;
        _hasJoined = true;
        IsLoading = true;
        try
        {
            // Obtain LiveKit token for the persistent voice-chat room
            await _api.PostVoidAsync($"/api/groups/{GroupId}/voice-chat/start", new { });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally { IsLoading = false; }
    }

    public async Task LeaveAsync()
    {
        if (!_hasJoined) return;
        _hasJoined = false;
        try
        {
            await _api.PostVoidAsync($"/api/groups/{GroupId}/voice-chat/end", new { });
        }
        catch { /* ignore on leave */ }
    }

    [RelayCommand]
    void ToggleMute() => IsMuted = !IsMuted;

    [RelayCommand]
    async Task Leave() => await Shell.Current.GoToAsync("..");
}
