using CKN.Sdk.Game.Lockstep;
using static CKN.Sdk.Game.Tests.Lockstep.LockstepTestData;

namespace CKN.Sdk.Game.Tests.Lockstep;

public class SequencingTests
{
    [Fact]
    public void Collector_assigns_commands_and_closes_canonical_bundles()
    {
        var collector = new TurnCollector(3);
        Assert.False(collector.IsOpenTurnReady);
        Assert.Equal(SubmitResult.Accepted(0, false), collector.Submit(2, Batch(2, 0, (5, 3), (9, 1))));
        Assert.True(collector.Submit(0, Batch(0, 0, (1, 0))).IsAccepted);
        Assert.False(collector.IsOpenTurnReady);
        Assert.True(collector.Submit(1, EmptyBatch(0)).IsAccepted);
        Assert.True(collector.IsOpenTurnReady);

        TurnBundle bundle = collector.CloseTurn();
        Assert.Equal(0, bundle.Turn);
        Assert.Equal(2, bundle.InputDelay);
        Assert.Equal(new[] { (0, 1u), (2, 5u), (2, 9u) }, bundle.AsSpan().ToArray().Select(c => ((int)c.PlayerSlot, c.Sequence)));
        Assert.Equal(1, collector.OpenTurn);
        Assert.Equal(LockstepError.None, LockstepCodec.TryDecode(LockstepCodec.Encode(bundle), LockstepLimits.Default, out _));
    }

    [Fact]
    public void Late_batches_move_to_the_open_turn_and_order_is_preserved()
    {
        var collector = new TurnCollector(1);
        collector.CloseTurn();
        collector.CloseTurn();
        SubmitResult late = collector.Submit(0, Batch(0, 0, (1, 0)));
        Assert.True(late.IsAccepted);
        Assert.True(late.Reassigned);
        Assert.Equal(2, late.AssignedTurn);
        Assert.False(collector.IsOpenTurnReady);

        SubmitResult future = collector.Submit(0, Batch(0, 5, (2, 0)));
        Assert.Equal(5, future.AssignedTurn);
        SubmitResult earlierTarget = collector.Submit(0, Batch(0, 3, (3, 0)));
        Assert.Equal(5, earlierTarget.AssignedTurn);
        Assert.True(earlierTarget.Reassigned);
    }

    [Fact]
    public void Replayed_sequences_are_rejected_and_counted()
    {
        var collector = new TurnCollector(2);
        Assert.True(collector.Submit(0, Batch(0, 0, (10, 0))).IsAccepted);
        Assert.Equal(LockstepError.SequenceNotIncreasing, collector.Submit(0, Batch(0, 1, (10, 0))).Error);
        Assert.Equal(LockstepError.SequenceNotIncreasing, collector.Submit(0, Batch(0, 1, (3, 0))).Error);
        Assert.True(collector.Submit(0, Batch(0, 1, (11, 0))).IsAccepted);
        Assert.Equal(2, collector.GetViolationCount(0));
        Assert.Equal(0, collector.GetViolationCount(1));
    }

    [Fact]
    public void Window_size_slot_and_connection_rules_apply()
    {
        var limits = new LockstepLimits(maxTurnWindow: 4);
        var collector = new TurnCollector(2, limits);
        Assert.Equal(LockstepError.TurnOutOfWindow, collector.Submit(0, Batch(0, 4, (1, 0))).Error);
        Assert.True(collector.Submit(0, Batch(0, 3, (1, 0))).IsAccepted);
        Assert.Equal(LockstepError.InvalidSlot, collector.Submit(5, EmptyBatch(0)).Error);
        Assert.Equal(LockstepError.TooLarge, collector.Submit(1, new byte[1201]).Error);
        Assert.Equal(LockstepError.Truncated, collector.Submit(1, new byte[] { 1 }).Error);

        collector.SetConnected(1, false);
        Assert.False(collector.IsConnected(1));
        Assert.Equal(LockstepError.PlayerNotConnected, collector.Submit(1, EmptyBatch(0)).Error);
        Assert.True(collector.Submit(0, EmptyBatch(0)).IsAccepted);
        Assert.True(collector.IsOpenTurnReady);
        Assert.Throws<ArgumentOutOfRangeException>(() => collector.InputDelay = 5);
        collector.InputDelay = 4;
        Assert.Equal(4, collector.CloseTurn().InputDelay);
    }

