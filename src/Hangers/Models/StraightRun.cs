using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Hangers.Models
{
    /// <summary>
    /// Elements that continue each other on one straight line (joined directly or through couplings, unions, reducers, the straight
    /// way of a tee, inline accessories). The supports are laid out along the whole line, not element by element: the old add-in
    /// laid out every element alone, so short pieces between fittings got no support and every piece restarted "Distance from ends".
    /// Distances along the line start at its first end; each support still belongs to (is placed on and locked to) the element under it.
    /// </summary>
    internal sealed class StraightRun
    {
        /// <summary>Tolerance for "a support point falls on this element".</summary>
        private const double OnMemberTolerance = 1e-6;
        /// <summary>Two positions closer than this on the same element are one support (both snapped to the same element end).</summary>
        private const double SamePositionTolerance = 0.01;

        private readonly XYZ _origin;
        private readonly XYZ _direction;
        private readonly double _startAlong;
        private readonly List<Span> _spans;

        /// <param name="members">At least one element; all parallel and on one line (checked by the caller).</param>
        public StraightRun(IList<SupportTarget> members)
        {
            SupportTarget first = members.OrderBy(member => member.SourceElementId).First();
            _origin = first.CenterLine.GetEndPoint(0);
            _direction = first.Direction;

            _spans = members.Select(member =>
            {
                double a = Along(member.CenterLine.GetEndPoint(0));
                double b = Along(member.CenterLine.GetEndPoint(1));
                return new Span { Member = member, From = Math.Min(a, b), To = Math.Max(a, b) };
            }).OrderBy(span => span.From).ToList();

            _startAlong = _spans.Min(span => span.From);
            Length = _spans.Max(span => span.To) - _startAlong;
        }

        /// <summary>From the first end of the first element to the far end of the last one (fittings between them included).</summary>
        public double Length { get; private set; }

        /// <summary>First and last end of the run (host coordinates), for the temporary section along it.</summary>
        public XYZ StartPoint { get { return _origin.Add(_direction.Multiply(_startAlong)); } }
        public XYZ EndPoint { get { return _origin.Add(_direction.Multiply(_startAlong + Length)); } }

        public IEnumerable<SupportTarget> Members { get { return _spans.Select(span => span.Member); } }

        /// <summary>For the report and the progress window.</summary>
        public SupportTarget FirstMember { get { return _spans[0].Member; } }

        /// <summary>A position on one of the elements, as a distance along the whole line.</summary>
        public double ToRunDistance(SupportTarget member, double distanceOnMember)
        {
            XYZ point = member.CenterLine.GetEndPoint(0).Add(member.Direction.Multiply(distanceOnMember));
            return Along(point) - _startAlong;
        }

        /// <summary>
        /// Positions along the line, handed to the elements under them (distances from each element's own start). A position that
        /// falls on a fitting between two elements moves to the nearer element end.
        /// </summary>
        public Dictionary<SupportTarget, List<double>> SplitByMember(IEnumerable<double> runDistances)
        {
            Dictionary<SupportTarget, List<double>> result = new Dictionary<SupportTarget, List<double>>();
            foreach (double runDistance in runDistances)
            {
                double along = _startAlong + runDistance;
                Span span = _spans.FirstOrDefault(item => along >= item.From - OnMemberTolerance && along <= item.To + OnMemberTolerance)
                    ?? _spans.OrderBy(item => Math.Min(Math.Abs(along - item.From), Math.Abs(along - item.To))).First();
                double clamped = Math.Max(span.From, Math.Min(span.To, along));

                SupportTarget member = span.Member;
                XYZ point = _origin.Add(_direction.Multiply(clamped));
                double onMember = Math.Max(0.0, Math.Min(member.Length, point.Subtract(member.CenterLine.GetEndPoint(0)).DotProduct(member.Direction)));

                List<double> distances;
                if (!result.TryGetValue(member, out distances))
                {
                    distances = new List<double>();
                    result[member] = distances;
                }
                if (distances.All(existing => Math.Abs(existing - onMember) > SamePositionTolerance)) distances.Add(onMember);
            }
            return result;
        }

        private double Along(XYZ point)
        {
            return point.Subtract(_origin).DotProduct(_direction);
        }

        private sealed class Span
        {
            public SupportTarget Member;
            public double From;
            public double To;
        }
    }
}
