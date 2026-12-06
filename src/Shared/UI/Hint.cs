using System.Windows;

namespace KemetUI
{
    /// <summary>
    /// Grey hint text shown inside an empty TextBox: &lt;TextBox k:Hint.Text="Parameter name"/&gt;.
    /// The TextBox style of the design system draws it.
    /// </summary>
    internal static class Hint
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
            "Text", typeof(string), typeof(Hint), new PropertyMetadata(string.Empty));

        public static string GetText(DependencyObject element)
        {
            return (string)element.GetValue(TextProperty);
        }

        public static void SetText(DependencyObject element, string value)
        {
            element.SetValue(TextProperty, value);
        }
    }
}
