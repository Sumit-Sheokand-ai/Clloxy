using LinkUp.ViewModels.Call;

namespace LinkUp.Pages.Call;

public partial class CallsPage : ContentPage
{
    public CallsPage(CallsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is CallsViewModel vm)
            await vm.LoadAsync();
    }
}
