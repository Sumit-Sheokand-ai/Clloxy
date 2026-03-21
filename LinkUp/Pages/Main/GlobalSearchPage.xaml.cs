using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class GlobalSearchPage : ContentPage
{
    public GlobalSearchPage(GlobalSearchViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
