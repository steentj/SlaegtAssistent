using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace GedcomChecker.App.Views;

public sealed partial class IntroductionWindow : Window
{
    public IntroductionWindow()
    {
        InitializeComponent();
        CloseButton.Command = new RelayCommand(Close);
    }
}
