using Clloxy.ViewModels.Call;

namespace Clloxy.Pages.Call;

public partial class GroupCallPage : ContentPage
{
    public GroupCallPage(GroupCallViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is GroupCallViewModel vm)
            await vm.JoinAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (BindingContext is GroupCallViewModel vm)
            vm.Dispose();
    }
}
