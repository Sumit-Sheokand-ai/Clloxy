using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class PrivacySettingsPage : ContentPage
{
    public PrivacySettingsPage(PrivacySettingsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is PrivacySettingsViewModel vm)
            await vm.LoadAsync();
    }
}
