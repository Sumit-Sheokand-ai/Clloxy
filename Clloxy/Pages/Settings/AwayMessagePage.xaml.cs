using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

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
