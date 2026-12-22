using CKN.Sdk.Game.Lockstep;

namespace CKN.Sdk.Game.Tests.Lockstep;

public class DesyncDetectorTests
{
    [Fact]
    public void Authoritative_mode_compares_in_any_arrival_order()
    {
        var detector = new DesyncDetector(3, ChecksumMode.Authoritative, checksumInterval: 10);
        Assert.Equal(LockstepError.None, detector.ReportClient(0, 10, 0xAA));
        Assert.Equal(LockstepError.None, detector.ReportClient(1, 10, 0xBB));
        Assert.Equal(0, detector.PendingEventCount);
        Assert.Equal(LockstepError.None, detector.ReportAuthoritative(10, 0xAA));
        Assert.True(detector.TryDequeue(out DesyncEvent desync));
        Assert.Equal(new DesyncEvent(10, 1, 0xBB, 0xAA, true), desync);
        Assert.False(detector.TryDequeue(out _));

        Assert.Equal(LockstepError.None, detector.ReportClient(2, 10, 0xCC));
        Assert.True(detector.TryDequeue(out desync));
        Assert.Equal(2, desync.PlayerSlot);
        Assert.Equal(1, detector.GetDesyncCount(1));
        Assert.Equal(1, detector.GetDesyncCount(2));
        Assert.Equal(0, detector.GetDesyncCount(0));
    }

    [Fact]
    public void Duplicates_are_idempotent_and_conflicts_are_reported()
    {
        var detector = new DesyncDetector(2);
        Assert.Equal(LockstepError.None, detector.ReportClient(0, 20, 5));
        Assert.Equal(LockstepError.None, detector.ReportClient(0, 20, 5));
        Assert.Equal(LockstepError.DuplicateConflict, detector.ReportClient(0, 20, 6));
        Assert.Equal(LockstepError.None, detector.ReportAuthoritative(20, 5));
        Assert.Equal(LockstepError.None, detector.ReportAuthoritative(20, 5));
        Assert.Equal(LockstepError.DuplicateConflict, detector.ReportAuthoritative(20, 7));
        Assert.Equal(0, detector.PendingEventCount);
    }

    [Fact]
    public void Invalid_stale_and_far_future_checkpoints_are_rejected()
    {
        var detector = new DesyncDetector(2, checksumInterval: 10, windowCheckpoints: 4);
        Assert.Equal(LockstepError.InvalidSlot, detector.ReportClient(2, 10, 1));
        Assert.Equal(LockstepError.InvalidTurn, detector.ReportClient(0, 15, 1));
        Assert.Equal(LockstepError.InvalidTurn, detector.ReportClient(0, -10, 1));
        Assert.Equal(LockstepError.None, detector.ReportClient(0, 100, 1));
        Assert.Equal(LockstepError.TurnOutOfWindow, detector.ReportClient(0, 150, 1));
        Assert.Equal(LockstepError.None, detector.ReportClient(0, 140, 1));
        Assert.Equal(LockstepError.StaleTurn, detector.ReportClient(1, 100, 1));
        Assert.Equal(LockstepError.None, detector.ReportClient(1, 110, 1));
        Assert.Equal(LockstepError.InvalidTurn, detector.ReportAuthoritative(7, 1));
    }

    [Fact]
    public void Majority_mode_flags_minorities_and_splits()
    {
        var detector = new DesyncDetector(4, ChecksumMode.Majority, checksumInterval: 5);
        detector.ReportClient(0, 5, 1);
        detector.ReportClient(1, 5, 1);
        detector.ReportClient(2, 5, 1);
        Assert.Equal(0, detector.PendingEventCount);
        detector.ReportClient(3, 5, 9);
        Assert.True(detector.TryDequeue(out DesyncEvent minority));
        Assert.Equal(new DesyncEvent(5, 3, 9, 1, true), minority);
        Assert.False(detector.TryDequeue(out _));

        detector.ReportClient(0, 10, 1);
        detector.ReportClient(1, 10, 1);
        detector.ReportClient(2, 10, 2);
        detector.ReportClient(3, 10, 2);
        int split = 0;
        while (detector.TryDequeue(out DesyncEvent e))
        {
            Assert.False(e.HasExpectedHash);
            split++;
        }

        Assert.Equal(4, split);
        Assert.Throws<InvalidOperationException>(() => detector.ReportAuthoritative(10, 1));
    }

