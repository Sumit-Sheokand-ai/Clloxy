using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings
{
    public partial class YouPage : ContentPage
    {
        public YouPage(YouViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            ((YouViewModel)BindingContext).LoadProfileCommand.Execute(null);
        }
    }
}
