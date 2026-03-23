using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group;

public partial class CommunityListPage : ContentPage
{
    public CommunityListPage(CommunityListViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is CommunityListViewModel vm)
            await vm.LoadAsync();
    }
}
