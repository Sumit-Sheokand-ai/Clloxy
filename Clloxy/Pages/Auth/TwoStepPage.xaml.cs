using Clloxy.ViewModels.Auth;

namespace Clloxy.Pages.Auth;

public partial class TwoStepPage : ContentPage
{
    public TwoStepPage(TwoStepViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
