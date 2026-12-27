using System.Collections.Immutable;
using CKN.Sdk.SourceGenerators;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CKN.Sdk.Tests.SourceGenerators;

/// <summary>The generated registrations must compile in any consumer project, or installing the package breaks its build.</summary>
public class CknHandlerGeneratorTests
{
    private const string Usings = """
        using System.Threading;
        using System.Threading.Tasks;
        using CKN.Sdk.Core.CQRS;
        using MediatR;

        """;

    private const string PingHandler = Usings + """
        namespace Shop;

        public record Ping : IQuery<string>;

        internal sealed class PingHandler : IQueryHandler<Ping, string>
        {
            public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult("pong");
        }
        """;

    [Fact]
    public void Handler_IsRegisteredForEveryHandlerInterface()
    {
        var generated = Generate(PingHandler);

        generated.Should().Contain("services.AddTransient<global::CKN.Sdk.Core.CQRS.IQueryHandler<global::Shop.Ping, string>, global::Shop.PingHandler>();");
        generated.Should().Contain("services.AddTransient<global::MediatR.IRequestHandler<global::Shop.Ping, string>, global::Shop.PingHandler>();");
    }

    [Fact]
    public void PartialHandler_IsRegisteredOnce()
    {
        var generated = Generate(Usings + """
            namespace Shop;

            public record Ping : IRequest<string>;
            public interface IMarker;

            public partial class PingHandler : IRequestHandler<Ping, string>
            {
                public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult("pong");
            }

            public partial class PingHandler : IMarker;
            """);

        generated.Split("AddTransient<").Should().HaveCount(2);
    }

    [Theory]
    [InlineData("public class Handler<T> : IRequestHandler<Ping, string>")]
    [InlineData("file class Handler : IRequestHandler<Ping, string>")]
    [InlineData("public abstract class Handler : IRequestHandler<Ping, string>")]
    public void HandlerThatCannotBeNamedOrCreated_IsSkipped(string declaration)
    {
        var generated = Generate(Usings + $$"""
            namespace Shop;

            public record Ping : IRequest<string>;

            {{declaration}}
            {
                public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult("pong");
            }
            """);

        generated.Should().BeEmpty();
    }

    [Fact]
    public void PrivateNestedHandlerOrRequest_IsSkipped()
    {
        var generated = Generate(Usings + """
            namespace Shop;

            public record Ping : IRequest<string>;

            public class Outer
            {
                private record Secret : IRequest<string>;

                private class HiddenHandler : IRequestHandler<Ping, string>
                {
                    public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult("pong");
                }

                public class HiddenRequestHandler : IRequestHandler<Secret, string>
                {
                    Task<string> IRequestHandler<Secret, string>.Handle(Secret request, CancellationToken cancellationToken) => Task.FromResult("pong");
                }
            }
            """);

        generated.Should().BeEmpty();
    }

    [Fact]
    public void ProjectWithoutDependencyInjection_GetsNoCode()
    {
        var references = References.Where(r => !r.Display!.Contains("Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal));

        Generate(PingHandler, references).Should().BeEmpty();
    }

    [Fact]
    public void UnrelatedEdit_DoesNotRegenerate()
    {
        var compilation = CreateCompilation(PingHandler, References);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CknHandlerGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);

        driver = driver.RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Unrelated : System.Attribute;")));

        var outputs = driver.GetRunResult().Results.Single().TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs);
        outputs.Should().NotBeEmpty().And.OnlyContain(output => output.Reason == IncrementalStepRunReason.Cached || output.Reason == IncrementalStepRunReason.Unchanged);
    }

    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))
    ];

    private static CSharpCompilation CreateCompilation(string source, IEnumerable<MetadataReference> references) => CSharpCompilation.Create(
        "Consumer",
        [CSharpSyntaxTree.ParseText(source, path: "Consumer.cs")],
        references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>Runs the generator, requires that the consumer still compiles without errors, and returns the generated code.</summary>
    private static string Generate(string source, IEnumerable<MetadataReference>? references = null)
    {
        var compilation = CreateCompilation(source, references ?? References);
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty("the test source itself must compile");

        var driver = CSharpGeneratorDriver.Create(new CknHandlerGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        diagnostics.Should().BeEmpty();
        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        return string.Concat(driver.GetRunResult().GeneratedTrees.Select(tree => tree.ToString()));
    }
}
