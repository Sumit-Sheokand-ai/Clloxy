using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class GlobalSearchPage : ContentPage
{
    public GlobalSearchPage(GlobalSearchViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
