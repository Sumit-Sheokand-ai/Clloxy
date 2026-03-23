using Clloxy.ViewModels.Auth;

namespace Clloxy.Pages.Auth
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
