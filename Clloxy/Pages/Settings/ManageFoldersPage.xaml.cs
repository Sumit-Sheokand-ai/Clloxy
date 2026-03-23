using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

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
