using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using FillParameters.Models;
using KemetKit;

namespace FillParameters.Services
{
    /// <summary>
    /// Finds the room (in a linked architectural model) that contains an MEP element.
    /// Points are converted into the link's coordinate system first, so links that are moved or rotated
    /// relative to the host model (shared coordinates) are handled correctly.
    /// </summary>
    internal sealed class LinkedRoomLocator
    {
        // Elements are usually hosted on ceilings or walls, so besides the element's own height the points
        // 2, 4 ... 10 ft below it are tried (the original add-in tried only the points below).
        private static readonly double[] ProbeOffsetsFeet = { 0.0, 2.0, 4.0, 6.0, 8.0, 10.0 };

        // Rooms whose bounding box is further away than this are skipped without calling IsPointInRoom (speed only).
        private const double BoundingBoxToleranceFeet = 0.1;

        private sealed class RoomEntry
        {
            public Room Room;
            public XYZ Min;
            public XYZ Max;

            public bool MayContain(XYZ point)
            {
                if (Min == null || Max == null)
                {
                    return true;
                }

                return point.X >= Min.X - BoundingBoxToleranceFeet && point.X <= Max.X + BoundingBoxToleranceFeet
                    && point.Y >= Min.Y - BoundingBoxToleranceFeet && point.Y <= Max.Y + BoundingBoxToleranceFeet
                    && point.Z >= Min.Z - BoundingBoxToleranceFeet && point.Z <= Max.Z + BoundingBoxToleranceFeet;
            }
        }

        private readonly Transform _hostToLinkTransform;
        private readonly List<RoomEntry> _rooms;

        private LinkedRoomLocator(Transform hostToLinkTransform, List<RoomEntry> rooms)
        {
            _hostToLinkTransform = hostToLinkTransform;
            _rooms = rooms;
        }

        public static LinkedRoomLocator Create(Document hostDocument, string linkDisplayName)
        {
            RevitLinkInstance linkInstance = RevitLinkService.FindLoadedLink(hostDocument, linkDisplayName);
            Document linkDocument = linkInstance == null ? null : linkInstance.GetLinkDocument();
            if (linkDocument == null)
            {
                throw new UserFacingException(
                    string.Format("The Revit link '{0}' was not found in the active project or is not loaded. Press Refresh and choose the link again.", linkDisplayName));
            }

            List<RoomEntry> rooms = new FilteredElementCollector(linkDocument)
                .OfClass(typeof(SpatialElement))
                .OfType<Room>()
                .Where(room => room.Area > 0) // skips rooms that are not placed or not enclosed
                .Select(room => CreateEntry(room))
                .ToList();

            if (rooms.Count == 0)
            {
                throw new UserFacingException(string.Format("The link '{0}' contains no placed rooms.", linkDisplayName));
            }

            return new LinkedRoomLocator(linkInstance.GetTotalTransform().Inverse, rooms);
        }

        /// <summary>The room containing the element at <paramref name="hostPoint"/> (host coordinates), or null.</summary>
        public Room FindRoom(XYZ hostPoint)
        {
            foreach (double offsetFeet in ProbeOffsetsFeet)
            {
                XYZ hostProbe = new XYZ(hostPoint.X, hostPoint.Y, hostPoint.Z - offsetFeet);
                XYZ linkProbe = _hostToLinkTransform.OfPoint(hostProbe);

                foreach (RoomEntry entry in _rooms)
                {
                    if (entry.MayContain(linkProbe) && entry.Room.IsPointInRoom(linkProbe))
                    {
                        return entry.Room;
                    }
                }
            }

            return null;
        }

        private static RoomEntry CreateEntry(Room room)
        {
            BoundingBoxXYZ box = room.get_BoundingBox(null);
            return new RoomEntry
            {
                Room = room,
                Min = box == null ? null : box.Min,
                Max = box == null ? null : box.Max
            };
        }
    }
}
