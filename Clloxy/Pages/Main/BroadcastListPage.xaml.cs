using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class BroadcastListPage : ContentPage
{
    public BroadcastListPage(BroadcastListViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is BroadcastListViewModel vm)
            await vm.LoadAsync();
    }
}
