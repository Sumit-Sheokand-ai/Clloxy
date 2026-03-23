using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class StatusAudiencePage : ContentPage
{
    public StatusAudiencePage(StatusAudienceViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is StatusAudienceViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
