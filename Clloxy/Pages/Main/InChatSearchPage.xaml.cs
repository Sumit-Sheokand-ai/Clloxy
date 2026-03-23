using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main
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
