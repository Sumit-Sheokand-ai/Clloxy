using Clloxy.Models;

namespace Clloxy.Pages.Main
{
    public partial class MessageInfoPage : ContentPage
    {
        public MessageInfoPage()
        {
            InitializeComponent();
        }

        public void LoadMessage(ChatMessage message)
        {
            MessagePreviewLabel.Text = message.DecryptedText;
            SentTimeLabel.Text = message.Timestamp.ToString("MMM dd, HH:mm");
            DeliveredTimeLabel.Text = message.Status >= MessageStatus.Delivered
                ? message.Timestamp.AddSeconds(2).ToString("MMM dd, HH:mm")
                : "—";
            ReadTimeLabel.Text = message.Status == MessageStatus.Read
                ? message.Timestamp.AddSeconds(5).ToString("MMM dd, HH:mm")
                : "—";
        }
    }
}
