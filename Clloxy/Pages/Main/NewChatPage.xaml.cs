using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main
{
    public partial class NewChatPage : ContentPage
    {
        public NewChatPage(NewChatViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (BindingContext is NewChatViewModel vm)
                vm.LoadContactsCommand.Execute(null);
        }
    }
}
