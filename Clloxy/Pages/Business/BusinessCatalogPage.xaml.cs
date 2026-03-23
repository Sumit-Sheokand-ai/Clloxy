namespace Clloxy.Pages.Business;

public partial class BusinessCatalogPage : ContentPage
{
    public BusinessCatalogPage(ViewModels.Business.BusinessCatalogViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ((ViewModels.Business.BusinessCatalogViewModel)BindingContext).LoadAsync();
    }
}
