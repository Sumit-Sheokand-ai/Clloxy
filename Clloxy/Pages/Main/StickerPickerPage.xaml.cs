using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class StickerPickerPage : ContentPage
{
    public StickerPickerPage(StickerPickerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is StickerPickerViewModel vm)
            await vm.LoadAsync();
    }
}
