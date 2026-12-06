using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;

namespace Kemet.Dc3D
{
    /// <summary>
    /// Collects lines and triangles for ONE frame and flushes them to DirectContext3D (PositionColored vertices).
    /// Build it inside <see cref="Dc3DServerBase.BuildFrame"/> and return it: the server calls <see cref="Draw"/> and keeps
    /// the batch alive until the next frame has been drawn (the GPU may still be reading its buffers).
    /// All the shape helpers below only add vertices / indices, so new shapes can be added the same way.
    /// </summary>
    internal sealed class DrawBatch : IDisposable
    {
        private readonly List<XYZ> _pos = new List<XYZ>();
        private readonly List<ColorWithTransparency> _col = new List<ColorWithTransparency>();
        private readonly List<int> _lines = new List<int>();
        private readonly List<int> _tris = new List<int>();

        private VertexBuffer _vb;
        private IndexBuffer _lineIb, _triIb;
        private VertexFormat _vf;
        private EffectInstance _ei;

        public int VertexCount { get { return _pos.Count; } }
        public bool IsEmpty { get { return _pos.Count == 0; } }

        // ================================================================ primitives
        public int Vertex(XYZ p, ColorWithTransparency c) { _pos.Add(p); _col.Add(c); return _pos.Count - 1; }

        /// <summary>Hairline (always 1 pixel wide on screen - use <see cref="ThickLine"/> for anything thicker).</summary>
        public void Line(XYZ a, XYZ b, ColorWithTransparency c)
        {
            int i = Vertex(a, c), j = Vertex(b, c);
            _lines.Add(i); _lines.Add(j);
        }

        public void Tri(int a, int b, int c) { _tris.Add(a); _tris.Add(b); _tris.Add(c); }

        /// <summary>A triangle drawn from both sides (no back-face culling surprises).</summary>
        public void TriBothSides(int a, int b, int c) { Tri(a, b, c); Tri(a, c, b); }

        // ================================================================ lines and curves (1 px)
        public void Polyline(IList<XYZ> pts, ColorWithTransparency c, bool closed)
        {
            if (pts == null || pts.Count < 2) return;
            for (int i = 1; i < pts.Count; i++) Line(pts[i - 1], pts[i], c);
            if (closed) Line(pts[pts.Count - 1], pts[0], c);
        }

        /// <summary>Point on a circle / arc: centre + (u cos a + v sin a) * r, a in degrees.</summary>
        public static XYZ OnCircle(XYZ centre, XYZ u, XYZ v, double r, double deg)
        {
            double a = deg * Math.PI / 180.0;
            return centre + (u * Math.Cos(a) + v * Math.Sin(a)) * r;
        }

        public void Circle(XYZ centre, XYZ u, XYZ v, double r, int segments, ColorWithTransparency c)
        {
            Arc(centre, u, v, r, 0.0, 360.0, segments, c);
        }

        public void Arc(XYZ centre, XYZ u, XYZ v, double r, double startDeg, double sweepDeg, int segments, ColorWithTransparency c)
        {
            segments = Math.Max(2, segments);
            XYZ prev = null;
            for (int i = 0; i <= segments; i++)
            {
                XYZ p = OnCircle(centre, u, v, r, startDeg + sweepDeg * i / segments);
                if (prev != null) Line(prev, p, c);
                prev = p;
            }
        }

        public void BoxWire(XYZ min, XYZ max, ColorWithTransparency c)
        {
            XYZ[] p =
            {
                new XYZ(min.X, min.Y, min.Z), new XYZ(max.X, min.Y, min.Z), new XYZ(max.X, max.Y, min.Z), new XYZ(min.X, max.Y, min.Z),
                new XYZ(min.X, min.Y, max.Z), new XYZ(max.X, min.Y, max.Z), new XYZ(max.X, max.Y, max.Z), new XYZ(min.X, max.Y, max.Z)
            };
            for (int i = 0; i < 4; i++)
            {
                Line(p[i], p[(i + 1) % 4], c);          // bottom
                Line(p[4 + i], p[4 + (i + 1) % 4], c);  // top
                Line(p[i], p[4 + i], c);                // verticals
            }
        }

