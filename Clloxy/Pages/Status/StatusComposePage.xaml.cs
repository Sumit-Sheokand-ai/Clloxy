using Clloxy.ViewModels.Status;

namespace Clloxy.Pages.Status;

public partial class StatusComposePage : ContentPage
{
    public StatusComposePage(StatusComposeViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
