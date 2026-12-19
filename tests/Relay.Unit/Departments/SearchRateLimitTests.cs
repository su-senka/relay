using System.Reflection;
using Microsoft.AspNetCore.RateLimiting;
using Shouldly;
using Relay.Api;
using Relay.Api.Controllers;

namespace Relay.Unit.Departments;

/// <summary>
/// Typed searches share a per-person limit. The department list loads with every page, so counting it
/// spent that limit on page loads, and a person search after a few reloads got 429.
/// </summary>
public sealed class SearchRateLimitTests
{
    private static string? Policy(Type controller, string action) =>
        controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance)!
            .GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName;

    [Fact]
    public void The_department_list_is_outside_the_search_limit()
    {
        Policy(typeof(DepartmentsV1Controller), nameof(DepartmentsV1Controller.List)).ShouldBeNull();
    }

    [Fact]
    public void Typed_searches_stay_limited()
    {
        Policy(typeof(PeopleV1Controller), nameof(PeopleV1Controller.Search)).ShouldBe(ServiceCollectionExtensions.SearchRateLimitPolicy);
        Policy(typeof(DepartmentsV1Controller), nameof(DepartmentsV1Controller.SearchDepartments)).ShouldBe(ServiceCollectionExtensions.SearchRateLimitPolicy);
        Policy(typeof(AssignmentsV1Controller), nameof(AssignmentsV1Controller.SearchPrimaryByCode)).ShouldBe(ServiceCollectionExtensions.SearchRateLimitPolicy);
    }
}
