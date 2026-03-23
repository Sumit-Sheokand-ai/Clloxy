using LinkUp.ViewModels.Channel;

namespace LinkUp.Pages.Main;

public partial class StarredChannelUpdatesPage : ContentPage
{
    public StarredChannelUpdatesPage(StarredChannelUpdatesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is StarredChannelUpdatesViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
