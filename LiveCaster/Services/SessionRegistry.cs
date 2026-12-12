

using System.Collections.Concurrent;
using LiveCaster.Models;

namespace LiveCaster.Services;

/// <summary>In-memory store of sessions. Swap for Redis/db if you scale out.</summary>
public sealed class SessionRegistry
{
    private sealed record Entry(string? PresenterConnectionId, SessionState? State);

    private readonly ConcurrentDictionary<string, Entry> _sessions = new(StringComparer.OrdinalIgnoreCase);

    public void RegisterPresenter(string code, string connectionId) =>
        _sessions.AddOrUpdate(code,
            _ => new Entry(connectionId, null),
            (_, e) => e with { PresenterConnectionId = connectionId });

    public string? GetEntryKey(string connectionId)
    {
        var entry = _sessions.FirstOrDefault(kvp => kvp.Value.PresenterConnectionId == connectionId);
        return entry.Key;
    }
    public void UnregisterPresenter(string code, string connectionId)
    {
        
        if (_sessions.TryGetValue(code, out var e) && e.PresenterConnectionId == connectionId)
            _sessions.TryUpdate(code, e with { PresenterConnectionId = null }, e);
    }

    public void UpdateState(SessionState state) =>
        _sessions.AddOrUpdate(state.Code,
            _ => new Entry(null, state),
            (_, e) => e with { State = state });

    public string? GetPresenterConnection(string code) =>
        _sessions.TryGetValue(code, out var e) ? e.PresenterConnectionId : null;

    public SessionState? GetState(string code) =>
        _sessions.TryGetValue(code, out var e) ? e.State : null;
}