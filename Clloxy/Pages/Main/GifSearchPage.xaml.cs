using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class GifSearchPage : ContentPage
{
    public GifSearchPage(GifSearchViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
