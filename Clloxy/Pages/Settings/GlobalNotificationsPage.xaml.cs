using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class GlobalNotificationsPage : ContentPage
{
    public GlobalNotificationsPage(GlobalNotificationsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
