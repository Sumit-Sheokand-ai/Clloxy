using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class DisappearingMessagesPage : ContentPage
{
    public DisappearingMessagesPage(DisappearingMessagesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
