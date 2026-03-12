using System.Text.Json;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class HistoryService
{
    private const int MaxEntries = 50;

    private readonly AppPathsService _paths;
    private HistoryState _state = new();

    public HistoryService(AppPathsService paths)
    {
        _paths = paths;
        Load();
    }

    public IReadOnlyList<HistoryEntry> Entries => _state.Entries;

    public bool CanUndo => _state.Position > 0;

    public bool CanRedo => _state.Position < _state.Entries.Count;

    public void Push(HistoryEntry entry)
    {
        if (_state.Position < _state.Entries.Count)
        {
            _state.Entries.RemoveRange(_state.Position, _state.Entries.Count - _state.Position);
        }

        _state.Entries.Add(entry);

        if (_state.Entries.Count > MaxEntries)
        {
            var extra = _state.Entries.Count - MaxEntries;
            _state.Entries.RemoveRange(0, extra);
            _state.Position = Math.Max(0, _state.Position - extra);
        }

        _state.Position = _state.Entries.Count;
        Save();
    }

    public bool TryUndo(out HistoryEntry? entry)
    {
        if (!CanUndo)
        {
            entry = null;
            return false;
        }

        _state.Position -= 1;
        entry = _state.Entries[_state.Position];
        Save();
        return true;
    }

    public bool TryRedo(out HistoryEntry? entry)
    {
        if (!CanRedo)
        {
            entry = null;
            return false;
        }

        entry = _state.Entries[_state.Position];
        _state.Position += 1;
        Save();
        return true;
    }

    public string GetPointerSummary() => $"{_state.Position}/{_state.Entries.Count}";

    private void Load()
    {
        if (!File.Exists(_paths.HistoryFile))
        {
            _state = new HistoryState();
            return;
        }

        try
        {
            var loaded = JsonSerializer.Deserialize<HistoryState>(File.ReadAllText(_paths.HistoryFile), JsonDefaults.SerializerOptions);
            _state = loaded ?? new HistoryState();
            _state.Position = Math.Clamp(_state.Position, 0, _state.Entries.Count);
        }
        catch
        {
            _state = new HistoryState();
        }
    }

    private void Save()
    {
        File.WriteAllText(_paths.HistoryFile, JsonSerializer.Serialize(_state, JsonDefaults.SerializerOptions));
    }
}
