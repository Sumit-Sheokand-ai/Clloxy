using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings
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
