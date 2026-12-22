using System.Reflection;
using System.Runtime.Versioning;

namespace CKN.Sdk.Game.Tests;

/// <summary>
/// Dependency rules for the game libraries (CKN Strategy DEP-01/03/06): they target netstandard2.1 so the same binaries
/// run in Unity, and they reference nothing except netstandard and each other. A server-only package (.NET 8+) sneaking
/// into a game library fails here before it can break a Unity build.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly[] GameAssemblies =
    {
        typeof(CKN.Sdk.Primitives.Guard).Assembly,
        typeof(CKN.Sdk.Game.Math.Fixed64).Assembly,
        typeof(CKN.Sdk.Game.Random.SplitMix64).Assembly,
        typeof(CKN.Sdk.Game.Lockstep.TurnBundle).Assembly,
        typeof(CKN.Sdk.Game.Replay.ReplayReader).Assembly,
        typeof(CKN.Sdk.Game.BuildCodes.BuildCodeCodec).Assembly,
    };

    private static readonly HashSet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        "netstandard",
        "CKN.Sdk.Primitives",
        "CKN.Sdk.Game.Math",
        "CKN.Sdk.Game.Random",
        "CKN.Sdk.Game.Lockstep",
        "CKN.Sdk.Game.Replay",
        "CKN.Sdk.Game.BuildCodes",
    };

    // Coverage runs (coverlet) rewrite the assemblies and add references for their hit tracker; those are not real
    // dependencies of the shipped binaries, so they are ignored only when the tracker is present.
    private static readonly HashSet<string> CoverageTrackerReferences = new HashSet<string>(StringComparer.Ordinal)
    {
        "System.Runtime",
        "System.Threading",
        "System.Threading.Thread",
    };

    public static IEnumerable<object[]> Assemblies() => GameAssemblies.Select(a => new object[] { a.GetName().Name! });

    private static string[] RealReferences(Assembly assembly)
    {
        bool instrumented = assembly.GetTypes().Any(t => t.Namespace != null && t.Namespace.StartsWith("Coverlet.Core.Instrumentation", StringComparison.Ordinal));
        return assembly.GetReferencedAssemblies()
            .Select(r => r.Name!)
            .Where(name => !instrumented || !CoverageTrackerReferences.Contains(name))
            .ToArray();
    }

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void Game_library_targets_netstandard21(string name)
    {
        Assembly assembly = GameAssemblies.Single(a => a.GetName().Name == name);
        var framework = assembly.GetCustomAttribute<TargetFrameworkAttribute>();
        Assert.NotNull(framework);
        Assert.Equal(".NETStandard,Version=v2.1", framework!.FrameworkName);
    }

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void Game_library_references_only_netstandard_and_game_libraries(string name)
    {
        Assembly assembly = GameAssemblies.Single(a => a.GetName().Name == name);
        string[] references = RealReferences(assembly);
        Assert.Contains("netstandard", references);
        Assert.All(references, reference => Assert.Contains(reference, Allowed));
    }

    [Fact]
    public void Primitives_and_math_have_no_game_library_dependencies()
    {
        Assert.Equal(new[] { "netstandard" }, RealReferences(typeof(CKN.Sdk.Primitives.Guard).Assembly));
        Assert.Equal(new[] { "netstandard" }, RealReferences(typeof(CKN.Sdk.Game.Math.Fixed64).Assembly));
    }
}
