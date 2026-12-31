namespace ScrumPulse.Tests.Architecture;

using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScrumPulse.AI.Services;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

/// <summary>The rules of AGENTS.md that a compiler cannot check.</summary>
public sealed class CodingRulesTests
{
    private static readonly HashSet<string> ShortWords = ["_", "id", "to", "by", "at", "on", "of", "is", "x", "y"];

    private static readonly HashSet<string> Abbreviations =
    [
        "acc", "arr", "btn", "cfg", "cnt", "ctx", "cts", "cur", "curr", "desc", "dev", "dto", "evt", "idx", "kvp", "mgr", "msg", "num", "obj", "opts",
        "prev", "prs", "repo", "req", "res", "resp", "str", "svc", "tmp", "usr", "val"
    ];

    [Fact]
    public void NamesOfVariables_AreWords()
    {
        var found = SourceFiles().SelectMany(file => ShortNamesIn(File.ReadAllText(file)).Select(name => $"{Path.GetFileName(file)}: {name}"));

        Assert.Empty(found);
    }

    [Theory]
    [InlineData("items.Where(w => w.IsDone);", "w")]
    [InlineData("items.Aggregate((a, b) => a + b);", "a", "b")]
    [InlineData("var ctx = 1; foreach (var s in items) { }", "ctx", "s")]
    [InlineData("if (value is string t) { } try { } catch (Exception ex) { }", "t", "ex")]
    [InlineData("var workItem = 1; items.Where(_ => true); void Find(Guid id) { }")]
    public void ShortNames_AreFoundWhereverTheyAreDeclared(string code, params string[] expected)
    {
        Assert.Equal(expected, ShortNamesIn(code));
    }

    [Fact]
    public void Dependencies_PointInwards()
    {
        var domain = typeof(WorkItem).Assembly;
        var application = typeof(IMediator).Assembly;
        var infrastructure = typeof(AppDbContext).Assembly;
        var agents = typeof(MicrosoftAgentService).Assembly;

        Assert.Empty(ProjectsUsedBy(domain));
        Assert.Equal(["ScrumPulse.Domain"], ProjectsUsedBy(application));
        Assert.Equal(["ScrumPulse.Application", "ScrumPulse.Domain"], ProjectsUsedBy(infrastructure));
        Assert.Equal(["ScrumPulse.Application", "ScrumPulse.Domain"], ProjectsUsedBy(agents));
    }

    [Fact]
    public void EveryAsynchronousEndpoint_CanBeCancelled()
    {
        var endpoints = typeof(Program).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ControllerBase)))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any() && typeof(Task).IsAssignableFrom(method.ReturnType))
            .ToList();

        var withoutCancellation = endpoints
            .Where(method => method.GetParameters().All(parameter => parameter.ParameterType != typeof(CancellationToken)))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}");

        Assert.NotEmpty(endpoints);
        Assert.Empty(withoutCancellation);
    }

    private static IEnumerable<string> ProjectsUsedBy(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!).Where(name => name.StartsWith("ScrumPulse.", StringComparison.Ordinal)).Order();

    private static IEnumerable<string> ShortNamesIn(string code) =>
        CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Preview)).GetRoot().DescendantNodes()
            .Select(node => node switch
            {
                ParameterSyntax parameter => parameter.Identifier,
                VariableDeclaratorSyntax variable => variable.Identifier,
                ForEachStatementSyntax loop => loop.Identifier,
                SingleVariableDesignationSyntax designation => designation.Identifier,
                CatchDeclarationSyntax exception => exception.Identifier,
                _ => default
            })
            .Select(identifier => identifier.ValueText.TrimStart('_') is { Length: > 0 } name ? name : "_")
            .Where(name => !ShortWords.Contains(name.ToLowerInvariant()) && (name.Length < 3 || Abbreviations.Contains(name)));

    private static IEnumerable<string> SourceFiles([CallerFilePath] string thisFile = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", ".."));
        var separator = Path.DirectorySeparatorChar;
        string[] generated = [$"{separator}obj{separator}", $"{separator}bin{separator}", $"{separator}node_modules{separator}", $"{separator}Migrations{separator}"];

        var files = new[] { "src", "tests" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            .Where(file => !generated.Any(file.Contains))
            .ToList();
        Assert.NotEmpty(files);

        return files;
    }
}
