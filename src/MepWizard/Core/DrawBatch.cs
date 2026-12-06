using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;

namespace MepWizard.Core
{
    /// <summary>
    /// Collects lines and triangles for one frame and flushes them to DirectContext3D.
    /// The previous frame's batch must stay alive until the next frame has been drawn (see <see cref="ToolServerBase"/>).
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

        // ------------------------------------------------------------ primitives
        public int Vertex(XYZ p, ColorWithTransparency c) { _pos.Add(p); _col.Add(c); return _pos.Count - 1; }

        public void Line(XYZ a, XYZ b, ColorWithTransparency c)
        {
            int i = Vertex(a, c), j = Vertex(b, c);
            _lines.Add(i); _lines.Add(j);
        }

        public void Tri(int a, int b, int c) { _tris.Add(a); _tris.Add(b); _tris.Add(c); }

        // ------------------------------------------------------------ shapes used by both tools
        /// <summary>Diamond facing the camera.</summary>
        public void Diamond(XYZ c, CameraSnapshot cam, double s, ColorWithTransparency col)
        {
            int i0 = Vertex(c + cam.Up * s, col);
            int i1 = Vertex(c + cam.Right * s, col);
            int i2 = Vertex(c - cam.Up * s, col);
            int i3 = Vertex(c - cam.Right * s, col);
            Tri(i0, i1, i2); Tri(i0, i2, i3);   // front
            Tri(i0, i2, i1); Tri(i0, i3, i2);   // back (no culling issues)
        }

        /// <summary>Thick line: a camera-facing quad (DirectContext3D lines are always 1 pixel wide).</summary>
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
            Tri(i0, i1, i2); Tri(i0, i2, i3);   // front
            Tri(i0, i2, i1); Tri(i0, i3, i2);   // back
        }

        // ------------------------------------------------------------ flush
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
