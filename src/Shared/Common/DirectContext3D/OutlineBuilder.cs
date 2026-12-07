using System;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;
using Autodesk.Revit.DB.ExternalService;

namespace Kemet.Dc3D
{
    /// <summary>Grows a box point by point (with a margin) for <see cref="Dc3DServerBase.GetBoundingBox"/>.</summary>
    internal sealed class OutlineBuilder
    {
        private double _minX = double.MaxValue, _minY = double.MaxValue, _minZ = double.MaxValue;
        private double _maxX = double.MinValue, _maxY = double.MinValue, _maxZ = double.MinValue;

        public bool IsEmpty { get { return _minX > _maxX; } }

        public OutlineBuilder Grow(XYZ p, double margin)
        {
            _minX = Math.Min(_minX, p.X - margin); _maxX = Math.Max(_maxX, p.X + margin);
            _minY = Math.Min(_minY, p.Y - margin); _maxY = Math.Max(_maxY, p.Y + margin);
            _minZ = Math.Min(_minZ, p.Z - margin); _maxZ = Math.Max(_maxZ, p.Z + margin);
            return this;
        }

        /// <summary>The box, or a tiny box when nothing was added.</summary>
        public Outline ToOutline()
        {
            if (IsEmpty) return new Outline(XYZ.Zero, new XYZ(1e-3, 1e-3, 1e-3));
            return new Outline(new XYZ(_minX, _minY, _minZ), new XYZ(_maxX, _maxY, _maxZ));
        }
    }
}
