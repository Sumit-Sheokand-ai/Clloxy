using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group;

public partial class VoiceChatPage : ContentPage
{
    public VoiceChatPage(VoiceChatViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is VoiceChatViewModel vm)
            await vm.JoinAsync();
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        if (BindingContext is VoiceChatViewModel vm)
            await vm.LeaveAsync();
    }
}
