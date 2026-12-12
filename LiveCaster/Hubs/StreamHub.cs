using Microsoft.AspNetCore.SignalR;
using LiveCaster.Services;
using LiveCaster.Models;
namespace LiveCaster.Hubs;

public sealed class StreamHub : Hub
{
    private readonly SessionRegistry _sessions;

    public StreamHub(SessionRegistry sessions) => _sessions = sessions;

    private static string Group(string code) => $"watch:{code.ToUpperInvariant()}";

    public async Task RegisterPresenter(string code)
    {
        _sessions.RegisterPresenter(code, Context.ConnectionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(code));
    }

    public async Task PublishState(SessionState state)
    {
        _sessions.UpdateState(state);
        // Everyone in the session group except the presenter's own connection.
        await Clients.GroupExcept(Group(state.Code), Context.ConnectionId).SendAsync("session-state", state);
    }

    public async Task EndBroadcast(string code)
    {
        if (_sessions.GetState(code) is { } state)
        {
            _sessions.UpdateState(state with { Live = false });
        }
        await Clients.Group(Group(code)).SendAsync("session-ended", code);
    }

    // ---------- Audience ----------

    public async Task WatcherHello(string code)
    {
        code = code.ToUpperInvariant();
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(code));

        var state = _sessions.GetState(code);
        var presenter = _sessions.GetPresenterConnection(code);

        if (presenter is not null && state?.Live == true)
        {
            // Snapshot now, plus tell the presenter to open a WebRTC offer for this viewer.
            await Clients.Caller.SendAsync("session-state", state);
            await Clients.Client(presenter).SendAsync("watcher-joined", Context.ConnectionId);
        }
        else
        {
            await Clients.Caller.SendAsync("session-not-live", code);
        }
    }

    // ---------- Signaling relay (whole-SDP, ICE gathered before send) ----------

    public Task SendOffer(string watcherConnectionId, string sdpJson) =>
        Clients.Client(watcherConnectionId).SendAsync("offer", sdpJson);

    public async Task SendAnswer(string code, string sdpJson)
    {
        var presenter = _sessions.GetPresenterConnection(code);
        if (presenter is not null)
            await Clients.Client(presenter).SendAsync("answer", Context.ConnectionId, sdpJson);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // If a presenter tab closes, viewers see "session not live".
        var entryKey = _sessions.GetEntryKey(Context.ConnectionId);
        if (entryKey is not null)
        {
            _sessions.UnregisterPresenter(entryKey, Context.ConnectionId);
            await Clients.Group(Group(entryKey)).SendAsync("session-ended", entryKey);
        }
        await base.OnDisconnectedAsync(exception);
    }
}