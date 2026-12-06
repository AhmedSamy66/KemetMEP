using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace MepWizard.Config
{
    /// <summary>
    /// The live settings. Everything else reads <see cref="General"/>, <see cref="Gizmo"/> and <see cref="Branch"/>;
    /// the settings window edits a copy and hands it to <see cref="Apply"/>.
    /// </summary>
    internal static class WizardConfig
    {
        // XmlSerializer ships with both .NET Framework (Revit 2024 and older) and .NET 8 (Revit 2025+), so no extra DLL
        // is needed. It is created lazily so a failure can never break the type initializer.
        private static XmlSerializer _serializer;
        private static XmlSerializer Serializer
        {
            get { return _serializer ?? (_serializer = new XmlSerializer(typeof(WizardSettings))); }
        }

        public static WizardSettings Current { get; private set; } = new WizardSettings();

        public static GeneralSettings General { get { return Current.General; } }
        public static GizmoSettings Gizmo { get { return Current.Gizmo; } }
        public static BranchSettings Branch { get { return Current.Branch; } }

        public static string Folder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MepWizard");
            }
        }

        public static string FilePath { get { return Path.Combine(Folder, "settings.xml"); } }

        /// <summary>Loads the settings file; creates it with the defaults on the first run.</summary>
        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    WizardSettings s = FromXml(File.ReadAllText(FilePath));
                    Current = Sanitize(s ?? new WizardSettings());
                }
                else
                {
                    Current = Sanitize(new WizardSettings());
                    Save();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MepWizard] WizardConfig.Load: " + ex.Message);
                Current = new WizardSettings();   // broken file -> defaults
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, ToXml(Current));
            }
            catch (Exception ex) { Debug.WriteLine("[MepWizard] WizardConfig.Save: " + ex.Message); }
        }

        /// <summary>Makes the given settings the live ones and persists them.</summary>
        public static void Apply(WizardSettings settings)
        {
            Current = Sanitize(Clone(settings));
            Save();
        }

        /// <summary>Independent deep copy (what the settings window edits).</summary>
        public static WizardSettings Clone(WizardSettings s)
        {
            return FromXml(ToXml(s));
        }

        private static string ToXml(WizardSettings s)
        {
            var sb = new StringBuilder();
            var ws = new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true };
            using (XmlWriter w = XmlWriter.Create(sb, ws)) Serializer.Serialize(w, s);
            return sb.ToString();
        }

        private static WizardSettings FromXml(string xml)
        {
            using (var r = new StringReader(xml)) return (WizardSettings)Serializer.Deserialize(r);
        }

        // ------------------------------------------------------------------ validation
        private static WizardSettings Sanitize(WizardSettings s)
        {
            var d = new WizardSettings();
            if (s.General == null) s.General = d.General;
            if (s.Gizmo == null) s.Gizmo = d.Gizmo;
            if (s.Branch == null) s.Branch = d.Branch;

            GeneralSettings g = s.General, dg = d.General;
            g.DefaultLengthMm = SettingLimits.DefaultLengthMm.Clamp(g.DefaultLengthMm, dg.DefaultLengthMm);
            g.MinLengthMm = SettingLimits.MinLengthMm.Clamp(g.MinLengthMm, dg.MinLengthMm);
            g.PickRadiusPx = SettingLimits.PickRadiusPx.Clamp(g.PickRadiusPx, dg.PickRadiusPx);
            g.GridSnapMm = SettingLimits.GridSnapMm.Clamp(g.GridSnapMm, dg.GridSnapMm);
            g.ElementSnapPx = SettingLimits.ElementSnapPx.Clamp(g.ElementSnapPx, dg.ElementSnapPx);
            g.ElementSnapLateralM = SettingLimits.ElementSnapLateralM.Clamp(g.ElementSnapLateralM, dg.ElementSnapLateralM);
            if (g.DarkRingColors == null || g.DarkRingColors.Length < 3) g.DarkRingColors = GeneralSettings.DefaultDarkColors();
            if (g.LightRingColors == null || g.LightRingColors.Length < 3) g.LightRingColors = GeneralSettings.DefaultLightColors();
            if (string.IsNullOrWhiteSpace(g.Theme)) g.Theme = "Auto";

            GizmoSettings z = s.Gizmo, dz = d.Gizmo;
            z.DefaultDrainSlopePercent = SettingLimits.DefaultDrainSlopePercent.Clamp(z.DefaultDrainSlopePercent, dz.DefaultDrainSlopePercent);
            z.GizmoRadiusPx = SettingLimits.GizmoRadiusPx.Clamp(z.GizmoRadiusPx, dz.GizmoRadiusPx);
            z.AngleStepDeg = SettingLimits.AngleStepDeg.Clamp(z.AngleStepDeg, dz.AngleStepDeg);
            z.MajorStepDeg = new ValueRange(z.AngleStepDeg, SettingLimits.MajorStepDeg.Max).Clamp(z.MajorStepDeg, dz.MajorStepDeg);

            BranchSettings b = s.Branch, db = d.Branch;
            b.DefaultDrainSlopePercent = SettingLimits.DefaultDrainSlopePercent.Clamp(b.DefaultDrainSlopePercent, db.DefaultDrainSlopePercent);
            b.RingScale = SettingLimits.RingScale.Clamp(b.RingScale, db.RingScale);
            b.SpokeLengthDiameters = SettingLimits.SpokeLengthDiameters.Clamp(b.SpokeLengthDiameters, db.SpokeLengthDiameters);
            b.MinRingPx = SettingLimits.MinRingPx.Clamp(b.MinRingPx, db.MinRingPx);
            b.LinePx = SettingLimits.LinePx.Clamp(b.LinePx, db.LinePx);

            return s;
        }
    }
}
