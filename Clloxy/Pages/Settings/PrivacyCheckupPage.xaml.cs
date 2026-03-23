using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class PrivacyCheckupPage : ContentPage
{
    public PrivacyCheckupPage(PrivacyCheckupViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
