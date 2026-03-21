using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

public partial class CustomNotificationPage : ContentPage
{
    public CustomNotificationPage(CustomNotificationViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
