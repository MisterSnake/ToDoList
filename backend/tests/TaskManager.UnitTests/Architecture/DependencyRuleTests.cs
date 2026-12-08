using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace TaskManager.UnitTests.Architecture;

/// <summary>
/// Enforces the inward-only Clean Architecture dependency rules.
/// Both the compiled assembly references and the references declared in each project file are inspected,
/// because the compiler omits references that are declared but not (yet) used.
/// </summary>
public class DependencyRuleTests
{
    private const string Domain = "TaskManager.Domain";
    private const string Application = "TaskManager.Application";
    private const string Infrastructure = "TaskManager.Infrastructure";
    private const string Api = "TaskManager.Api";

    [Fact]
    public void Domain_references_no_other_project()
    {
        ReferencesOf(Domain).Where(name => name.StartsWith("TaskManager.", StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.Data.SqlClient")]
    [InlineData("MediatR")]
    [InlineData("Dapper")]
    public void Domain_references_no_infrastructure_or_messaging_library(string forbiddenPrefix)
    {
        ReferencesOf(Domain)
            .Where(name => name.StartsWith(forbiddenPrefix, StringComparison.OrdinalIgnoreCase))
            .ShouldBeEmpty();
    }

    [Fact]
    public void Application_references_only_the_domain_project()
    {
        ReferencesOf(Application)
            .Where(name => name.StartsWith("TaskManager.", StringComparison.Ordinal))
            .ShouldBeSubsetOf([Domain]);
    }

    [Fact]
    public void Infrastructure_does_not_reference_the_api()
    {
        ReferencesOf(Infrastructure).ShouldNotContain(Api);
    }

    private static IReadOnlyCollection<string> ReferencesOf(string project)
    {
        var compiled = Assembly.Load(project).GetReferencedAssemblies().Select(reference => reference.Name!);

        var projectFile = Path.Combine(SourceDirectory(), project, $"{project}.csproj");
        var declared = XDocument.Load(projectFile)
            .Descendants()
            .Where(element => element.Name.LocalName is "ProjectReference" or "PackageReference")
            .Select(element => (Element: element.Name.LocalName, Include: element.Attribute("Include")!.Value))
            .Select(reference => reference.Element == "ProjectReference"
                ? Path.GetFileNameWithoutExtension(reference.Include.Replace('\\', '/'))
                : reference.Include);

        return compiled.Concat(declared).Distinct().ToArray();
    }

    private static string SourceDirectory([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "src"));
}
