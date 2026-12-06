using System;
using Autodesk.Revit.DB.DirectContext3D;
using Autodesk.Revit.DB.ExternalService;

namespace Kemet.Dc3D
{
    /// <summary>Adds the servers to Revit's DirectContext3D service (and makes them active) and removes them again.</summary>
    internal static class Dc3DRegistry
    {
        /// <summary>
        /// Call from OnStartup. A server must be BOTH added to the service and in the active list; adding alone draws nothing.
        /// </summary>
        public static void Register(params IDirectContext3DServer[] servers)
        {
            var service = ExternalServiceRegistry.GetService(ExternalServices.BuiltInExternalServices.DirectContext3DService)
                          as MultiServerService;
            if (service == null) throw new InvalidOperationException("DirectContext3D service is not available.");

            foreach (IDirectContext3DServer s in servers) service.AddServer(s);

            var active = service.GetActiveServerIds();
            foreach (IDirectContext3DServer s in servers) active.Add(s.GetServerId());
            service.SetActiveServers(active);
        }

        /// <summary>Call from OnShutdown. Never throws (Revit may already be closing).</summary>
        public static void Unregister(params IDirectContext3DServer[] servers)
        {
            if (servers == null) return;
            try
            {
                var service = ExternalServiceRegistry.GetService(ExternalServices.BuiltInExternalServices.DirectContext3DService)
                              as MultiServerService;
                if (service == null) return;
                foreach (IDirectContext3DServer s in servers)
                {
                    if (s != null) service.RemoveServer(s.GetServerId());
                    Dc3DServerBase b = s as Dc3DServerBase;
                    if (b != null) b.ReleaseBuffers();
                }
            }
            catch { /* Revit is closing */ }
        }
    }
}
