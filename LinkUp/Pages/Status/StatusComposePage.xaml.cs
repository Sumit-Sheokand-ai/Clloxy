using LinkUp.ViewModels.Status;

namespace LinkUp.Pages.Status;

public partial class StatusComposePage : ContentPage
{
    public StatusComposePage(StatusComposeViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
