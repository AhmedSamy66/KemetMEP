using System.Collections.Generic;

namespace MepWizard.UI.ViewModels
{
    /// <summary>One page of the left navigation: a title, a subtitle and its cards and headings, in order.</summary>
    internal sealed class SettingsPageViewModel
    {
        private readonly List<object> _items = new List<object>();

        public SettingsPageViewModel(string title, string subtitle)
        {
            Title = title;
            Subtitle = subtitle;
        }

        public string Title { get; }

        public string Subtitle { get; }

        /// <summary><see cref="SettingsCardViewModel"/> and <see cref="SettingsHeadingViewModel"/> items; the view picks a template by type.</summary>
        public IReadOnlyList<object> Items { get { return _items; } }

        public SettingsCardViewModel AddCard(string heading)
        {
            var card = new SettingsCardViewModel(heading);
            _items.Add(card);
            return card;
        }

        public void AddHeading(string text)
        {
            _items.Add(new SettingsHeadingViewModel(text));
        }
    }
}
