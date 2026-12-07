using System;
using System.Collections.Generic;
using System.Windows.Input;
using MepWizard.Config;

namespace MepWizard.UI.ViewModels
{
    /// <summary>
    /// Builds the pages of the settings window from a working copy of the settings. Every row reads and writes that copy
    /// directly; nothing reaches the live settings before Apply / OK.
    /// </summary>
    internal sealed class SettingsPageBuilder
    {
        public const string PageGeneral = "General";
        public const string PageGizmo = "Gizmo";
        public const string PageBranch = "Branch";
        public const string PageAppearance = "Appearance";
        public const string PageAdvanced = "Advanced";
        public const string PageInfo = "Info";

        private const string UnitMillimetre = "mm";
        private const string UnitPixel = "px";
        private const string UnitMetre = "m";
        private const string UnitPercent = "%";
        private const string UnitDegree = "deg";
        private const string UnitFactor = "x";

        private static readonly string[] ViewThemeChoices = { "Auto", "Light", "Dark" };
        private static readonly string[] RingNames = { "Cross-section ring", "Vertical half ring", "Horizontal half ring" };

        private readonly WizardSettings _work;
        private readonly ChoiceSettingViewModel _windowTheme;
        private readonly ICommand _openSettingsFolder;

        /// <param name="work">The copy the window edits.</param>
        /// <param name="windowTheme">Row for the theme of every Kemet MEP window (kept by the caller, so Reset does not touch it).</param>
        /// <param name="openSettingsFolder">Command of the "Open folder" button.</param>
        public SettingsPageBuilder(WizardSettings work, ChoiceSettingViewModel windowTheme, ICommand openSettingsFolder)
        {
            _work = work;
            _windowTheme = windowTheme;
            _openSettingsFolder = openSettingsFolder;
        }

        public IReadOnlyList<SettingsPageViewModel> BuildAll()
        {
            return new[] { BuildGeneral(), BuildGizmo(), BuildBranch(), BuildAppearance(), BuildAdvanced(), BuildInfo() };
        }

        // ================================================================ pages
        private SettingsPageViewModel BuildGeneral()
        {
            GeneralSettings g = _work.General;
            var page = new SettingsPageViewModel(PageGeneral, "Options shared by the Gizmo and Branch tools.");

            SettingsCardViewModel mode = page.AddCard("Mode");
            mode.Add(new ToggleSettingViewModel("Drain mode",
                "Off = Normal: directions follow the element cross section. On = Drain (pipes only): true horizontal " +
                "and vertical directions, and horizontal directions get a drain slope (see the Gizmo and Branch pages). " +
                "Applies to Branch and Gizmo.",
                () => g.DrainMode, v => g.DrainMode = v));

            SettingsCardViewModel length = page.AddCard("Length");
            length.Add(new NumberSettingViewModel("Default length", "Length of a new element before you move the mouse or type a number.",
                SettingLimits.DefaultLengthMm, 1, UnitMillimetre, () => g.DefaultLengthMm, v => g.DefaultLengthMm = v, false));
            length.Add(new NumberSettingViewModel("Minimum length", "A new element is never shorter than this.",
                SettingLimits.MinLengthMm, 1, UnitMillimetre, () => g.MinLengthMm, v => g.MinLengthMm = v, false));

            SettingsCardViewModel pick = page.AddCard("Picking");
            pick.Add(new NumberSettingViewModel("Pick radius", "How close the mouse must be to a tick or line to highlight it.",
                SettingLimits.PickRadiusPx, 1, UnitPixel, () => g.PickRadiusPx, v => g.PickRadiusPx = v, true));

            SettingsCardViewModel snap = page.AddCard("Snapping");
            ToggleSettingViewModel gridToggle = snap.Add(new ToggleSettingViewModel("Snap to grid",
                "Round the length to a multiple of the grid size.", () => g.SnapToGrid, v => g.SnapToGrid = v));
            NumberSettingViewModel gridSize = snap.Add(new NumberSettingViewModel("Grid size", null,
                SettingLimits.GridSnapMm, 1, UnitMillimetre, () => g.GridSnapMm, v => g.GridSnapMm = v, false));
            gridToggle.Controls(gridSize);

            ToggleSettingViewModel elementToggle = snap.Add(new ToggleSettingViewModel("Snap to element ends",
                "Align with the ends of nearby elements and with their elevation.", () => g.SnapToElements, v => g.SnapToElements = v));
            NumberSettingViewModel snapDistance = snap.Add(new NumberSettingViewModel("Snap distance",
                "How close (on screen) the length must be before it snaps.",
                SettingLimits.ElementSnapPx, 1, UnitPixel, () => g.ElementSnapPx, v => g.ElementSnapPx = v, true));
            NumberSettingViewModel searchDistance = snap.Add(new NumberSettingViewModel("Search distance",
                "Only element ends this close to the direction line are considered.",
                SettingLimits.ElementSnapLateralM, 1, UnitMetre, () => g.ElementSnapLateralM, v => g.ElementSnapLateralM = v, false));
            elementToggle.Controls(snapDistance, searchDistance);

            return page;
        }

