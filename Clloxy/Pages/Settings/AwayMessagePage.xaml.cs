using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class AwayMessagePage : ContentPage
{
    public AwayMessagePage(AwayMessageViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is AwayMessageViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
