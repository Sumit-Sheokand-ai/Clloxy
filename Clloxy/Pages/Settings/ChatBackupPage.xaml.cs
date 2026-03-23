using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings;

public partial class ChatBackupPage : ContentPage
{
    public ChatBackupPage(ChatBackupViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
