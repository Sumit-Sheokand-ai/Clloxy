using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings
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
