using Clloxy.ViewModels.Status;

namespace Clloxy.Pages.Status;

public partial class StatusViewerPage : ContentPage
{
    public StatusViewerPage(StatusViewerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
