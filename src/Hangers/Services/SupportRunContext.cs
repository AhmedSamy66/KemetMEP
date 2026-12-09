using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using KemetKit;
using Hangers.Models;
using Hangers.Services.Strategies;

namespace Hangers.Services
{
    /// <summary>Everything one Create / Update run needs, prepared once by SupportRunService.</summary>
    internal sealed class SupportRunContext
    {
        public UIDocument UiDocument { get; set; }
        public Document Document { get; set; }
        /// <summary>Where the MEP elements live: the active document or a linked document.</summary>
        public Document SourceDocument { get; set; }
        /// <summary>Transform from the source document to the host (identity for the active document).</summary>
        public Transform ToHost { get; set; }
        public RevitLinkInstance Link { get; set; }
        public FamilySymbol Symbol { get; set; }
        public SupportSettings Settings { get; set; }
        public SupportStrategy Strategy { get; set; }
        /// <summary>Shared by every strategy of the run (Update makes one per family found on the elements).</summary>
        public SlabProbeService SlabProbe { get; set; }
        public AlignmentLockService LockService { get; set; }
        public RunReport Report { get; set; }
        public IProgressReporter Progress { get; set; }

        /// <summary>Supports can only be locked to elements of the active document.</summary>
        public bool CanLock
        {
            get { return !Settings.UseLinkedFile && LockService != null && LockService.IsAvailable; }
        }

        public void ReportProgress(int done, int total, string text)
        {
            ThrowIfCancelled();
            if (Progress != null) Progress.Report(done, total, text);
        }

        public void ThrowIfCancelled()
        {
            if (Progress != null && Progress.IsCancelled) throw new OperationCanceledException();
        }
    }
}