        private SettingsPageViewModel BuildGizmo()
        {
            GizmoSettings z = _work.Gizmo;
            var page = new SettingsPageViewModel(PageGizmo, "The angle protractor shown at the free connectors of the selected elements.");

            SettingsCardViewModel startup = page.AddCard("Startup");
            startup.Add(new ToggleSettingViewModel("Gizmo ON when Revit starts",
                "The state of the Gizmo when Revit opens. The Gizmo button in the ribbon still switches it on and off " +
                "during the session; this only sets how it starts.",
                () => z.EnabledAtStartup, v => z.EnabledAtStartup = v));

            SettingsCardViewModel create = page.AddCard("New element");
            create.Add(new ToggleSettingViewModel("Select the new element",
                "Select the new element after it is created (the gizmo then moves to it).",
                () => z.SelectNewElement, v => z.SelectNewElement = v));

            SettingsCardViewModel drain = page.AddCard("Drain mode");
            drain.Add(new NumberSettingViewModel("Default drain slope",
                "The slope of the horizontal directions (1 = 1 %). The Gizmo first takes the slope of the nearest pipe on the " +
                "same line whose slope is between 0 % and 10 %; this value is only used when there is no such pipe.",
                SettingLimits.DefaultDrainSlopePercent, 0.1, UnitPercent,
                () => z.DefaultDrainSlopePercent, v => z.DefaultDrainSlopePercent = v, true));
            drain.Add(new ToggleSettingViewModel("Respect the drain slope",
                "In Drain mode, show only the half of the gizmo that matches the pipe slope: the upper half at the high " +
                "end of a sloped pipe, the lower half at the low end. Vertical and flat pipes are not affected.",
                () => z.RespectDrainSlope, v => z.RespectDrainSlope = v));

            SettingsCardViewModel look = page.AddCard("Appearance");
            look.Add(new NumberSettingViewModel("Size on screen", "Radius of the protractor in pixels.",
                SettingLimits.GizmoRadiusPx, 5, UnitPixel, () => z.GizmoRadiusPx, v => z.GizmoRadiusPx = v, true));
            look.Add(new NumberSettingViewModel("Angle step", "Angle between two ticks.",
                SettingLimits.AngleStepDeg, 5, UnitDegree, () => z.AngleStepDeg, v => z.AngleStepDeg = v, true));
            look.Add(new NumberSettingViewModel("Major tick every", "Longer tick every N degrees.",
                SettingLimits.MajorStepDeg, 5, UnitDegree, () => z.MajorStepDeg, v => z.MajorStepDeg = v, true));

            return page;
        }

