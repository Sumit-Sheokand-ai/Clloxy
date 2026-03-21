using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class GifSearchPage : ContentPage
{
    public GifSearchPage(GifSearchViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
