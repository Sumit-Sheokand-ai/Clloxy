using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings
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
