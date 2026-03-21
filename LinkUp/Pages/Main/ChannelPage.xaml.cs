using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class ChannelPage : ContentPage
{
    public ChannelPage(ChannelViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ChannelViewModel vm)
            await vm.LoadAsync();
    }
}
