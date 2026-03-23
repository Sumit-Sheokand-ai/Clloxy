using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main
{
    public partial class ContextMenuSheet : ContentPage
    {
        public ContextMenuSheet(ContextMenuViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        private async void OnBackgroundTapped(object sender, TappedEventArgs e)
        {
            await Shell.Current.Navigation.PopModalAsync();
        }
    }
}
