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

        /// <summary>
        /// Call from OnShutdown (and after a failed OnStartup). Never throws (Revit may already be closing).
        /// Each server is removed on its own, so one failure does not keep the others; buffers are always released.
        /// </summary>
        public static void Unregister(params IDirectContext3DServer[] servers)
        {
            if (servers == null) return;

            MultiServerService service = null;
            try
            {
                service = ExternalServiceRegistry.GetService(ExternalServices.BuiltInExternalServices.DirectContext3DService)
                          as MultiServerService;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[Dc3D] DirectContext3D service: " + ex.Message); }

            foreach (IDirectContext3DServer s in servers)
            {
                if (s == null) continue;
                try
                {
                    if (service != null && service.IsRegisteredServerId(s.GetServerId())) service.RemoveServer(s.GetServerId());
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[Dc3D] RemoveServer: " + ex.Message); }

                Dc3DServerBase b = s as Dc3DServerBase;
                if (b != null) b.ReleaseBuffers();
            }
        }
    }
}