        // ================================================================ filled shapes
        /// <summary>Quad a-b-c-d (in order around its edge), visible from both sides.</summary>
        public void Quad(XYZ a, XYZ b, XYZ c, XYZ d, ColorWithTransparency col)
        {
            int i0 = Vertex(a, col), i1 = Vertex(b, col), i2 = Vertex(c, col), i3 = Vertex(d, col);
            TriBothSides(i0, i1, i2);
            TriBothSides(i0, i2, i3);
        }

        /// <summary>Convex polygon as a triangle fan, visible from both sides.</summary>
        public void Polygon(IList<XYZ> pts, ColorWithTransparency col)
        {
            if (pts == null || pts.Count < 3) return;
            int first = Vertex(pts[0], col);
            int prev = Vertex(pts[1], col);
            for (int i = 2; i < pts.Count; i++)
            {
                int cur = Vertex(pts[i], col);
                TriBothSides(first, prev, cur);
                prev = cur;
            }
        }

        // ================================================================ camera-facing shapes (markers / handles)
        /// <summary>Diamond facing the camera; s = half size in feet (use <c>px * cam.WorldPerPixel(p)</c>).</summary>
        public void Diamond(XYZ c, CameraSnapshot cam, double s, ColorWithTransparency col)
        {
            int i0 = Vertex(c + cam.Up * s, col);
            int i1 = Vertex(c + cam.Right * s, col);
            int i2 = Vertex(c - cam.Up * s, col);
            int i3 = Vertex(c - cam.Right * s, col);
            TriBothSides(i0, i1, i2);
            TriBothSides(i0, i2, i3);
        }

        /// <summary>Square facing the camera; s = half size in feet.</summary>
        public void Square(XYZ c, CameraSnapshot cam, double s, ColorWithTransparency col)
        {
            Quad(c + cam.Right * s + cam.Up * s, c - cam.Right * s + cam.Up * s,
                 c - cam.Right * s - cam.Up * s, c + cam.Right * s - cam.Up * s, col);
        }

        /// <summary>Filled disc facing the camera; r = radius in feet.</summary>
        public void Disc(XYZ c, CameraSnapshot cam, double r, int segments, ColorWithTransparency col)
        {
            segments = Math.Max(6, segments);
            int centre = Vertex(c, col);
            int prev = -1;
            for (int i = 0; i <= segments; i++)
            {
                XYZ p = OnCircle(c, cam.Right, cam.Up, r, 360.0 * i / segments);
                int rim = Vertex(p, col);
                if (prev >= 0) TriBothSides(centre, prev, rim);
                prev = rim;
            }
        }

        // ================================================================ thick lines (camera-facing quads)
        /// <summary>
        /// Thick line: a camera-facing quad (DirectContext3D lines are always 1 pixel wide).
        /// half = half the thickness in FEET; for a constant pixel thickness pass <c>px * 0.5 * cam.WorldPerPixel(point)</c>.
        /// </summary>
        public void ThickLine(XYZ a, XYZ z, CameraSnapshot cam, double half, ColorWithTransparency col)
        {
            XYZ d = z - a;
            if (d.GetLength() < 1e-9) return;
            XYZ side = cam.Forward.CrossProduct(d);
            if (side.GetLength() < 1e-9) return;   // line points straight at the camera
            side = side.Normalize() * half;

            int i0 = Vertex(a + side, col);
            int i1 = Vertex(a - side, col);
            int i2 = Vertex(z - side, col);
            int i3 = Vertex(z + side, col);
            TriBothSides(i0, i1, i2);
            TriBothSides(i0, i2, i3);
        }

        public void ThickPolyline(IList<XYZ> pts, CameraSnapshot cam, double half, ColorWithTransparency col, bool closed)
        {
            if (pts == null || pts.Count < 2) return;
            for (int i = 1; i < pts.Count; i++) ThickLine(pts[i - 1], pts[i], cam, half, col);
            if (closed) ThickLine(pts[pts.Count - 1], pts[0], cam, half, col);
        }

