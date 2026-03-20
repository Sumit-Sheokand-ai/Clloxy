using LinkUp.Models;

namespace LinkUp.Controls
{
    public partial class MessageBubble : ContentView
    {
        public static readonly BindableProperty MessageProperty =
            BindableProperty.Create(nameof(Message), typeof(ChatMessage), typeof(MessageBubble));

        public ChatMessage? Message
        {
            get => (ChatMessage?)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public MessageBubble()
        {
            InitializeComponent();
        }
    }
}
