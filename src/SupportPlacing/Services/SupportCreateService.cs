using System.Collections.Generic;
using SupportPlacing.Models;

namespace SupportPlacing.Services
{
    /// <summary>"Create": places supports on the selected (or all) elements of the chosen category.</summary>
    internal sealed class SupportCreateService
    {
        private readonly SupportRunContext _context;
        private readonly SupportTargetService _targetService;
        private readonly SupportPlacementService _placementService;

        public SupportCreateService(SupportRunContext context, SupportTargetService targetService, SupportPlacementService placementService)
        {
            _context = context;
            _targetService = targetService;
            _placementService = placementService;
        }

        public void CreateSupports()
        {
            List<SupportTarget> targets = _targetService.SelectTargets(
                _targetService.BuildTargets(_targetService.CollectCurvesToCreate()));

            if (targets.Count == 0)
            {
                _context.Report.Notes.Add(_context.Settings.SelectedOnly
                    ? "No selected element matched the chosen category and filters. Select the elements in Revit (the window can stay open) and click Create again."
                    : "No element matched the chosen category and filters.");
                return;
            }

            int done = 0;
            foreach (SupportTarget target in targets)
            {
                _context.ReportProgress(++done, targets.Count, _context.Settings.Category + " " + target.SourceElementId);

                List<double> layout = _placementService.CreateInitialLayout(target);
                if (layout.Count == 0)
                {
                    _context.Report.TooShortCount++;
                    continue;
                }
                _placementService.PlaceSupports(target, layout);
            }
        }
    }
}
