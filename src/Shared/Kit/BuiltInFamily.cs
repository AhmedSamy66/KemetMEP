using System.Windows.Media;

namespace KemetKit
{
    /// <summary>A family that ships inside the add-in, as the window lists it: its name and its picture.</summary>
    internal sealed class BuiltInFamily
    {
        public BuiltInFamily(string name)
        {
            Name = name;
            Preview = BuiltInFamilyPreview.Load(name);
        }

        /// <summary>Family name in the project = file name of the embedded .rfa.</summary>
        public string Name { get; private set; }

        /// <summary>Null when the family file has no picture.</summary>
        public ImageSource Preview { get; private set; }
    }
}
