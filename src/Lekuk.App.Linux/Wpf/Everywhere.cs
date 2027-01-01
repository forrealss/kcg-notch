// Tanpa ruang nama, supaya terlihat juga oleh berkas yang tidak memakai System.Windows.
public static class EverywhereNames
{
    extension(Dispatcher)
    {
        public static Dispatcher CurrentDispatcher => Dispatcher.UIThread;
    }
    extension(Dispatcher d)
    {
        public void BeginInvoke(Action work) => d.Post(work, DispatcherPriority.Normal);
        public void BeginInvoke(Action work, DispatcherPriority when) => d.Post(work, when);
        public void BeginInvoke(DispatcherPriority when, Action work) => d.Post(work, when);
    }
    extension(DispatcherPriority) { public static DispatcherPriority ContextIdle => DispatcherPriority.ContextIdle; public static DispatcherPriority DataBind => DispatcherPriority.Render; }

    extension(Bitmap image)
    {
        public double Width => image.Size.Width;
        public double Height => image.Size.Height;
        public void Freeze() { }
    }

    extension(ImageBrush brush) { public Bitmap? ImageSource { get => brush.Source as Bitmap; set => brush.Source = value; } }
    extension(ImageBrush) { public static AvaloniaProperty ImageSourceProperty => ImageBrush.SourceProperty; }

    extension(AutomationPeer peer)
    {
        public void RaiseNotificationEvent(System.Windows.Automation.AutomationNotificationKind kind, System.Windows.Automation.AutomationNotificationProcessing how, string text, string id) { }
    }
}