        public void ThickArc(XYZ centre, XYZ u, XYZ v, double r, double startDeg, double sweepDeg, int segments,
                             CameraSnapshot cam, double half, ColorWithTransparency col)
        {
            segments = Math.Max(2, segments);
            XYZ prev = null;
            for (int i = 0; i <= segments; i++)
            {
                XYZ p = OnCircle(centre, u, v, r, startDeg + sweepDeg * i / segments);
                if (prev != null) ThickLine(prev, p, cam, half, col);
                prev = p;
            }
        }

        public void ThickCircle(XYZ centre, XYZ u, XYZ v, double r, int segments, CameraSnapshot cam, double half, ColorWithTransparency col)
        {
            ThickArc(centre, u, v, r, 0.0, 360.0, segments, cam, half, col);
        }

        /// <summary>Thick shaft with a flat triangular head at the tip. All sizes in feet.</summary>
        public void Arrow(XYZ from, XYZ to, CameraSnapshot cam, double shaftHalf, double headLength, double headHalf,
                          ColorWithTransparency col)
        {
            XYZ d = to - from;
            double len = d.GetLength();
            if (len < 1e-9) return;
            XYZ dir = d.Normalize();
            double head = Math.Min(headLength, len * 0.8);
            XYZ neck = to - dir * head;

            ThickLine(from, neck, cam, shaftHalf, col);

            XYZ side = cam.Forward.CrossProduct(dir);
            if (side.GetLength() < 1e-9) return;
            side = side.Normalize() * headHalf;
            int t = Vertex(to, col), l = Vertex(neck + side, col), r = Vertex(neck - side, col);
            TriBothSides(t, l, r);
        }

        // ================================================================ flush
        /// <summary>Uploads everything to the GPU buffers and draws it. Call once, from RenderScene.</summary>
        public void Draw()
        {
            if (_pos.Count == 0) return;

            int vSize = VertexPositionColored.GetSizeInFloats() * _pos.Count;
            _vb = new VertexBuffer(vSize);
            _vb.Map(vSize);
            VertexStreamPositionColored vs = _vb.GetVertexStreamPositionColored();
            for (int i = 0; i < _pos.Count; i++)
                vs.AddVertex(new VertexPositionColored(_pos[i], _col[i]));
            _vb.Unmap();

            _vf = new VertexFormat(VertexFormatBits.PositionColored);
            _ei = new EffectInstance(VertexFormatBits.PositionColored);

            int lineCount = _lines.Count / 2;
            if (lineCount > 0)
            {
                int size = IndexLine.GetSizeInShortInts() * lineCount;
                _lineIb = new IndexBuffer(size);
                _lineIb.Map(size);
                IndexStreamLine s = _lineIb.GetIndexStreamLine();
                for (int i = 0; i < lineCount; i++)
                    s.AddLine(new IndexLine(_lines[2 * i], _lines[2 * i + 1]));
                _lineIb.Unmap();
                DrawContext.FlushBuffer(_vb, _pos.Count, _lineIb, size, _vf, _ei,
                                        PrimitiveType.LineList, 0, lineCount);
            }

            int triCount = _tris.Count / 3;
            if (triCount > 0)
            {
                int size = IndexTriangle.GetSizeInShortInts() * triCount;
                _triIb = new IndexBuffer(size);
                _triIb.Map(size);
                IndexStreamTriangle s = _triIb.GetIndexStreamTriangle();
                for (int i = 0; i < triCount; i++)
                    s.AddTriangle(new IndexTriangle(_tris[3 * i], _tris[3 * i + 1], _tris[3 * i + 2]));
                _triIb.Unmap();
                DrawContext.FlushBuffer(_vb, _pos.Count, _triIb, size, _vf, _ei,
                                        PrimitiveType.TriangleList, 0, triCount);
            }
        }

        public void Dispose()
        {
            if (_vb != null) _vb.Dispose();
            if (_lineIb != null) _lineIb.Dispose();
            if (_triIb != null) _triIb.Dispose();
            _vb = null; _lineIb = null; _triIb = null;
        }
    }
}
