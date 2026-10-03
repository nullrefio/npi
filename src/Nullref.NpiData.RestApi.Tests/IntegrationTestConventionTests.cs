using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>
/// Standard section 24 asks every IT class for an unauthorized (401) test. This API is open, so the convention is
/// adapted (and recorded in <c>AGENTS.md</c>): every IT class proves that an <b>anonymous request succeeds</b>, and
/// nothing may ever be made to require authentication without these tests being rewritten on purpose.
/// </summary>
public class IntegrationTestConventionTests
{
    private const string AnonymousMarker = "Anonymous";

    [Fact]
    public void ControllerItClasses_Each_HaveAnAnonymousAccessTest()
    {
        var testClasses = ControllerItClasses();
        Assert.NotEmpty(testClasses);

        var missing = testClasses
            .Where(x => !TestMethods(x).Any(m => m.Name.Contains(AnonymousMarker, StringComparison.Ordinal)))
            .Select(x => x.Name)
            .ToList();

        Assert.True(missing.Count == 0, $"These IT classes have no test named '*{AnonymousMarker}*': {string.Join(", ", missing)}");
    }

    [Fact]
    public void ControllerItClasses_Each_MapsToAController()
    {
        var unmapped = ControllerItClasses()
            .Where(x => ControllerTypes().All(c => c.Name != x.Name[..^"IT".Length]))
            .Select(x => x.Name)
            .ToList();

        Assert.True(unmapped.Count == 0, $"These IT classes match no controller by name: {string.Join(", ", unmapped)}");
    }

    [Fact]
    public void Controllers_WithHttpActions_AreEachCoveredByAnItClass()
    {
        var covered = ControllerItClasses().Select(x => x.Name[..^"IT".Length]).ToHashSet();
        var controllers = ControllerTypes().Where(c => HttpActions(c).Any()).ToList();
        Assert.NotEmpty(controllers);

        var uncovered = controllers.Where(c => !covered.Contains(c.Name)).Select(c => c.Name).ToList();

        Assert.True(uncovered.Count == 0, $"These controllers have no *ControllerIT class: {string.Join(", ", uncovered)}");
    }

    [Fact]
    public void Controllers_NothingRequiresAuthentication()
    {
        var protectedActions = ControllerTypes()
            .SelectMany(c => HttpActions(c).Select(a => (Controller: c, Action: a)))
            .Where(x => x.Action.GetCustomAttributes(inherit: true).OfType<IAuthorizeData>().Any()
                     || x.Controller.GetCustomAttributes(inherit: true).OfType<IAuthorizeData>().Any())
            .Select(x => $"{x.Controller.Name}.{x.Action.Name}")
            .ToList();

        Assert.True(protectedActions.Count == 0, $"The API is open, but these actions require authentication: {string.Join(", ", protectedActions)}");
    }

    [Fact]
    public void ControllerItClasses_NoneHasAnUnauthorizedTest_BecauseNothingCanReturn401()
    {
        var withUnauthorized = ControllerItClasses()
            .Where(x => TestMethods(x).Any(m => m.Name.Contains("Unauthorized", StringComparison.Ordinal)))
            .Select(x => x.Name)
            .ToList();

        Assert.True(withUnauthorized.Count == 0, $"Remove the 401 tests, the API cannot return 401: {string.Join(", ", withUnauthorized)}");
    }

    private static List<Type> ControllerItClasses()
        => typeof(IntegrationTestConventionTests).Assembly
            .GetTypes()
            .Where(x => x is { IsClass: true, IsAbstract: false } && x.Name.EndsWith("ControllerIT", StringComparison.Ordinal))
            .OrderBy(x => x.Name)
            .ToList();

    private static List<Type> ControllerTypes()
        => typeof(AppControllerBase).Assembly
            .GetTypes()
            .Where(x => x is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(x))
            .ToList();

    private static IEnumerable<MethodInfo> TestMethods(Type testClass)
        => testClass.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.GetCustomAttributes<FactAttribute>(inherit: true).Any());

    private static IEnumerable<MethodInfo> HttpActions(Type controller)
        => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.GetCustomAttributes<HttpMethodAttribute>(inherit: true).Any());
}
