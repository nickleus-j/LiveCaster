using System.Collections.Concurrent;
using LiveCaster.Hubs;
using LiveCaster.Models;
using LiveCaster.Services;
using Microsoft.AspNetCore.SignalR;
using Moq;
using NUnit.Framework;

namespace LiveCaster.Tests;

[TestFixture]
public class StreamHubTests
{
    private SessionRegistry _registry = null!;
    private Mock<IHubCallerClients> _clientsMock = null!;
    private Mock<IGroupManager> _groupsMock = null!;
    private Mock<HubCallerContext> _contextMock = null!;
    private Mock<ISingleClientProxy> _groupProxyMock = null!;
    private Mock<ISingleClientProxy> _groupExceptProxyMock = null!;
    private Mock<ISingleClientProxy> _callerProxyMock = null!;
    private Mock<ISingleClientProxy> _presenterProxyMock = null!;
    private Mock<ISingleClientProxy> _watcherProxyMock = null!;
    private StreamHub _hub = null!;

    private const string PresenterConnId = "conn-presenter-1";
    private const string WatcherConnId = "conn-watcher-1";

    [SetUp]
    public void SetUp()
    {
        _registry = new SessionRegistry();

        _clientsMock = new Mock<IHubCallerClients>();
        _groupsMock = new Mock<IGroupManager>();
        _contextMock = new Mock<HubCallerContext>();

        _groupProxyMock = new Mock<ISingleClientProxy>();
        _groupExceptProxyMock = new Mock<ISingleClientProxy>();
        _callerProxyMock = new Mock<ISingleClientProxy>();
        _presenterProxyMock = new Mock<ISingleClientProxy>();
        _watcherProxyMock = new Mock<ISingleClientProxy>();

        _contextMock.Setup(c => c.ConnectionId).Returns(PresenterConnId);

        _clientsMock.Setup(c => c.Group(It.IsAny<string>())).Returns(_groupProxyMock.Object);
        _clientsMock.Setup(c => c.GroupExcept(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>()))
            .Returns(_groupExceptProxyMock.Object);
        _clientsMock.Setup(c => c.Caller).Returns(_callerProxyMock.Object);
        _clientsMock.Setup(c => c.Client(PresenterConnId)).Returns(_presenterProxyMock.Object);
        _clientsMock.Setup(c => c.Client(WatcherConnId)).Returns(_watcherProxyMock.Object);

        _groupsMock
            .Setup(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _hub = new StreamHub(_registry)
        {
            Clients = _clientsMock.Object,
            Groups = _groupsMock.Object,
            Context = _contextMock.Object
        };
    }

    [TearDown]
    public void TearDown()
    {
        _hub.Dispose();
    }

    [Test]
    public async Task RegisterPresenter_RegistersConnectionAndAddsToNormalizedGroup()
    {
        await _hub.RegisterPresenter("abc123");

        Assert.That(_registry.GetPresenterConnection("ABC123"), Is.EqualTo(PresenterConnId));
        _groupsMock.Verify(
            g => g.AddToGroupAsync(PresenterConnId, "watch:ABC123", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task PublishState_UpdatesRegistryAndNotifiesGroupExceptPresenter()
    {
        var state = new SessionState("abc123", "DJ Nova", true, true, true, "Hello!", "© Nova", "br");

        await _hub.PublishState(state);

        Assert.That(_registry.GetState("ABC123"), Is.EqualTo(state));
        _clientsMock.Verify(
            c => c.GroupExcept("watch:ABC123", It.Is<IReadOnlyList<string>>(ids => ids.Count == 1 && ids[0] == PresenterConnId)),
            Times.Once);
        _groupExceptProxyMock.Verify(
            p => p.SendCoreAsync("session-state", It.Is<object?[]>(a => a.Length == 1 && Equals(a[0], state)), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task EndBroadcast_MarksSessionNotLiveAndNotifiesGroup()
    {
        var initial = new SessionState("ABC123", "DJ Nova", true, true, true, "", "", "br");
        _registry.UpdateState(initial);

        await _hub.EndBroadcast("abc123");

        var updated = _registry.GetState("ABC123");
        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.Live, Is.False);
        _groupProxyMock.Verify(
            p => p.SendCoreAsync("session-ended", It.Is<object?[]>(a => a.Length == 1 && (string)a[0]! == "abc123"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task GreetAudience_WhenSessionIsLive_SendsSnapshotAndNotifiesPresenter()
    {
        var state = new SessionState("ABC123", "DJ Nova", true, true, true, "Live now", "", "br");
        _registry.RegisterPresenter("ABC123", PresenterConnId);
        _registry.UpdateState(state);

        _contextMock.Setup(c => c.ConnectionId).Returns(WatcherConnId);

        await _hub.WatcherHello("abc123");

        _groupsMock.Verify(
            g => g.AddToGroupAsync(WatcherConnId, "watch:ABC123", It.IsAny<CancellationToken>()),
            Times.Once);
        _callerProxyMock.Verify(
            p => p.SendCoreAsync("session-state", It.Is<object?[]>(a => a.Length == 1 && Equals(a[0], state)), It.IsAny<CancellationToken>()),
            Times.Once);
        _presenterProxyMock.Verify(
            p => p.SendCoreAsync("watcher-joined", It.Is<object?[]>(a => a.Length == 1 && (string)a[0]! == WatcherConnId), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task GreetAudience_WhenNoActivePresenterOrNotLive_SendsSessionNotLive()
    {
        _registry.UpdateState(new SessionState("ABC123", "DJ Nova", false, true, true, "", "", "br"));
        _contextMock.Setup(c => c.ConnectionId).Returns(WatcherConnId);

        await _hub.WatcherHello("abc123");

        _callerProxyMock.Verify(
            p => p.SendCoreAsync("session-not-live", It.Is<object?[]>(a => a.Length == 1 && (string)a[0]! == "ABC123"), It.IsAny<CancellationToken>()),
            Times.Once);
        _presenterProxyMock.Verify(
            p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task SendOffer_ForwardsSdpToWatcherConnection()
    {
        const string sdp = """{"type":"offer","sdp":"v=0..."}""";

        await _hub.SendOffer(WatcherConnId, sdp);

        _watcherProxyMock.Verify(
            p => p.SendCoreAsync("offer", It.Is<object?[]>(a => a.Length == 1 && (string)a[0]! == sdp), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task SendAnswer_WhenPresenterExists_ForwardsWatcherIdAndSdp()
    {
        const string sdp = """{"type":"answer","sdp":"v=0..."}""";
        _registry.RegisterPresenter("ABC123", PresenterConnId);
        _contextMock.Setup(c => c.ConnectionId).Returns(WatcherConnId);

        await _hub.SendAnswer("ABC123", sdp);

        _presenterProxyMock.Verify(
            p => p.SendCoreAsync(
                "answer",
                It.Is<object?[]>(a => a.Length == 2 && (string)a[0]! == WatcherConnId && (string)a[1]! == sdp),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task OnDisconnectedAsync_WhenPresenterDisconnects_UnregistersAndNotifiesGroup()
    {
        _registry.RegisterPresenter("ABC123", PresenterConnId);

        await _hub.OnDisconnectedAsync(null);

        Assert.That(_registry.GetPresenterConnection("ABC123"), Is.Null);
        _groupProxyMock.Verify(
            p => p.SendCoreAsync("session-ended", It.Is<object?[]>(a => a.Length == 1 && (string)a[0]! == "ABC123"), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}