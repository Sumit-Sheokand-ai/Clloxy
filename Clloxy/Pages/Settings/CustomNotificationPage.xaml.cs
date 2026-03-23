using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class CustomNotificationPage : ContentPage
{
    public CustomNotificationPage(CustomNotificationViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
