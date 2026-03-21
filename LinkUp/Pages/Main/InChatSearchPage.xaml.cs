using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main
{
    public partial class InChatSearchPage : ContentPage
    {
        public InChatSearchPage(InChatSearchViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            SearchEntry.Focus();
        }
    }
}
