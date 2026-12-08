using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI.Selection;
using SupportPlacing.Helpers;
using SupportPlacing.Models;
using KemetKit;

namespace SupportPlacing.Services
{
    /// <summary>Finds the ducts / pipes / cable trays to work on and turns them into SupportTargets.</summary>
    internal sealed class SupportTargetService
    {
        private readonly SupportRunContext _context;

        public SupportTargetService(SupportRunContext context)
        {
            _context = context;
        }

        // ------------------------------------------------------------ collecting
        /// <summary>Every element of the chosen category in the source document.</summary>
        public List<MEPCurve> CollectAllCurves()
        {
            Type elementType;
            switch (_context.Settings.Category)
            {
                case SupportCategory.Duct: elementType = typeof(Duct); break;
                case SupportCategory.CableTray: elementType = typeof(CableTray); break;
                default: elementType = typeof(Pipe); break;
            }

            return new FilteredElementCollector(_context.SourceDocument)
                .OfClass(elementType)
                .WhereElementIsNotElementType()
                .Cast<MEPCurve>()
                .ToList();
        }

        /// <summary>The selected elements, or every element when "All Elements In File" is chosen.</summary>
        public List<MEPCurve> CollectCurvesToCreate()
        {
            if (!_context.Settings.SelectedOnly) return CollectAllCurves();

            List<MEPCurve> curves = new List<MEPCurve>();
            Selection selection = _context.UiDocument.Selection;

            if (!_context.Settings.UseLinkedFile)
            {
                foreach (ElementId id in selection.GetElementIds())
                {
                    Element element = _context.Document.GetElement(id);
                    if (element != null && IsRightCategory(element)) curves.Add((MEPCurve)element);
                }
            }
            else
            {
                foreach (Reference reference in selection.GetReferences())
                {
                    if (ElementId.InvalidElementId.Equals(reference.LinkedElementId)) continue;
                    if (!reference.ElementId.Equals(_context.Link.Id)) continue;

                    Element element = _context.SourceDocument.GetElement(reference.LinkedElementId);
                    if (element != null && IsRightCategory(element)) curves.Add((MEPCurve)element);
                }
            }

            if (curves.Count == 0)
                throw new UserFacingException("No matching elements are selected.\nSelect the elements first, or choose 'All Elements In File'.");
            return curves;
        }

        private bool IsRightCategory(Element element)
        {
            switch (_context.Settings.Category)
            {
                case SupportCategory.Duct: return element is Duct;
                case SupportCategory.CableTray: return element is CableTray;
                default: return element is Pipe;
            }
        }

        // ------------------------------------------------------------ targets
        public List<SupportTarget> BuildTargets(IEnumerable<MEPCurve> curves)
        {
            List<SupportTarget> targets = new List<SupportTarget>();
            foreach (MEPCurve curve in curves)
            {
                try
                {
                    SupportTarget target = CreateTarget(curve);
                    if (target != null) targets.Add(target);
                    else _context.Report.UnreadableCount++;
                }
                catch (Exception ex)
                {
                    _context.Report.UnreadableCount++;
                    _context.Report.AddError("Reading element " + curve.Id.ToInt() + ": " + ex.Message);
                }
            }
            return targets;
        }

        /// <summary>
        /// Applies the filters; for double pipes it also finds the candidate sister pipes.
        /// <paramref name="pipesWithSupports"/> (Update only): ids of pipes that already own supports.
        /// </summary>
        public List<SupportTarget> SelectTargets(List<SupportTarget> allTargets, ICollection<int> pipesWithSupports = null)
        {
            SupportSettings settings = _context.Settings;
            List<SupportTarget> selected = new List<SupportTarget>();

            if (settings.Category != SupportCategory.DoublePipe)
            {
                foreach (SupportTarget target in allTargets)
                {
                    if (SupportFilterHelper.PassesFilters(target, settings)) selected.Add(target);
                    else _context.Report.FilteredCount++;
                }
                return selected;
            }

            Dictionary<int, List<SupportTarget>> pipesByLevel = new Dictionary<int, List<SupportTarget>>();
            foreach (SupportTarget target in allTargets)
            {
                List<SupportTarget> pipesOnLevel;
                if (!pipesByLevel.TryGetValue(target.LevelKey, out pipesOnLevel))
                {
                    pipesOnLevel = new List<SupportTarget>();
                    pipesByLevel[target.LevelKey] = pipesOnLevel;
                }
                pipesOnLevel.Add(target);
            }

            // Every pair is handled once, from the first pipe of the pair (same rule as the old add-in), so the order decides
            // which pipe of a pair owns the support. It must be the same in every run, otherwise Update would take the other
            // pipe as the owner and place a second support next to the existing one. Pipes that already own supports come
            // first (that keeps pairs made by Create - also by the old add-in - as they are), then the order of the element ids.
            List<SupportTarget> ordered = allTargets
                .OrderBy(target => pipesWithSupports != null && pipesWithSupports.Contains(target.SourceElementId) ? 0 : 1)
                .ThenBy(target => target.SourceElementId)
                .ToList();

            HashSet<int> alreadyHandled = new HashSet<int>();
            foreach (SupportTarget target in ordered)
            {
                if (!SupportFilterHelper.PassesFilters(target, settings)) { _context.Report.FilteredCount++; continue; }
                if (target.Length <= settings.MinLength) { _context.Report.TooShortCount++; continue; }

                alreadyHandled.Add(target.SourceElementId);
                target.SisterCandidates = new List<SupportTarget>();
                foreach (SupportTarget other in pipesByLevel[target.LevelKey])
                {
                    if (ReferenceEquals(other, target) || alreadyHandled.Contains(other.SourceElementId)) continue;
                    if (Math.Abs(other.InsulatedBottomZ - target.InsulatedBottomZ) >= SupportConstants.BottomTolerance) continue;
                    if (Math.Abs(other.Direction.DotProduct(target.Direction)) < SupportConstants.ParallelCosine) continue;
                    target.SisterCandidates.Add(other);
                }

                if (target.SisterCandidates.Count == 0) { _context.Report.NoSisterCount++; continue; }
                selected.Add(target);
            }
            return selected;
        }