    [Fact]
    public void Rate_limit_throttles_floods_and_refills_per_turn()
    {
        var limits = new LockstepLimits(maxBatchBytes: 100, rateLimitBytesPerTurn: 10, rateLimitBurstBytes: 100, maxPayloadBytes: 200);
        var collector = new TurnCollector(1, limits);
        byte[] batch = Batch(0, 0, (1, 40));
        Assert.True(collector.Submit(0, batch).IsAccepted);
        Assert.True(collector.Submit(0, Batch(0, 0, (2, 40))).IsAccepted);
        Assert.Equal(LockstepError.RateLimited, collector.Submit(0, Batch(0, 0, (3, 40))).Error);
        for (int i = 0; i < 5; i++)
        {
            collector.CloseTurn();
        }

        Assert.True(collector.Submit(0, Batch(0, 5, (3, 40))).IsAccepted);
        Assert.Equal(1, collector.GetViolationCount(0));
    }

    [Fact]
    public void Full_turns_defer_commands_and_bundles_stay_under_the_limit()
    {
        var limits = new LockstepLimits(maxPlayers: 4, maxCommandsPerPlayerPerTurn: 2, maxBundleBytes: 120, maxPayloadBytes: 64, maxTurnWindow: 3);
        var collector = new TurnCollector(4, limits);
        Assert.Equal(0, collector.Submit(0, Batch(0, 0, (1, 0), (2, 0))).AssignedTurn);
        SubmitResult deferred = collector.Submit(0, Batch(0, 0, (3, 0)));
        Assert.Equal(1, deferred.AssignedTurn);
        Assert.True(deferred.Reassigned);

        Assert.Equal(0, collector.Submit(1, Batch(1, 0, (1, 60))).AssignedTurn);
        Assert.Equal(1, collector.Submit(2, Batch(2, 0, (1, 60))).AssignedTurn);
        Assert.Equal(2, collector.Submit(3, Batch(3, 0, (1, 60))).AssignedTurn);
        Assert.Equal(LockstepError.TurnFull, collector.Submit(1, Batch(1, 0, (2, 60))).Error);
        Assert.Equal(0, collector.GetViolationCount(1));

        for (int turn = 0; turn < 3; turn++)
        {
            Assert.True(LockstepCodec.Encode(collector.CloseTurn()).Length <= 120);
        }
    }

    [Fact]
    public void Turn_buffer_orders_bundles_and_detects_conflicts()
    {
        var buffer = new TurnBuffer(0, 4);
        var bundle0 = new TurnBundle(0, 2, ReadOnlySpan<CommandEnvelope>.Empty);
        var bundle1 = new TurnBundle(1, 2, new[] { new CommandEnvelope(0, 1, 1, 7, new byte[] { 1 }) });
        var conflicting1 = new TurnBundle(1, 2, new[] { new CommandEnvelope(0, 1, 1, 7, new byte[] { 2 }) });

        Assert.Equal(LockstepError.None, buffer.TryAdd(bundle1));
        Assert.False(buffer.HasNext);
        Assert.False(buffer.TryTake(out _));
        Assert.Equal(LockstepError.None, buffer.TryAdd(bundle1));
        Assert.Equal(LockstepError.DuplicateConflict, buffer.TryAdd(conflicting1));
        Assert.Equal(LockstepError.TurnOutOfWindow, buffer.TryAdd(new TurnBundle(4, 2, ReadOnlySpan<CommandEnvelope>.Empty)));
        Assert.Equal(LockstepError.None, buffer.TryAdd(bundle0));
        Assert.Equal(2, buffer.BufferedCount);
        Assert.True(buffer.TryTake(out TurnBundle? first) && first!.Turn == 0);
        Assert.True(buffer.TryTake(out TurnBundle? second) && second!.Turn == 1);
        Assert.Equal(2, buffer.NextTurn);
        Assert.Equal(LockstepError.StaleTurn, buffer.TryAdd(bundle0));
        Assert.Equal(0, buffer.BufferedCount);
        Assert.Equal(4, buffer.Capacity);
    }

    [Fact]
    public void Adaptive_input_delay_rises_fast_and_falls_slowly()
    {
        var policy = new AdaptiveInputDelayPolicy(2, decreaseAfterEvaluations: 3);
        Assert.Equal(4, policy.CurrentDelay);
        Assert.Equal(-1, policy.RequiredMilliseconds);
        Assert.Equal(4, policy.Evaluate());

        for (int i = 0; i < 50; i++)
        {
            policy.ReportRoundTrip(0, 60);
            policy.ReportRoundTrip(1, 70);
        }

        Assert.Equal(4, policy.Evaluate());
        Assert.Equal(4, policy.Evaluate());
        Assert.Equal(3, policy.Evaluate());
        Assert.Equal(3, policy.Evaluate());
        Assert.Equal(3, policy.Evaluate());
        Assert.Equal(2, policy.Evaluate());
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(2, policy.Evaluate());
        }