        private SettingsPageViewModel BuildBranch()
        {
            BranchSettings b = _work.Branch;
            var page = new SettingsPageViewModel(PageBranch, "The radial gizmo shown on the element you picked.");

            SettingsCardViewModel drain = page.AddCard("Drain mode");
            drain.Add(new NumberSettingViewModel("Default drain slope",
                "The slope the sloped lines start with in Drain mode (1 = 1 %). You can change it for a single branch in the size bar.",
                SettingLimits.DefaultDrainSlopePercent, 0.1, UnitPercent,
                () => b.DefaultDrainSlopePercent, v => b.DefaultDrainSlopePercent = v, true));

            SettingsCardViewModel sizeBar = page.AddCard("Size bar");
            sizeBar.Add(new ToggleSettingViewModel("Show the size bar",
                "When you pick an element, a bar at the top of the view lets you choose the size of the new branch: " +
                "Diameter for a pipe (its size and all smaller ones) or a round duct, Width and Height for a rectangular duct " +
                "or a cable tray (all sizes). Pick a size in a drop-down, or click a value and type one (the nearest size is " +
                "selected when you press Enter), or press + / - (Tab switches between the values), or scroll the mouse " +
                "wheel over a drop-down. In Drain mode a pipe also gets a Slope value (the slopes of the project's pipe settings, " +
                "starting at the default drain slope above). The bar disappears once you choose a direction.",
                () => b.ShowSizePicker, v => b.ShowSizePicker = v));

            SettingsCardViewModel create = page.AddCard("New element");
            create.Add(new ToggleSettingViewModel("Select the new element", "Select the new branch after it is created.",
                () => b.SelectNewElement, v => b.SelectNewElement = v));

            SettingsCardViewModel pick = page.AddCard("Picking");
            pick.Add(new ToggleSettingViewModel("Select the picked element",
                "Revit orbits (Shift + middle-drag) around the selected element, so the 3D view pivots around the " +
                "element you picked instead of the middle of the model.",
                () => b.SelectPickedElement, v => b.SelectPickedElement = v));

            SettingsCardViewModel look = page.AddCard("Appearance");
            look.Add(new NumberSettingViewModel("Ring size", "Ring radius as a multiple of the element radius.",
                SettingLimits.RingScale, 0.05, UnitFactor, () => b.RingScale, v => b.RingScale = v, true));
            look.Add(new NumberSettingViewModel("Line length", "Length of every direction line as a multiple of the element diameter.",
                SettingLimits.SpokeLengthDiameters, 0.1, UnitFactor, () => b.SpokeLengthDiameters, v => b.SpokeLengthDiameters = v, true));
            look.Add(new NumberSettingViewModel("Minimum ring size", "Smallest ring radius on screen, so small elements stay easy to hover.",
                SettingLimits.MinRingPx, 1, UnitPixel, () => b.MinRingPx, v => b.MinRingPx = v, true));
            look.Add(new NumberSettingViewModel("Line thickness", "Thickness of the ring and the lines on screen.",
                SettingLimits.LinePx, 0.5, UnitPixel, () => b.LinePx, v => b.LinePx = v, true));

            return page;
        }

