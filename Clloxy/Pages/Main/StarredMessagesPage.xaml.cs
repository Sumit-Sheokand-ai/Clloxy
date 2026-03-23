using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class StarredMessagesPage : ContentPage
{
    public StarredMessagesPage(StarredMessagesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is StarredMessagesViewModel vm)
            await vm.LoadAsync();
    }
}