        policy.ReportRoundTrip(1, 900);
        Assert.Equal(4, policy.Evaluate());
        policy.ResetPlayer(1);
        policy.ReportRoundTrip(0, -5);
        Assert.True(policy.RequiredMilliseconds < 200);
        policy.ReportRoundTrip(0, int.MaxValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.ReportRoundTrip(2, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdaptiveInputDelayPolicy(1, minDelay: 3, maxDelay: 2));
    }

    [Fact]
    public void State_hash_builder_hashes_the_documented_byte_stream()
    {
        var builder = new StateHashBuilder(5);
        builder.AddTag(0x54494E55).AddByte(1).AddBoolean(true).AddInt32(-1).AddUInt32(2).AddInt64(-3).AddUInt64(4)
            .AddFixed(CKN.Sdk.Game.Math.Fixed64.One).AddVector(new CKN.Sdk.Game.Math.FixedVector2(1, 2)).AddVector(new CKN.Sdk.Game.Math.FixedVector3(1, 2, 3))
            .AddAngle(CKN.Sdk.Game.Math.FixedAngle.QuarterTurn).AddBytes(new byte[] { 9 }).AddLengthPrefixed(new byte[] { 8, 7 });

        var expected = new List<byte>();
        expected.AddRange(BitConverter.GetBytes(0x54494E55u));
        expected.Add(1);
        expected.Add(1);
        expected.AddRange(BitConverter.GetBytes(-1));
        expected.AddRange(BitConverter.GetBytes(2u));
        expected.AddRange(BitConverter.GetBytes(-3L));
        expected.AddRange(BitConverter.GetBytes(4UL));
        expected.AddRange(BitConverter.GetBytes(65536L));
        expected.AddRange(BitConverter.GetBytes(65536L));
        expected.AddRange(BitConverter.GetBytes(131072L));
        expected.AddRange(BitConverter.GetBytes(65536L));
        expected.AddRange(BitConverter.GetBytes(131072L));
        expected.AddRange(BitConverter.GetBytes(196608L));
        expected.AddRange(BitConverter.GetBytes(16384));
        expected.Add(9);
        expected.AddRange(BitConverter.GetBytes(2));
        expected.Add(8);
        expected.Add(7);

        Assert.Equal(System.IO.Hashing.XxHash64.HashToUInt64(expected.ToArray(), 5), builder.ToHash());
        Assert.Equal((ulong)expected.Count, builder.Length);
        Assert.Equal(new StateChecksum(10, builder.ToHash()), builder.ToChecksum(10));
        builder.Reset();
        Assert.Equal(System.IO.Hashing.XxHash64.HashToUInt64(ReadOnlySpan<byte>.Empty, 5), builder.ToHash());

        var checksum = new StateChecksum(10, 0xABCDEF);
        Assert.True(checksum == new StateChecksum(10, 0xABCDEF) && checksum != new StateChecksum(20, 0xABCDEF));
        Assert.True(checksum.Equals((object)new StateChecksum(10, 0xABCDEF)));
        Assert.Equal(checksum.GetHashCode(), new StateChecksum(10, 0xABCDEF).GetHashCode());
        Assert.Equal("turn 10 hash 0x0000000000abcdef", checksum.ToString());
    }

    [Fact]
    public void Submit_result_equality()
    {
        Assert.Equal(SubmitResult.Accepted(3, true), SubmitResult.Accepted(3, true));
        Assert.True(SubmitResult.Accepted(3, true) != SubmitResult.Accepted(3, false));
        Assert.True(SubmitResult.Rejected(LockstepError.TurnFull) == SubmitResult.Rejected(LockstepError.TurnFull));
        Assert.True(SubmitResult.Accepted(1, false).Equals((object)SubmitResult.Accepted(1, false)));
        Assert.Equal(SubmitResult.Accepted(1, false).GetHashCode(), SubmitResult.Accepted(1, false).GetHashCode());
        Assert.Equal(-1, SubmitResult.Rejected(LockstepError.TurnFull).AssignedTurn);
    }
}
