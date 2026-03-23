using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings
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
