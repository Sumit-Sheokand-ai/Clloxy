using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group;

public partial class GroupInfoPage : ContentPage
{
    public GroupInfoPage(GroupInfoViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is GroupInfoViewModel vm)
            await vm.LoadAsync();
    }
}
