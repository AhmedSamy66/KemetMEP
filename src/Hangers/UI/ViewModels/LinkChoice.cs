using Hangers.Models;

namespace Hangers.UI.ViewModels
{
    /// <summary>A link in the window's list for the chosen category: the link and its name with the count, e.g. "MEP.rvt (1245 ducts)".</summary>
    internal sealed class LinkChoice
    {
        public LinkChoice(LinkItem link, string display)
        {
            Link = link;
            Display = display;
        }

        public LinkItem Link { get; private set; }
        public string Display { get; private set; }
    }
}
