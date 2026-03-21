using LinkUp.ViewModels.Auth;

namespace LinkUp.Pages.Auth;

public partial class TwoStepPage : ContentPage
{
    public TwoStepPage(TwoStepViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
