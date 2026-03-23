using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;

namespace Clloxy.ViewModels.Chat
{
    public partial class ContextMenuViewModel : ObservableObject
    {
        private readonly ChatMessage _message;
        private readonly ChatViewModel _chat;

        [ObservableProperty] public partial bool CanEdit { get; set; }
        [ObservableProperty] public partial bool IsVoiceNote { get; set; }

        public ContextMenuViewModel(ChatMessage message, ChatViewModel chat)
        {
            _message = message;
            _chat = chat;
            CanEdit = message.IsSentByMe &&
                      (DateTime.UtcNow - message.Timestamp).TotalMinutes <= 15;
            IsVoiceNote = message.Type == MessageType.VoiceNote;
        }

        [RelayCommand]
        private async Task React(string emoji)
        {
            // Call chat.AddReaction when implemented
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Reply()
        {
            _chat.ReplyToMessage = _message;
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Edit()
        {
            _chat.EditingMessage = _message;
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Translate()
        {
            await _chat.TranslateMessageAsync(_message);
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Transcribe()
        {
            await _chat.TranscribeMessageAsync(_message);
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Forward()
        {
            await _chat.ForwardMessageAsync(_message);
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Star()
        {
            await _chat.StarMessageAsync(_message);
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Info()
        {
            await Shell.Current.GoToAsync("MessageInfo");
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task DeleteForEveryone()
        {
            await _chat.DeleteForEveryoneAsync(_message);
            await Shell.Current.Navigation.PopModalAsync();
        }
    }
}
