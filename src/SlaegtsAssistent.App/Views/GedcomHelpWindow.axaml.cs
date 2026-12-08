using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.App.ViewModels;

namespace SlaegtsAssistent.App.Views;

public partial class GedcomHelpWindow : Window
{
    private bool _previewAdapterReady;
    private GedcomHelpViewModel? _viewModel;

    public GedcomHelpWindow()
    {
        InitializeComponent();
        SafePreviewWebViewController.Attach(PreviewWebView, this);
        DataContextChanged += HandleDataContextChanged;
        Closed += HandleClosed;
        Application.Current?.ActualThemeVariantChanged += HandleThemeVariantChanged;
        PreviewWebView.AdapterCreated += (_, _) =>
        {
            _previewAdapterReady = true;
            RefreshPreview();
        };
        PreviewWebView.AdapterDestroyed += (_, _) => _previewAdapterReady = false;
    }

    private void RefreshPreview()
    {
        if (_previewAdapterReady && _viewModel is { } viewModel)
        {
            PreviewWebView.NavigateToString(CheatSheetPreviewTheme.Apply(viewModel.PreviewHtmlDocument));
        }
    }

    private void HandleDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= HandleTopicChanged;
        _viewModel = DataContext as GedcomHelpViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += HandleTopicChanged;
        RefreshPreview();
    }

    private void HandleTopicChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GedcomHelpViewModel.PreviewHtmlDocument)) RefreshPreview();
    }

    private void HandleThemeVariantChanged(object? sender, EventArgs e)
    {
        RefreshPreview();
    }

    private void HandleClosed(object? sender, EventArgs e)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= HandleTopicChanged;
        Application.Current?.ActualThemeVariantChanged -= HandleThemeVariantChanged;
    }
}
