using System.Diagnostics;

namespace LayeredCraft.DecoWeaver.Generator.Tests;

/// <summary>
/// The package's build/ targets enforce the minimum consumer framework (.NET 10): the analyzer itself is netstandard2.0,
/// so NuGet cannot reject an older consuming TFM, and an explicit build error is the only enforcement point.
/// </summary>
public class MinimumFrameworkTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "decoweaver-tfm-" + Guid.NewGuid().ToString("N"));

    public MinimumFrameworkTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static string TargetsPath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "LayeredCraft.DecoWeaver.Generators", "LayeredCraft.DecoWeaver.targets");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("LayeredCraft.DecoWeaver.targets was not found above the test output directory.");
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string targetFramework)
    {
        var project = Path.Combine(_directory, "Consumer.csproj");
        await File.WriteAllTextAsync(project, $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>{targetFramework}</TargetFramework></PropertyGroup>
              <Import Project="{TargetsPath()}" />
            </Project>
            """, TestContext.Current.CancellationToken);

        using var process = Process.Start(new ProcessStartInfo("dotnet", $"msbuild \"{project}\" -nologo -t:LayeredCraft_DecoWeaver_EnforceMinimumFramework")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = _directory,
        })!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)
            + await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, output);
    }

    [Theory]
    [InlineData("net8.0")]
    [InlineData("net9.0")]
    public async Task ConsumersBelowNet10AreRejectedWithAClearError(string targetFramework)
    {
        var (exitCode, output) = await RunAsync(targetFramework);

        exitCode.Should().NotBe(0);
        output.Should().Contain("DECOW030").And.Contain(".NET 10");
    }

    [Theory]
    [InlineData("net10.0")]
    [InlineData("net11.0")]
    public async Task Net10AndNewerConsumersAreAccepted(string targetFramework)
    {
        var (exitCode, output) = await RunAsync(targetFramework);

        exitCode.Should().Be(0, output);
        output.Should().NotContain("DECOW030");
    }
}
