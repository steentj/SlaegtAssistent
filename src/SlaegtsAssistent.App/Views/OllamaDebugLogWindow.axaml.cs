using System;
using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using SlaegtsAssistent.App.Services;

namespace SlaegtsAssistent.App.Views;

internal partial class OllamaDebugLogWindow : Window
{
    private readonly OllamaDebugLog _log;
    private bool _closed;

    public OllamaDebugLogWindow(OllamaDebugLog log)
    {
        InitializeComponent();
        _log = log;
        _log.Changed += OnLogChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _log.Changed -= OnLogChanged;
        };
        RefreshLog();
    }

    private void OnLogChanged() => Dispatcher.UIThread.Post(RefreshLog);

    private void RefreshLog()
    {
        if (_closed) return;
        var entries = _log.Read();
        LogStatus.Text = _log.IsEnabled
            ? $"Logning er slået til · {entries.Length} kald i denne session"
            : "Logning er slået fra. Slå den til under Indstillinger → Lokal forskningsassistent.";
        var text = new StringBuilder();
        foreach (var entry in entries)
        {
            if (text.Length > 0) text.AppendLine().AppendLine();
            text.AppendLine($"{entry.Model} · POST {entry.Endpoint} · {entry.StartedAt:dd-MM-yyyy HH:mm:ss}");
            text.AppendLine("Prompt (JSON)");
            AppendBody(text, entry.Request);
            text.AppendLine();
            text.AppendLine(entry.StatusCode is { } code ? $"Svar (HTTP {code})" : "Svar");
            AppendBody(text, entry.Response ?? "Der blev ikke modtaget et svar.", renderChatContent: entry.Endpoint == "/api/chat");
            if (entry.Error is not null) text.AppendLine().Append(entry.Error);
        }
        LogText.Text = text.ToString();
    }

    private static void AppendBody(StringBuilder text, string body, bool renderChatContent = false)
    {
        var formatted = FormatBody(body, renderChatContent, out var chatContent);
        text.Append(formatted ?? body);
        if (chatContent is not null)
            text.AppendLine().AppendLine().AppendLine("Modellens JSON-indhold").Append(chatContent);
    }

    private static string? FormatBody(string body, bool renderChatContent, out string? chatContent)
    {
        chatContent = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var formatted = FormatJson(root);
            if (renderChatContent &&
                root.ValueKind == JsonValueKind.Object && root.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.Object && message.TryGetProperty("content", out var content) &&
                content.ValueKind == JsonValueKind.String && content.GetString() is { } value &&
                value.AsSpan().TrimStart() is ['{' or '[', ..])
            {
                chatContent = FormatBody(value, false, out _);
            }
            return formatted;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string FormatJson(JsonElement element)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
            {
                Indented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                NewLine = Environment.NewLine,
            }))
        {
            element.WriteTo(writer);
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
