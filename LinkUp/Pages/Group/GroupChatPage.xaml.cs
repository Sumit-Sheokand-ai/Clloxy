using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group
{
    public partial class GroupChatPage : ContentPage
    {
        private readonly GroupChatViewModel _vm;

        public GroupChatPage(GroupChatViewModel vm)
        {
            InitializeComponent();
            _vm = vm;
            BindingContext = vm;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _vm.LoadMessagesAsync();
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
        }
    }
}
