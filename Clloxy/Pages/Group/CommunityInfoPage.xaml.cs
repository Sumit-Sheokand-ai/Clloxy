using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group;

public partial class CommunityInfoPage : ContentPage
{
    public CommunityInfoPage(CommunityInfoViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is CommunityInfoViewModel vm)
            await vm.LoadAsync();
    }
}
