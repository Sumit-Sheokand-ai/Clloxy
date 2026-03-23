using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

public partial class QuickRepliesPage : ContentPage
{
    public QuickRepliesPage(QuickRepliesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is QuickRepliesViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
