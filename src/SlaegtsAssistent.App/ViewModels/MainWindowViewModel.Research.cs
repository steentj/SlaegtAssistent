using SlaegtsAssistent.App.Services;

namespace SlaegtsAssistent.App.ViewModels;

public partial class MainWindowViewModel
{
    private ResearchViewModel? _research;
    private string _researchLanguageModel = "gemma4:12b";
    private string _researchDecisionModel = "nimble:latest";
    private bool _useResearchDecisionModel;

    public ResearchViewModel Research
    {
        get
        {
            if (_research is not null) return _research;
            _research = new ResearchViewModel(GetResearchContext, CreateCurrentSettings, OpenGraphPerson);
            _research.RefreshContext();
            return _research;
        }
    }

    private ResearchContext? GetResearchContext()
    {
        var workspace = StandardMarkdownOutputFolder;
        var root = FamilyTreeView.SelectedNode?.PersonId ?? FamilyTreeView.ProbandId;
        if (IsImporting || string.IsNullOrWhiteSpace(workspace) || workspace != _graphWorkspace ||
            _treeSource is null || _treeIndex is null || root is null || _treeIndex.Find(root) is null)
            return null;
        return new ResearchContext(workspace, _treeSource, _treeIndex, root);
    }

    private void ApplyResearchSettings(AppSettings settings)
    {
        _researchLanguageModel = settings.ResearchLanguageModel;
        _researchDecisionModel = settings.ResearchDecisionModel;
        _useResearchDecisionModel = settings.UseResearchDecisionModel;
        _research?.InvalidateSuggestion();
    }
}
