using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class ChannelListPage : ContentPage
{
    public ChannelListPage(ChannelListViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ChannelListViewModel vm)
            await vm.LoadAsync();
    }
}
