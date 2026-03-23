using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class KeptMessagesPage : ContentPage
{
    public KeptMessagesPage(KeptMessagesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is KeptMessagesViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
