using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Cantilever.Helpers;
using Cantilever.Models;
using KemetKit;

namespace Cantilever.Services
{
    /// <summary>Places the cantilever supports of one element: where (layout), on which wall face, and the arm length.</summary>
    internal sealed class CantileverPlacementService
    {
        private const string TransactionName = "Place Cantilever";

        private readonly Document _document;
        private readonly FamilySymbol _symbol;
        private readonly HostProbeService _hostProbe;
        private readonly CantileverSettings _settings;
        private readonly RunReport _report;
        private readonly double _minArmLength;

        public CantileverPlacementService(Document document, FamilySymbol symbol, HostProbeService hostProbe, CantileverSettings settings, RunReport report)
        {
            _document = document;
            _symbol = symbol;
            _hostProbe = hostProbe;
            _settings = settings;
            _report = report;
            _minArmLength = UnitUtils.ConvertToInternalUnits(CantileverConstants.MinArmLengthMillimeters, UnitTypeId.Millimeters);
        }

        /// <summary>Every support goes on the nearest wall or column beside the element at its position.</summary>
        public void PlaceOn(MEPCurve element)
        {
            LocationCurve location = element.Location as LocationCurve;
            Line line = location == null ? null : location.Curve as Line;
            if (line == null)
            {
                _report.AddError("An element has no straight centre line.");
                return;
            }

            XYZ direction = line.Direction;
            XYZ horizontal = new XYZ(direction.X, direction.Y, 0.0);
            bool isVertical = horizontal.GetLength() < CantileverConstants.VerticalTolerance;
            if (isVertical)
            {
                // Looking for the nearest wall needs a horizontal element (the old add-in failed on risers).
                _report.VerticalCount++;
                return;
            }

            List<double> distances = SupportLayout.Create(
                line.Length, _settings.MinLength, _settings.MaxLength, _settings.DistanceFromEnds, _settings.MaxSpacing);
            if (distances.Count == 0)
            {
                _report.TooShortCount++;
                return;
            }

            double width;
            double height;
            MepCurveSizeHelper.GetSection(element, out width, out height);
            double insulation = MepCurveSizeHelper.GetInsulationThickness(element);
            XYZ start = line.GetEndPoint(0);

            // Where each support goes is found first (rays only), then all of them are placed in one transaction.
            List<KeyValuePair<HostFace, double>> supports = new List<KeyValuePair<HostFace, double>>();
            foreach (double distance in distances)
            {
                // The ray starts under the element: centre line lowered by half the height and the insulation.
                XYZ point = start + direction * distance - XYZ.BasisZ * (height / 2.0 + insulation);

                HostTarget host = _hostProbe.FindNearestHost(point, horizontal.Normalize());
                HostFace face = host == null ? null : _hostProbe.FindFace(point, host);
                if (face == null)
                {
                    _report.NoWallCount++;
                    continue;
                }

                // Arm = from the wall face to the far side of the element (half its width + insulation beyond the centre). The arm is
                // square to the wall: for an element at an angle to the wall its far side is farther along the arm, so the half width
                // is divided by the cosine of that angle (old: added as if the element ran parallel to the wall, arm too short).
                double cosine = Math.Abs(horizontal.Normalize().DotProduct(face.ReferenceDirection.Normalize()));
                double halfAcross = (width / 2.0 + insulation) / Math.Max(cosine, CantileverConstants.MinWallAngleCosine);
                double armLength = halfAcross + point.DistanceTo(face.HitPoint);
                if (armLength < _minArmLength) armLength = _minArmLength;

                // The nearest wall can be across the room: a 4 m arm is never what was meant (old: placed without a warning).
                if (armLength > _settings.MaxArmLength + CantileverConstants.LengthTolerance)
                {
                    _report.TooFarCount++;
                    continue;
                }

                supports.Add(new KeyValuePair<HostFace, double>(face, armLength));
            }

            if (supports.Count > 0) PlaceSupports(supports);
        }

        /// <summary>
        /// The supports of one element in one transaction (old: one per support), each in its own sub-transaction so one that fails does
        /// not take the others with it.
        /// </summary>
        private void PlaceSupports(List<KeyValuePair<HostFace, double>> supports)
        {
            int placed = 0;
            int onColumns = 0;
            using (Transaction transaction = new Transaction(_document, TransactionName))
            {
                try
                {
                    transaction.Start();
                    foreach (KeyValuePair<HostFace, double> support in supports)
                    {
                        if (!PlaceSupport(support.Key, support.Value)) continue;
                        placed++;
                        if (support.Key.IsColumn) onColumns++;
                    }

                    if (transaction.Commit() == TransactionStatus.Committed)
                    {
                        _report.PlacedCount += placed;
                        _report.OnColumnCount += onColumns;
                    }
                    else if (placed > 0) _report.AddError("Revit rejected the supports of an element (" + placed + " supports).");
                }
                catch (Exception)
                {
                    if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
                    throw;
                }
            }
        }

        private bool PlaceSupport(HostFace face, double armLength)
        {
            using (SubTransaction transaction = new SubTransaction(_document))
            {
                try
                {
                    transaction.Start();
                    FamilyInstance support = _document.Create.NewFamilyInstance(face.Face, face.HitPoint, face.ReferenceDirection, _symbol);

                    Parameter arm = support.LookupParameter(CantileverConstants.ArmLengthParameterName);
                    if (arm == null || arm.IsReadOnly || arm.StorageType != StorageType.Double)
                    {
                        // Every support would come out wrong: stop the run instead of placing half-made supports.
                        throw new UserFacingException("The built-in family \"" + _symbol.FamilyName
                            + "\" has no editable length parameter \"" + CantileverConstants.ArmLengthParameterName
                            + "\". The family shipped with the add-in is wrong: report it to the BIM team.");
                    }
                    arm.Set(armLength);

                    transaction.Commit();
                    return true;
                }
                catch (UserFacingException)
                {
                    RollBackIfStarted(transaction);
                    throw;
                }
                catch (Exception ex)
                {
                    // One support that can not be placed must not stop the others (the old add-in silently stopped the element here).
                    RollBackIfStarted(transaction);
                    _report.AddError(ex.Message);
                    return false;
                }
            }
        }

        private static void RollBackIfStarted(SubTransaction transaction)
        {
            if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
        }
    }
}
