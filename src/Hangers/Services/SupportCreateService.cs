using System.Collections.Generic;
using System.Linq;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services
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
            // Elements that already have a support of any family of this category: Create leaves their runs to Update, instead of
            // placing a second set on top (old add-in: every Create placed everything again).
            HashSet<int> supported = new HashSet<int>(ExistingSupportService.ByFamilies(
                _context.Document, HangersFamilies.NamesFor(_context.Settings.Category)).Keys);
            List<SupportTarget> targets = _targetService.SelectTargets(
                _targetService.BuildTargets(_targetService.CollectChosenCurves()), supported);

            if (targets.Count == 0)
            {
                _context.Report.Notes.Add(_context.Settings.SelectedOnly
                    ? "No selected element matched the chosen category and filters. Select the elements in Revit (the window can stay open) and click Create again."
                    : "No element matched the chosen category and filters.");
                return;
            }

            // The supports are laid out along whole straight runs, not element by element (see Models.StraightRun).
            List<StraightRun> runs = new StraightRunService(_context).BuildRuns(targets);
            int done = 0;
            foreach (StraightRun run in runs)
            {
                _context.ReportProgress(++done, runs.Count, _context.Settings.Category + " " + run.FirstMember.SourceElementId);

                if (run.Members.Any(member => supported.Contains(member.SourceElementId)))
                {
                    _context.Report.AlreadySupportedCount++;
                    continue;
                }

                List<double> layout = _placementService.CreateInitialLayout(run);
                if (layout.Count == 0)
                {
                    _context.Report.TooShortCount++;
                    continue;
                }
                _placementService.PlaceSupports(run, layout);
            }
        }
    }
}
