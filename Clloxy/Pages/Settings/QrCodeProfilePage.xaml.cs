using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class QrCodeProfilePage : ContentPage
{
    public QrCodeProfilePage(QrCodeProfileViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is QrCodeProfileViewModel vm)
            await vm.GenerateQrAsync();
    }
}
