using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KemetKit
{
    /// <summary>
    /// The picture of a built-in family for the window, read from the embedded .rfa without Revit and without touching the project:
    /// the preview Revit saves inside every family file (the one the Open dialog shows). Families\&lt;name&gt;.png next to the .rfa,
    /// when there is one, wins: a clearer picture made by hand.
    /// </summary>
    internal static class BuiltInFamilyPreview
    {
        private const string PictureExtension = ".png";
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] PngEnd = { 0x49, 0x45, 0x4E, 0x44 };   // "IEND" chunk type, followed by a 4-byte CRC

        /// <summary>The picture, or null when there is none (the window then shows an empty frame).</summary>
        public static ImageSource Load(string familyName)
        {
            try
            {
                byte[] picture = ReadEmbeddedPicture(familyName) ?? FindPreviewInFamilyFile(BuiltInFamilyLoader.ReadEmbeddedFile(familyName));
                return picture == null ? null : Decode(picture);
            }
            catch (Exception ex) when (ex is IOException || ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException)
            {
                return null;   // a missing picture must never stop the window from opening
            }
        }

        private static byte[] ReadEmbeddedPicture(string familyName)
        {
            using (Stream stream = typeof(BuiltInFamilyPreview).Assembly
                .GetManifestResourceStream(BuiltInFamilyLoader.ResourcePrefix + familyName + PictureExtension))
            {
                if (stream == null) return null;
                using (MemoryStream buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    return buffer.ToArray();
                }
            }
        }

        /// <summary>The first PNG stored in the family file (Revit keeps its preview as a plain PNG inside the file).</summary>
        private static byte[] FindPreviewInFamilyFile(byte[] familyFile)
        {
            if (familyFile == null) return null;

            int start = IndexOf(familyFile, PngSignature, 0);
            if (start < 0) return null;
            int end = IndexOf(familyFile, PngEnd, start);
            if (end < 0) return null;

            int length = end + PngEnd.Length + 4 - start;   // up to and including the CRC of the IEND chunk
            if (start + length > familyFile.Length) return null;

            byte[] picture = new byte[length];
            Buffer.BlockCopy(familyFile, start, picture, 0, length);
            return picture;
        }

        private static ImageSource Decode(byte[] picture)
        {
            BitmapImage image = new BitmapImage();
            using (MemoryStream stream = new MemoryStream(picture))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }

        private static int IndexOf(byte[] data, byte[] pattern, int from)
        {
            for (int i = from; i <= data.Length - pattern.Length; i++)
            {
                int j = 0;
                while (j < pattern.Length && data[i + j] == pattern[j]) j++;
                if (j == pattern.Length) return i;
            }
            return -1;
        }
    }
}
