using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings;

public partial class ChatBackupPage : ContentPage
{
    public ChatBackupPage(ChatBackupViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
