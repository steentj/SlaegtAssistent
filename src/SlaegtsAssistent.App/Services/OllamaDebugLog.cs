using System;
using System.Collections.Generic;

namespace SlaegtsAssistent.App.Services;

internal sealed record OllamaDebugEntry(DateTimeOffset StartedAt, string Model, string Endpoint,
    string Request, string? Response, int? StatusCode, string? Error);

internal sealed class OllamaDebugLog
{
    private readonly Queue<OllamaDebugEntry> _entries = new();
    private readonly object _gate = new();
    private volatile bool _isEnabled;

    public event Action? Changed;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value) return;
            _isEnabled = value;
            Changed?.Invoke();
        }
    }

    public void Add(OllamaDebugEntry entry)
    {
        lock (_gate)
        {
            _entries.Enqueue(entry);
            if (_entries.Count > 100) _entries.Dequeue();
        }
        Changed?.Invoke();
    }

    public OllamaDebugEntry[] Read()
    {
        lock (_gate) return _entries.ToArray();
    }
}
