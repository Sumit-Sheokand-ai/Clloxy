using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main
{
    public partial class ConversationListPage : ContentPage
    {
        private readonly ConversationListViewModel _vm;

        public ConversationListPage(ConversationListViewModel vm)
        {
            InitializeComponent();
            BindingContext = _vm = vm;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _vm.LoadConversationsCommand.ExecuteAsync(null);
        }
    }
}