        private SettingsPageViewModel BuildAppearance()
        {
            GeneralSettings g = _work.General;
            BranchSettings b = _work.Branch;
            var page = new SettingsPageViewModel(PageAppearance, "Colours are written as #RRGGBB.");

            SettingsCardViewModel theme = page.AddCard("Theme");
            theme.Add(new ChoiceSettingViewModel("Theme in the view",
                "Auto picks light or dark colours from the Revit view background. Applies to Gizmo and Branch.",
                ViewThemeChoices, () => g.Theme, v => g.Theme = v));
            theme.Add(_windowTheme);

            // ---- Gizmo
            page.AddHeading("Gizmo");
            SettingsCardViewModel dark = page.AddCard("Colours on dark backgrounds");
            SettingsCardViewModel light = page.AddCard("Colours on light backgrounds");
            for (int i = 0; i < RingNames.Length; i++)
            {
                int k = i;
                dark.Add(new ColorSettingViewModel(RingNames[k], () => g.DarkRingColors[k], v => g.DarkRingColors[k] = v));
                light.Add(new ColorSettingViewModel(RingNames[k], () => g.LightRingColors[k], v => g.LightRingColors[k] = v));
            }

            // ---- Branch
            page.AddHeading("Branch");
            SettingsCardViewModel lines = page.AddCard("Ring and lines");
            lines.Add(new ColorSettingViewModel("On dark backgrounds", () => b.LineColorDark, v => b.LineColorDark = v));
            lines.Add(new ColorSettingViewModel("On light backgrounds", () => b.LineColorLight, v => b.LineColorLight = v));

            SettingsCardViewModel highlight = page.AddCard("Highlight (hovered line and preview)");
            highlight.Add(new ColorSettingViewModel("On dark backgrounds", () => b.HighlightColorDark, v => b.HighlightColorDark = v));
            highlight.Add(new ColorSettingViewModel("On light backgrounds", () => b.HighlightColorLight, v => b.HighlightColorLight = v));

            // ---- Size bar
            page.AddHeading("Size bar");
            SettingsCardViewModel barDark = page.AddCard("Colours on dark backgrounds");
            barDark.Add(new ColorSettingViewModel("Background", () => b.BarBackgroundDark, v => b.BarBackgroundDark = v));
            barDark.Add(new ColorSettingViewModel("Text", () => b.BarTextDark, v => b.BarTextDark = v));
            barDark.Add(new ColorSettingViewModel("Accent (icon, arrow, selected size)", () => b.BarAccentDark, v => b.BarAccentDark = v));

            SettingsCardViewModel barLight = page.AddCard("Colours on light backgrounds");
            barLight.Add(new ColorSettingViewModel("Background", () => b.BarBackgroundLight, v => b.BarBackgroundLight = v));
            barLight.Add(new ColorSettingViewModel("Text", () => b.BarTextLight, v => b.BarTextLight = v));
            barLight.Add(new ColorSettingViewModel("Accent (icon, arrow, selected size)", () => b.BarAccentLight, v => b.BarAccentLight = v));

            return page;
        }

        private SettingsPageViewModel BuildAdvanced()
        {
            GeneralSettings g = _work.General;
            var page = new SettingsPageViewModel(PageAdvanced, "Only change these if something does not look right.");

            SettingsCardViewModel rendering = page.AddCard("Rendering");
            rendering.Add(new ToggleSettingViewModel("Strict camera check",
                "Skip drawing frames whose camera does not match the view (they happen right after the layout changes). " +
                "Turn this off if the gizmo never shows up.",
                () => g.StrictCameraCheck, v => g.StrictCameraCheck = v));

            SettingsCardViewModel file = page.AddCard("Settings file");
            file.Add(new ActionSettingViewModel("Location", WizardConfig.FilePath, "Open folder", _openSettingsFolder));

            return page;
        }

        private SettingsPageViewModel BuildInfo()
        {
            Version version = typeof(SettingsPageBuilder).Assembly.GetName().Version;
            var page = new SettingsPageViewModel(PageInfo, "About MEP Wizard.");

            SettingsCardViewModel about = page.AddCard("About");
            about.Add(new TextSettingViewModel("MEP Wizard " + version.ToString(3),
                "One Revit add-in that speeds up drawing pipes, ducts, conduits and cable trays: choose a direction and a " +
                "length on screen and the new element is created and connected for you."));

            SettingsCardViewModel tools = page.AddCard("What it does");
            tools.Add(new TextSettingViewModel("Gizmo",
                "Select a pipe, duct, conduit or cable tray and an angle protractor appears at its free end. Click a direction, " +
                "set the length with the mouse (with snapping) or by typing it, and the new element is created with an elbow."));
            tools.Add(new TextSettingViewModel("Branch",
                "Pick a point on a pipe, duct or cable tray, then choose a direction and a length: a branch is created with a " +
                "tee or a takeoff (an angled tee where needed)."));
            tools.Add(new TextSettingViewModel("Size bar",
                "Chooses the size of the new branch before you pick a direction: Diameter for pipes, Width and Height for " +
                "ducts and cable trays, and the Slope in Drain mode."));
            tools.Add(new TextSettingViewModel("Drain mode",
                "For pipes: true horizontal and vertical directions, with the drain slope on the horizontal ones."));

            SettingsCardViewModel credits = page.AddCard("Credits");
            credits.Add(new TextSettingViewModel("Ahmed Samy", "Developer"));
            credits.Add(new TextSettingViewModel("Claude Sonnet 5.5", "AI assistant (Anthropic) that helped develop the add-in"));

            return page;
        }
    }
}
