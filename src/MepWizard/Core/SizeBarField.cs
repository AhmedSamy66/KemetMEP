using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MepWizard.Core
{
    /// <summary>One value shown in the size bar (Diameter, or Width and Height).</summary>
    internal class SizeBarField
    {
        public string Label;     // "Diameter", "Width", "Height"
        public string[] Texts;   // the sizes as shown, largest first
        public int Selected;     // index in Texts: the size that is selected now
    }
}
