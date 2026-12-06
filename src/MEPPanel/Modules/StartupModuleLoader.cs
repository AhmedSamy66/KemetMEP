using System;
using System.Collections.Generic;
using System.Reflection;
using Autodesk.Revit.UI;
using MEPPanel.Infrastructure;
using MEPPanel.Services;

namespace MEPPanel.Modules
{
    /// <summary>
    /// Starts and stops the add-ins of <see cref="StartupModuleCatalog"/> exactly like Revit would do for an
    /// "Application" manifest entry: create the class, call OnStartup at startup and OnShutdown when Revit closes.
    /// A module that is not installed or fails to start is logged and skipped; it never stops the host.
    /// </summary>
    internal static class StartupModuleLoader
    {
        private static readonly List<KeyValuePair<string, IExternalApplication>> Running =
            new List<KeyValuePair<string, IExternalApplication>>();

        /// <param name="getPanel">Creates (or returns) a panel with the given title in the Kemet MEP tab.</param>
        public static void StartAll(UIControlledApplication application, IReadOnlyList<string> searchDirs,
                                    Func<string, RibbonPanel> getPanel)
        {
            foreach (StartupModuleDef def in StartupModuleCatalog.All)
            {
                string path = AddinLocator.Find(def.Dll, searchDirs);
                if (path == null)
                {
                    Log.Info("Module '" + def.DisplayName + "' skipped: " + def.Dll + " not found.");
                    continue;
                }

                try
                {
                    Assembly assembly = Assembly.LoadFrom(path);
                    Type type = assembly.GetType(def.ClassName, true);
                    var module = (IExternalApplication)Activator.CreateInstance(type);

                    // Convention: a module that builds ribbon buttons exposes "void SetRibbonPanel(RibbonPanel)" and gets
                    // its panel from the host, so tab and panel names live in the host only.
                    MethodInfo setPanel = type.GetMethod("SetRibbonPanel", new[] { typeof(RibbonPanel) });
                    if (setPanel != null)
                        setPanel.Invoke(module, new object[] { getPanel(def.PanelTitle) });

                    Result result = module.OnStartup(application);
                    if (result == Result.Succeeded)
                    {
                        Running.Add(new KeyValuePair<string, IExternalApplication>(def.DisplayName, module));
                        Log.Info("Module '" + def.DisplayName + "' started.");
                    }
                    else
                    {
                        Log.Error("Module '" + def.DisplayName + "' returned " + result + " from OnStartup.");
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("Module '" + def.DisplayName + "' could not be started", ex);
                }
            }
        }

        public static void ShutdownAll(UIControlledApplication application)
        {
            for (int i = Running.Count - 1; i >= 0; i--) // reverse start order
            {
                try
                {
                    Running[i].Value.OnShutdown(application);
                }
                catch (Exception ex)
                {
                    Log.Error("Module '" + Running[i].Key + "' failed on shutdown", ex);
                }
            }
            Running.Clear();
        }
    }
}
