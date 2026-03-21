using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

public partial class GlobalNotificationsPage : ContentPage
{
    public GlobalNotificationsPage(GlobalNotificationsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
