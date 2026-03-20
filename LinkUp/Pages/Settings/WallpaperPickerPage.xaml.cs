using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings
{
    public partial class WallpaperPickerPage : ContentPage
    {
        public WallpaperPickerPage(WallpaperPickerViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }
    }
}
