using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

public partial class ManageFoldersPage : ContentPage
{
    public ManageFoldersPage(ManageFoldersViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ManageFoldersViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
