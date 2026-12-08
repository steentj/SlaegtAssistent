using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SlaegtsAssistent.Core.FamilyTrees;

namespace SlaegtsAssistent.App.ViewModels;

public partial class FamilyTreeDiagramViewModel : ViewModelBase
{
    private FamilyTreeIndex? _index;
    private string? _probandId;
    private readonly HashSet<string> _expanded = [""];

    [ObservableProperty] private FamilyTreeDiagram? diagram;
    [ObservableProperty] private bool isHorizontal;
    [ObservableProperty] private int directionIndex;
    [ObservableProperty] private string status = "Indlæs en GEDCOM-fil for at vise slægtstræet.";

    public string ProbandText => _index?.Find(_probandId) is { } person ? $"Proband: {person.Name}" : "Ingen proband valgt";

    public bool IsVertical
    {
        get => !IsHorizontal;
        set { if (value) IsHorizontal = false; }
    }

    partial void OnIsHorizontalChanged(bool value) => OnPropertyChanged(nameof(IsVertical));
    partial void OnDirectionIndexChanged(int value) => Refresh();

    public void SetTree(FamilyTreeIndex? index, string? probandId)
    {
        if (ReferenceEquals(_index, index) && _probandId == probandId) return;
        if (_probandId != probandId || index is null)
        {
            _expanded.Clear();
            _expanded.Add("");
        }
        _index = index;
        _probandId = probandId;
        Refresh();
        OnPropertyChanged(nameof(ProbandText));
    }

    [RelayCommand]
    private void Toggle(FamilyTreeDiagramNode? node)
    {
        if (node?.CanToggle != true) return;
        if (!_expanded.Add(node.Key)) _expanded.Remove(node.Key);
        Refresh();
    }

    private void Refresh()
    {
        Diagram = FamilyTreeDiagram.Build(_index, _probandId, _expanded, (FamilyTreeDirection)DirectionIndex);
        Status = Diagram.Nodes.Count > 0 ? "" : _index is null || _index.People.Count == 0
            ? "Indlæs en GEDCOM-fil for at vise slægtstræet."
            : "Vælg en person fra GEDCOM-filen som proband.";
    }
}
