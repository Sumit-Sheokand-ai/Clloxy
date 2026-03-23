using CommunityToolkit.Maui.Alerts;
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

        // Fix 5: React shows a placeholder toast instead of silently no-oping
        [RelayCommand]
        private async Task React(string emoji)
        {
            try
            {
                // TODO: implement _chat.AddReactionAsync when reaction feature is built
                await Toast.Make($"Reaction {emoji} (coming soon)").Show();
            }
            catch (Exception ex) { _chat.ErrorMessage = ex.Message; }
            await Shell.Current.Navigation.PopModalAsync();
        }

        // Fix 1: try/catch around every command body; on exception set ErrorMessage then still pop
        [RelayCommand]
        private async Task Reply()
        {
            try
            {
                _chat.ReplyToMessage = _message;
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Edit()
        {
            try
            {
                _chat.EditingMessage = _message;
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Translate()
        {
            try
            {
                await _chat.TranslateMessageAsync(_message);
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Transcribe()
        {
            try
            {
                await _chat.TranscribeMessageAsync(_message);
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Forward()
        {
            try
            {
                await _chat.ForwardMessageAsync(_message);
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }

        [RelayCommand]
        private async Task Star()
        {
            try
            {
                await _chat.StarMessageAsync(_message);
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }

        // Fix 3: pop modal FIRST, then navigate
        [RelayCommand]
        private async Task Info()
        {
            await Shell.Current.Navigation.PopModalAsync();
            await Shell.Current.GoToAsync("MessageInfo", new Dictionary<string, object> { ["messageId"] = _message.Id });
        }

        [RelayCommand]
        private async Task DeleteForEveryone()
        {
            try
            {
                await _chat.DeleteForEveryoneAsync(_message);
            }
            catch (Exception ex)
            {
                _chat.ErrorMessage = ex.Message;
            }
            await Shell.Current.Navigation.PopModalAsync();
        }
    }
}
