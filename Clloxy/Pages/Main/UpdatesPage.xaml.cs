using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class UpdatesPage : ContentPage
{
    public UpdatesPage(UpdatesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is UpdatesViewModel vm)
            await vm.LoadAsync();
    }
}
