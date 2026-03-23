using Clloxy.ViewModels.Status;

namespace Clloxy.Pages.Status;

public partial class StatusFeedPage : ContentPage
{
    public StatusFeedPage(StatusFeedViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is StatusFeedViewModel vm)
            await vm.LoadAsync();
    }
}
