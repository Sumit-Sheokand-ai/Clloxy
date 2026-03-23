using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main
{
    public partial class ChatPage : ContentPage
    {
        private readonly ChatViewModel _vm;

        public ChatPage(ChatViewModel vm)
        {
            InitializeComponent();
            BindingContext = _vm = vm;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _vm.LoadMessagesCommand.ExecuteAsync(null);
        }
    }
}
