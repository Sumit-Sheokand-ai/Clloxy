using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class PrivacyCheckupPage : ContentPage
{
    public PrivacyCheckupPage(PrivacyCheckupViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is PrivacyCheckupViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
