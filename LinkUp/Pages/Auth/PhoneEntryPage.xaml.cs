using LinkUp.ViewModels.Auth;

namespace LinkUp.Pages.Auth
{
    public partial class PhoneEntryPage : ContentPage
    {
        public PhoneEntryPage(PhoneEntryViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }
    }
}
