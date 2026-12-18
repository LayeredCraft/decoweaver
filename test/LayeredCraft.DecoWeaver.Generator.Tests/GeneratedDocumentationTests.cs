using LayeredCraft.DecoWeaver.Generator.Tests.TestKit.Attributes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LayeredCraft.DecoWeaver.Generator.Tests;

/// <summary>
/// Regression coverage for CS1587 ("XML comment is not placed on a valid language element") in generated interceptor code.
/// Consumers build with GenerateDocumentationFile=true and warnings as errors, so the generated source must compile
/// cleanly with documentation parsing enabled (<see cref="DocumentationMode.Diagnose"/>) and every warning promoted to an error.
/// </summary>
public class GeneratedDocumentationTests
{
    private static readonly Dictionary<string, string> FeatureFlags = new()
    {
        ["InterceptorsPreviewNamespaces"] = "LayeredCraft.DecoWeaver.Generated",
        ["InterceptorsNamespaces"] = "LayeredCraft.DecoWeaver.Generated",
    };

    public static IEnumerable<string> CaseDirectories() =>
        Directory.EnumerateDirectories(Path.Combine(AppContext.BaseDirectory, "Cases"))
            .Select(d => Path.GetFileName(d)!)
            .OrderBy(n => n, StringComparer.Ordinal);

    public static TheoryData<string> Cases() => [.. CaseDirectories()];

    [Theory]
    [MemberData(nameof(Cases))]
    public void GeneratedInterceptorsCompileWithXmlDocumentationAndWarningsAsErrors(string caseName)
    {
        var files = Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Cases", caseName), "*.cs")
            .Select(f => $"Cases/{caseName}/{Path.GetFileName(f)}")
            .ToArray();
        var generator = new DecoWeaverGenerator();

        var (driver, original, parse) = GeneratorTestHelpers.RunFromCases(generator, files, featureFlags: FeatureFlags);
        var result = driver.GetRunResult();
        var documented = GeneratorTestHelpers.RecompileWithGeneratedTrees(original, parse.WithDocumentationMode(DocumentationMode.Diagnose), result);
        var strict = documented.WithOptions(documented.Options.WithGeneralDiagnosticOption(ReportDiagnostic.Error));

        var generatedPaths = result.GeneratedTrees.Select(t => t.FilePath).ToHashSet();
        var inGenerated = strict.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(d => d.Location.SourceTree?.FilePath is { } path && generatedPaths.Contains(path))
            .Where(d => d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error)
            .ToArray();

        inGenerated.Should().NotContain(d => d.Id == "CS1587", "XML documentation must precede the attribute list it documents");
        inGenerated.Should().BeEmpty(
            "generated code must be warning-free under strict compiler settings, but found:\n" +
            string.Join("\n", inGenerated.Select(d => $"  - {d.Id}: {d.GetMessage()} at {d.Location}")));
    }
}
