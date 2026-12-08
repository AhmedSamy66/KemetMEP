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
        private readonly WallProbeService _wallProbe;
        private readonly CantileverSettings _settings;
        private readonly RunReport _report;
        private readonly double _minArmLength;

        public CantileverPlacementService(Document document, FamilySymbol symbol, WallProbeService wallProbe, CantileverSettings settings, RunReport report)
        {
            _document = document;
            _symbol = symbol;
            _wallProbe = wallProbe;
            _settings = settings;
            _report = report;
            _minArmLength = UnitUtils.ConvertToInternalUnits(CantileverConstants.MinArmLengthMillimeters, UnitTypeId.Millimeters);
        }

        /// <param name="pickedWall">The wall every support goes on; null = for each support the nearest wall beside the element.</param>
        public void PlaceOn(MEPCurve element, WallTarget pickedWall)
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
            if (isVertical && pickedWall == null)
            {
                // Looking for the nearest wall needs a horizontal element (the old add-in failed on risers).
                _report.VerticalCount++;
                return;
            }

            List<double> distances = SupportLayoutHelper.CreateLayout(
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

            foreach (double distance in distances)
            {
                // The ray starts under the element: centre line lowered by half the height and the insulation.
                XYZ point = start + direction * distance - XYZ.BasisZ * (height / 2.0 + insulation);

                WallTarget wall = pickedWall ?? _wallProbe.FindNearestWall(point, horizontal.Normalize());
                WallFace face = wall == null ? null : _wallProbe.FindFace(point, wall);
                if (face == null)
                {
                    _report.NoWallCount++;
                    continue;
                }

                // Arm = from the wall face to the far side of the element (half its width + insulation beyond the centre).
                double armLength = width / 2.0 + insulation + point.DistanceTo(face.HitPoint);
                if (armLength < _minArmLength) armLength = _minArmLength;

                PlaceSupport(face, armLength);
            }
        }

        private void PlaceSupport(WallFace face, double armLength)
        {
            using (Transaction transaction = new Transaction(_document, TransactionName))
            {
                try
                {
                    transaction.Start();
                    FamilyInstance support = _document.Create.NewFamilyInstance(face.Face, face.HitPoint, face.ReferenceDirection, _symbol);

                    Parameter arm = support.LookupParameter(CantileverConstants.ArmLengthParameterName);
                    if (arm == null || arm.IsReadOnly || arm.StorageType != StorageType.Double)
                    {
                        // Every support would come out wrong: stop the run instead of placing half-made supports.
                        throw new UserFacingException("The family type \"" + _symbol.FamilyName + " : " + _symbol.Name
                            + "\" has no editable length parameter \"" + CantileverConstants.ArmLengthParameterName
                            + "\". Choose the cantilever family type.");
                    }
                    arm.Set(armLength);

                    if (transaction.Commit() == TransactionStatus.Committed) _report.PlacedCount++;
                    else _report.AddError("Revit rejected the placement of a support.");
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
                }
            }
        }

        private static void RollBackIfStarted(Transaction transaction)
        {
            if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
        }
    }
}
