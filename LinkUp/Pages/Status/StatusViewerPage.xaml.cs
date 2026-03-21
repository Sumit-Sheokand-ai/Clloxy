using LinkUp.ViewModels.Status;

namespace LinkUp.Pages.Status;

public partial class StatusViewerPage : ContentPage
{
    public StatusViewerPage(StatusViewerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
