using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Tests.Primitives;

public class CoreTypeTests
{
    private sealed class UnitTag
    {
    }

    [Fact]
    public void Result_success_and_failure_behave()
    {
        var error = new Error("unit.not_found", "Unit 4 does not exist.");
        Result ok = Result.Success();
        Result failed = Result.Failure(error);
        Assert.True(ok.IsSuccess);
        Assert.False(ok.IsFailure);
        Assert.True(failed.IsFailure);
        Assert.Equal(error, failed.Error);
        Assert.NotEqual(ok, failed);
        Assert.True(ok == Result.Success());
        Assert.True(ok != failed);
        Assert.Contains("unit.not_found", failed.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void Generic_result_maps_binds_and_guards_value_access()
    {
        Result<int> value = Result.Success(21);
        Result<int> failure = Result.Failure<int>(new Error("e", null));
        Assert.Equal(42, value.Map(x => x * 2).Value);
        Assert.Equal("21", value.Bind(x => Result.Success(x.ToString(System.Globalization.CultureInfo.InvariantCulture))).Value);
        Assert.True(failure.Map(x => x * 2).IsFailure);
        Assert.True(failure.Bind(x => Result.Success(x)).IsFailure);
        Assert.Throws<InvalidOperationException>(() => failure.Value);
        Assert.True(value.TryGetValue(out int got) && got == 21);
        Assert.False(failure.TryGetValue(out _));
        Assert.Equal(7, failure.GetValueOrDefault(7));
        Assert.True(value.ToResult().IsSuccess);
        Assert.True(failure.ToResult().IsFailure);
        Assert.Equal(Result.Success(21), value);
        Assert.True(value == Result.Success(21));
        Assert.True(value != failure);
        Assert.Equal(value.GetHashCode(), Result.Success(21).GetHashCode());
        Assert.False(string.IsNullOrEmpty(failure.ToString()));
        Assert.False(string.IsNullOrEmpty(value.ToString()));
    }

    [Fact]
    public void Error_equality_and_hash_are_stable()
    {
        var a = new Error("code", "one");
        var b = new Error("code", "one");
        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(Error.None.IsNone);
        Assert.False(a.IsNone);
        Assert.True(a != Error.None);
        Assert.True(a.Equals((object)b));
        Assert.Contains("code", a.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Guard_validates_arguments()
    {
        Assert.Equal("x", Guard.NotNull("x", "p"));
        Assert.Throws<ArgumentNullException>(() => Guard.NotNull<string>(null, "p"));
        Assert.Equal("y", Guard.NotNullOrEmpty("y", "p"));
        Assert.Throws<ArgumentException>(() => Guard.NotNullOrEmpty(string.Empty, "p"));
        Assert.Throws<ArgumentNullException>(() => Guard.NotNullOrEmpty(null, "p"));
        Assert.Equal(0, Guard.NotNegative(0, "p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.NotNegative(-1, "p"));
        Assert.Equal(0L, Guard.NotNegative(0L, "p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.NotNegative(-1L, "p"));
        Assert.Equal(1, Guard.Positive(1, "p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.Positive(0, "p"));
        Assert.Equal(5, Guard.InRange(5, 0, 5, "p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.InRange(6, 0, 5, "p"));
        Assert.Equal(5L, Guard.InRange(5L, 0L, 5L, "p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.InRange(-1L, 0L, 5L, "p"));
    }

    [Fact]
    public void Typed_ids_compare_by_value()
    {
        var a = new Id<UnitTag>(3);
        var b = new Id<UnitTag>(5);
        var sameAsA = new Id<UnitTag>(3);
        Assert.True(a < b && b > a && a <= sameAsA && b >= new Id<UnitTag>(5) && a != b);
        Assert.Equal(-1, a.CompareTo(b));
        Assert.True(new Id<UnitTag>(0).IsNone);
        Assert.False(a.IsNone);
        Assert.Equal(new Id<UnitTag>(3), a);
        Assert.True(a.Equals((object)new Id<UnitTag>(3)));
        Assert.Equal(a.GetHashCode(), new Id<UnitTag>(3).GetHashCode());
        Assert.Equal("#3", a.ToString());
    }
}
