using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings
{
    public partial class AccountInfoPage : ContentPage
    {
        public AccountInfoPage(AccountInfoViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (BindingContext is AccountInfoViewModel vm)
                vm.LoadAsync();
        }
    }
}
