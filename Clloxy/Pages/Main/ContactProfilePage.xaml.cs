using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class ContactProfilePage : ContentPage
{
    public ContactProfilePage(ContactProfileViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ContactProfileViewModel vm)
            await vm.LoadAsync();
    }
}
