using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services
{
    /// <summary>
    /// Locks every new support to its MEP element with alignment dimensions (plan view, plus an elevation
    /// section for flat elements) so the support follows the element when it moves.
    /// Only possible for elements of the active document, not for linked models.
    /// </summary>
    internal sealed class AlignmentLockService
    {
        private readonly Document _document;
        private readonly RunReport _report;
        private readonly ViewPlan _planView;
        private readonly ViewFamilyType _sectionType;

        public AlignmentLockService(Document document, RunReport report)
        {
            _document = document;
            _report = report;

            List<ViewPlan> planViews = new FilteredElementCollector(document).OfClass(typeof(ViewPlan))
                .Cast<ViewPlan>().Where(view => !view.IsTemplate).ToList();
            _planView = planViews.FirstOrDefault(view => view.ViewType == ViewType.FloorPlan) ?? planViews.FirstOrDefault();

            _sectionType = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>().FirstOrDefault(type => type.ViewFamily == ViewFamily.Section);
        }

        public bool IsAvailable
        {
            get { return _planView != null; }
        }

        // ------------------------------------------------------------ temporary elevation section
        // The alignment made in it outlives the section (tested in Revit): the support keeps following its element up and down.
        /// <summary>
        /// Creates one section along a whole straight run (old: one per element), sized for its largest element; returns null (and
        /// reports why) when it can not. Elements of a run are on one line, so every one of them is in this section.
        /// </summary>
        public ViewSection CreateSection(StraightRun run)
        {
            if (_sectionType == null) return null;
            try
            {
                Line line = Line.CreateBound(run.StartPoint, run.EndPoint);
                double width = 0.0, height = 0.0;
                foreach (SupportTarget member in run.Members)
                {
                    MEPCurve curve = member.Curve;
                    bool isPipe = curve is Pipe;
                    width = Math.Max(width, isPipe ? curve.Diameter : curve.Width);
                    height = Math.Max(height, isPipe ? curve.Diameter : curve.Height);
                }

                double length = line.Length;
                double lengthMargin = SupportConstants.SectionMarginRatio * length;
                double widthMargin = SupportConstants.SectionMarginRatio * width;
                double heightMargin = SupportConstants.SectionMarginRatio * height;
                XYZ min = new XYZ(-(lengthMargin + (length / 2)), -(heightMargin + (height / 2)), -(widthMargin + (width / 2)));
                XYZ max = new XYZ(lengthMargin + (length / 2), heightMargin + (height / 2), widthMargin + (width / 2));

                XYZ direction = line.Direction;
                Transform sectionTransform = Transform.Identity;
                sectionTransform.Origin = line.Evaluate(0.5, true);
                sectionTransform.BasisX = new XYZ(direction.X, direction.Y, 0.0).Normalize();
                sectionTransform.BasisZ = new XYZ(direction.Y, -direction.X, 0.0).Normalize();
                sectionTransform.BasisY = XYZ.BasisZ;

                BoundingBoxXYZ box = new BoundingBoxXYZ();
                box.Transform = sectionTransform;
                box.Min = min;
                box.Max = max;

                using (Transaction transaction = new Transaction(_document, "Create Section"))
                {
                    transaction.Start();
                    ViewSection section = ViewSection.CreateSection(_document, _sectionType.Id, box);
                    transaction.Commit();
                    return section;
                }
            }
            catch (Exception ex)
            {
                _report.AddError("Elevation section: " + ex.Message);
                return null;
            }
        }

        public void DeleteSection(ViewSection section)
        {
            if (section == null) return;
            try
            {
                using (Transaction transaction = new Transaction(_document, "Delete Section"))
                {
                    transaction.Start();
                    _document.Delete(section.Id);
                    transaction.Commit();
                }
            }
            catch (Exception ex)
            {
                _report.AddError("Deleting the temporary section: " + ex.Message);
            }
        }

        // ------------------------------------------------------------ locking
        /// <summary>Locks a support to one element (duct, cable tray or single pipe). Runs inside the caller's open transaction.</summary>
        public bool LockToElement(FamilyInstance support, MEPCurve curve, ViewSection section)
        {
            using (SubTransaction transaction = new SubTransaction(_document))
            {
                try
                {
                    Line symbolLine = FindSymbolLine(support);
                    if (symbolLine == null || symbolLine.Reference == null) return false;

                    string representation = symbolLine.Reference.ConvertToStableRepresentation(_document);
                    Reference surface = Reference.ParseFromStableRepresentation(
                        _document, ReplaceReferenceSuffix(representation, SupportConstants.SurfaceReferenceSuffix));

                    transaction.Start();

                    Dimension planAlignment = _document.Create.NewAlignment(_planView, surface, new Reference(curve));
                    planAlignment.IsLocked = true;

                    if (section != null)
                    {
                        Dimension sectionAlignment = _document.Create.NewAlignment(section, symbolLine.Reference, new Reference(curve));
                        sectionAlignment.IsLocked = true;
                    }

                    transaction.Commit();
                    return true;
                }
                catch (Exception ex)
                {
                    RollBackIfStarted(transaction);
                    _report.AddError("Locking a support: " + ex.Message);
                    return false;
                }
            }
        }

        /// <summary>Locks a support to two pipes (double pipes). Runs inside the caller's open transaction.</summary>
        public bool LockToPipes(FamilyInstance support, MEPCurve pipe1, MEPCurve pipe2, ViewSection section)
        {
            using (SubTransaction transaction = new SubTransaction(_document))
            {
                try
                {
                    Line symbolLine = FindSymbolLine(support);
                    if (symbolLine == null || symbolLine.Reference == null) return false;

                    string representation = symbolLine.Reference.ConvertToStableRepresentation(_document);
                    Reference surface1 = Reference.ParseFromStableRepresentation(
                        _document, ReplaceReferenceSuffix(representation, SupportConstants.SurfaceReferenceSuffix));
                    Reference surface2 = Reference.ParseFromStableRepresentation(
                        _document, ReplaceReferenceSuffix(representation, SupportConstants.SecondSurfaceReferenceSuffix));

                    transaction.Start();

                    Dimension planAlignment1 = _document.Create.NewAlignment(_planView, surface1, new Reference(pipe1));
                    planAlignment1.IsLocked = true;

                    if (section != null)
                    {
                        Dimension sectionAlignment = _document.Create.NewAlignment(section, symbolLine.Reference, new Reference(pipe1));
                        sectionAlignment.IsLocked = true;
                    }

                    Dimension planAlignment2 = _document.Create.NewAlignment(_planView, surface2, new Reference(pipe2));
                    planAlignment2.IsLocked = true;

                    transaction.Commit();
                    return true;
                }
                catch (Exception ex)
                {
                    RollBackIfStarted(transaction);
                    _report.AddError("Locking a support: " + ex.Message);
                    return false;
                }
            }
        }

        private static void RollBackIfStarted(SubTransaction transaction)
        {
            if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
        }

        private static Line FindSymbolLine(FamilyInstance support)
        {
            Options options = new Options();
            options.DetailLevel = ViewDetailLevel.Fine;
            options.IncludeNonVisibleObjects = true;
            options.ComputeReferences = true;

            GeometryElement geometry = support.get_Geometry(options);
            if (geometry == null) return null;

            GeometryInstance geometryInstance = geometry.OfType<GeometryInstance>().FirstOrDefault();
            if (geometryInstance == null) return null;

            return geometryInstance.GetSymbolGeometry().OfType<Line>().FirstOrDefault();
        }

        /// <summary>
        /// Same trick as the old add-in: the stable representation of the family's reference line ends with
        /// "3:LINEAR" (8 characters). It is replaced by the suffix of the family's reference plane (surface).
        /// </summary>
        private static string ReplaceReferenceSuffix(string representation, string newSuffix)
        {
            if (representation.Length <= SupportConstants.LineReferenceSuffixLength)
                throw new InvalidOperationException("Unexpected geometry reference format.");
            return representation.Remove(representation.Length - SupportConstants.LineReferenceSuffixLength) + newSuffix;
        }
    }
}
