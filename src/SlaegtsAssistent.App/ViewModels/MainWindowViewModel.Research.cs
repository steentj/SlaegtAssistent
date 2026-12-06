using SlaegtsAssistent.App.Services;

namespace SlaegtsAssistent.App.ViewModels;

public partial class MainWindowViewModel
{
    private ResearchViewModel? _research;
    private string _researchLanguageModel = "gemma4:12b";
    private string _researchDecisionModel = "nimble:latest";
    private bool _useResearchDecisionModel;
    internal OllamaDebugLog OllamaLog { get; } = new();

    public ResearchViewModel Research
    {
        get
        {
            if (_research is not null) return _research;
            _research = new ResearchViewModel(GetResearchContext, CreateCurrentSettings, OpenGraphPerson,
                new OllamaResearchClient(OllamaLog));
            _research.RefreshContext();
            return _research;
        }
    }

    private ResearchContext? GetResearchContext()
    {
        var workspace = StandardMarkdownOutputFolder;
        if (IsImporting || string.IsNullOrWhiteSpace(workspace) || workspace != _graphWorkspace ||
            _treeSource is null || _treeIndex is null)
            return null;

        var root = _treeIndex.Find(FamilyTreeView.SelectedNode?.PersonId) ??
            _treeIndex.Find(SelectedPerson?.RecordId) ?? _treeIndex.Find(FamilyTreeView.ProbandId);
        return root is null ? null : new ResearchContext(workspace, _treeSource, _treeIndex, root.Id);
    }

    private void ApplyResearchSettings(AppSettings settings)
    {
        _researchLanguageModel = settings.ResearchLanguageModel;
        _researchDecisionModel = settings.ResearchDecisionModel;
        _useResearchDecisionModel = settings.UseResearchDecisionModel;
        OllamaLog.IsEnabled = settings.LogOllamaCalls;
        _research?.InvalidateSuggestion();
    }
}
