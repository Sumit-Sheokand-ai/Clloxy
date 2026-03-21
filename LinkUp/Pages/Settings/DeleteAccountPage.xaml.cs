using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings
{
    public partial class DeleteAccountPage : ContentPage
    {
        public DeleteAccountPage(DeleteAccountViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }
    }
}
