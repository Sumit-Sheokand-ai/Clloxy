using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings
{
    public partial class ChangePhonePage : ContentPage
    {
        public ChangePhonePage(ChangePhoneViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }
    }
}