    [Fact]
    public void Majority_mode_ignores_disconnected_players_and_resolves_withheld_reports_on_eviction()
    {
        var detector = new DesyncDetector(3, ChecksumMode.Majority, checksumInterval: 1, windowCheckpoints: 2);
        detector.SetConnected(2, false);
        detector.ReportClient(0, 0, 4);
        detector.ReportClient(1, 0, 4);
        Assert.Equal(0, detector.PendingEventCount);

        detector.SetConnected(2, true);
        detector.ReportClient(0, 1, 4);
        detector.ReportClient(1, 1, 5);
        Assert.Equal(0, detector.PendingEventCount);
        detector.ReportClient(0, 3, 4);
        Assert.Equal(2, detector.PendingEventCount);
    }

    [Fact]
    public void Event_queue_is_bounded()
    {
        var detector = new DesyncDetector(1, ChecksumMode.Authoritative, checksumInterval: 1, windowCheckpoints: 8);
        for (int turn = 0; turn < DesyncDetector.MaxQueuedEvents + 10; turn++)
        {
            detector.ReportAuthoritative(turn, 1);
            detector.ReportClient(0, turn, 2);
        }

        Assert.Equal(DesyncDetector.MaxQueuedEvents, detector.PendingEventCount);
        Assert.Equal(10, detector.DroppedEventCount);
        Assert.Equal(DesyncDetector.MaxQueuedEvents + 10, detector.GetDesyncCount(0));
    }

    [Fact]
    public void Constructor_and_event_equality()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DesyncDetector(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DesyncDetector(2, (ChecksumMode)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DesyncDetector(2, checksumInterval: 0));
        var detector = new DesyncDetector(2, ChecksumMode.Majority, 10, 3);
        Assert.Equal(ChecksumMode.Majority, detector.Mode);
        Assert.Equal(10, detector.ChecksumInterval);
        Assert.Equal(2, detector.PlayerCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => detector.SetConnected(2, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => detector.GetDesyncCount(5));

        var a = new DesyncEvent(1, 2, 3, 4, true);
        Assert.True(a == new DesyncEvent(1, 2, 3, 4, true));
        Assert.True(a != new DesyncEvent(1, 2, 3, 4, false));
        Assert.True(a.Equals((object)new DesyncEvent(1, 2, 3, 4, true)));
        Assert.Equal(a.GetHashCode(), new DesyncEvent(1, 2, 3, 4, true).GetHashCode());
        Assert.Equal(3UL, a.ReportedHash);
        Assert.Equal(4UL, a.ExpectedHash);
        Assert.Equal(1, a.Turn);
    }

    [Fact]
    public void Collector_and_buffer_guard_arguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TurnCollector(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TurnCollector(2, inputDelay: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TurnCollector(2, firstTurn: -1));
        var collector = new TurnCollector(2, firstTurn: 100);
        Assert.Equal(100, collector.OpenTurn);
        Assert.Equal(2, collector.PlayerCount);
        Assert.Equal(16, collector.MaxInputDelay);
        Assert.False(collector.IsConnected(9));
        Assert.Throws<ArgumentOutOfRangeException>(() => collector.SetConnected(2, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => collector.GetViolationCount(2));
        Assert.Equal(100, collector.CloseTurn().Turn);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TurnBuffer(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TurnBuffer(0, 0));
        Assert.Throws<ArgumentNullException>(() => new TurnBuffer().TryAdd(null!));
        Assert.Throws<ArgumentNullException>(() => LockstepCodec.Encode((TurnBundle)null!));
        Assert.Throws<ArgumentNullException>(() => LockstepCodec.TryDecode(ReadOnlySpan<byte>.Empty, null!, out _));
    }
}
