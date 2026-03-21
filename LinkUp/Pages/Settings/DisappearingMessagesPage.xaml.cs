using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

public partial class DisappearingMessagesPage : ContentPage
{
    public DisappearingMessagesPage(DisappearingMessagesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
