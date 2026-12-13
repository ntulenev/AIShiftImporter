using System.Reflection;
using System.Xml.Linq;
using FluentAssertions;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Architecture")]
public sealed class ArchitectureTests
{
    [Fact]
    public void EveryProductionProjectHasADependencyPolicy()
    {
        var projects = Directory.EnumerateDirectories(SourceRoot())
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*.csproj"))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name != "Importer.Tests");

        projects.Should().BeEquivalentTo(_layers.Keys);
    }

    [Fact]
    public void DeclaredAndCompiledReferencesFollowTheLayerGraph()
    {
        foreach (var (name, allowed) in _layers)
        {
            var project = XDocument.Load(Path.Combine(SourceRoot(), name, name + ".csproj"));
            var declared = project.Descendants("ProjectReference")
                .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value)!);
            var compiled = Assembly.Load(name).GetReferencedAssemblies().Select(assembly => assembly.Name!).ToArray();
            declared.Concat(compiled.Where(_layers.ContainsKey)).Except(allowed).Should()
                .BeEmpty($"{name} has a restricted dependency set");
            if (name == "AIShiftImporter")
            {
                continue;
            }

            project.Descendants("FrameworkReference").Should().BeEmpty(name);
            var packages = project.Descendants("PackageReference").Select(item => item.Attribute("Include")!.Value);
            packages.Except(_packages[name]).Should().BeEmpty(name);
            compiled.Should().NotContain(reference => reference.StartsWith("Microsoft.AspNetCore"), name);
        }
    }

    private static string SourceRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AIShiftImporter.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Run the architecture tests inside the repository.");
    }

    private static readonly Dictionary<string, string[]> _layers = new()
    {
        ["Models"] = [],
        ["Abstractions"] = ["Models"],
        ["Transport"] = ["Models"],
        ["Logic"] = ["Models", "Abstractions"],
        ["Persistence"] = ["Models", "Abstractions"],
        ["Documents"] = ["Models", "Abstractions"],
        ["Agent"] = ["Models", "Abstractions"],
        ["OpenAI"] = ["Models", "Abstractions"],
        ["AIShiftImporter"] = ["Models", "Abstractions", "Logic", "Transport", "OpenAI",
            "Agent", "Documents", "Persistence"]
    };

    private static readonly Dictionary<string, string[]> _packages = new()
    {
        ["Models"] = [],
        ["Abstractions"] = [],
        ["Transport"] = [],
        ["Logic"] = ["Microsoft.Extensions.Logging.Abstractions"],
        ["Agent"] = ["Microsoft.Extensions.Options"],
        ["Documents"] = ["ExcelDataReader"],
        ["Persistence"] = ["Microsoft.Extensions.Options", "Npgsql"],
        ["OpenAI"] = ["Microsoft.Extensions.Options", "Microsoft.Extensions.Http"]
    };
}