        /// <summary>Returns null when the element can not (or should not) get supports.</summary>
        private SupportTarget CreateTarget(MEPCurve curve)
        {
            LocationCurve location = curve.Location as LocationCurve;
            Line sourceLine = location == null ? null : location.Curve as Line;
            if (sourceLine == null) return null;

            Transform toHost = _context.ToHost;
            XYZ start = toHost.OfPoint(sourceLine.GetEndPoint(0));
            XYZ end = toHost.OfPoint(sourceLine.GetEndPoint(1));
            if (start.DistanceTo(end) < SupportConstants.MinLineLength) return null;

            Line centerLine = Line.CreateBound(start, end);
            XYZ direction = centerLine.Direction;
            double horizontalLength = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y);
            if (horizontalLength < SupportConstants.VerticalRunTolerance) return null; // vertical riser: nothing to hang from a slab

            SupportTarget target = new SupportTarget();
            target.Curve = curve;
            target.SourceElementId = curve.Id.ToInt();
            target.CenterLine = centerLine;
            target.Length = centerLine.Length;
            target.Direction = direction;
            target.SideDirection = new XYZ(direction.Y / horizontalLength, -direction.X / horizontalLength, 0.0);
            target.OppositeSideDirection = target.SideDirection.Negate();

            switch (_context.Settings.Category)
            {
                case SupportCategory.Duct:
                    return FillDuct(target, curve as Duct);
                case SupportCategory.CableTray:
                    return FillCableTray(target, curve as CableTray, direction, horizontalLength);
                default:
                    return FillPipe(target, curve as Pipe, start, end);
            }
        }

        private static SupportTarget FillDuct(SupportTarget target, Duct duct)
        {
            if (duct == null || duct.DuctType.Shape != ConnectorProfileType.Rectangular) return null;

            double slope;
            if (!MepParameterHelper.TryGetSlope(duct, out slope)) return null;

            target.Slope = slope;
            target.Width = duct.Width;
            target.Height = duct.Height;
            target.FilterDimension = Math.Max(duct.Width, duct.Height);
            target.InsulationThickness = MepParameterHelper.GetInsulationThickness(duct);
            target.IsFlat = Math.Abs(slope) < SupportConstants.FlatSlopeTolerance;
            return target;
        }

        private static SupportTarget FillCableTray(SupportTarget target, CableTray tray, XYZ direction, double horizontalLength)
        {
            if (tray == null) return null;

            target.Width = tray.Width;
            target.Height = tray.Height;
            target.FilterDimension = tray.Width;
            target.SlopeDegrees = Math.Round(Math.Atan2(Math.Abs(direction.Z), horizontalLength) * SupportConstants.DegreesPerRadian);
            target.IsFlat = target.SlopeDegrees == 0.0;
            return target;
        }

        private static SupportTarget FillPipe(SupportTarget target, Pipe pipe, XYZ start, XYZ end)
        {
            if (pipe == null) return null;

            double slope;
            if (!MepParameterHelper.TryGetSlope(pipe, out slope)) return null;

            target.Slope = slope;
            target.FilterDimension = pipe.Diameter;
            target.OuterDiameter = MepParameterHelper.GetOuterDiameter(pipe);
            target.InsulationThickness = MepParameterHelper.GetInsulationThickness(pipe);
            target.IsFlat = Math.Abs(slope) < SupportConstants.FlatSlopeTolerance;

            Level level = pipe.ReferenceLevel;
            target.LevelKey = level != null ? level.Id.ToInt() : -1;
            target.InsulatedBottomZ = Math.Min(start.Z, end.Z) - (target.OuterDiameter / 2.0) - target.InsulationThickness;
            return target;
        }
    }
}
