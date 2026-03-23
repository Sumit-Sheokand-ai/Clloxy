using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Models;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Business
{
    public partial class BusinessCatalogViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;

        [ObservableProperty]
        public partial ObservableCollection<ProductDto> Products { get; set; } = new();

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        public BusinessCatalogViewModel(IApiClient apiClient) => _apiClient = apiClient;

        public async Task LoadAsync()
        {
            IsLoading = true;
            ErrorMessage = null;
            try
            {
                var catalog = await _apiClient.GetDataAsync<BusinessCatalogDto>("/api/catalog/my");
                Products = new ObservableCollection<ProductDto>(catalog?.Products ?? []);
            }
            catch (Exception ex) { ErrorMessage = ex.Message; }
            finally { IsLoading = false; }
        }

        [RelayCommand]
        private async Task AddProduct()
        {
            var name = await Shell.Current.DisplayPromptAsync("Add Product", "Product name:");
            if (string.IsNullOrEmpty(name)) return;
            try
            {
                await _apiClient.PostVoidAsync("/api/catalog/products", new { name });
                await LoadAsync();
            }
            catch (Exception ex) { ErrorMessage = ex.Message; }
        }

        [RelayCommand]
        private async Task ProductOptions(ProductDto product)
        {
            var action = await Shell.Current.DisplayActionSheetAsync(product.Name, "Cancel", "Delete");
            if (action == "Delete")
            {
                try
                {
                    await _apiClient.DeleteVoidAsync($"/api/catalog/products/{product.Id}");
                    await LoadAsync();
                }
                catch (Exception ex) { ErrorMessage = ex.Message; }
            }
        }
    }
}
