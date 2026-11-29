using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GedcomChecker.Core;

namespace GedcomChecker.App.ViewModels;

public sealed partial class SourceViewModel(Texts texts, GedcomDocument document, string fileName, int line) : ObservableObject
{
    private const int PageSize = 51;
    private int start = Math.Max(1, line - 12);
    public Texts Texts { get; } = texts;
    public string Title => fileName + " · " + Texts["ReadOnly"];
    public int End => Math.Min(document.Lines.Count, start + PageSize - 1);
    public string Range => Texts.Get("PageRange", start, End, document.Lines.Count);
    public IReadOnlyList<ContextLine> Lines => Enumerable.Range(start, Math.Max(0, End - start + 1))
        .Select(number => new ContextLine(number, document.Lines[number - 1], number == line)).ToArray();

    [RelayCommand(CanExecute = nameof(HasPrevious))]
    private void Previous() => Move(Math.Max(1, start - PageSize));

    [RelayCommand(CanExecute = nameof(HasNext))]
    private void Next() => Move(End + 1);

    private bool HasPrevious() => start > 1;
    private bool HasNext() => End < document.Lines.Count;

    private void Move(int first)
    {
        start = first;
        OnPropertyChanged(nameof(Lines));
        OnPropertyChanged(nameof(Range));
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }
}
