namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The standard's marker for a deliberately public action (standard section 15). This API has no authentication
/// at all, so <b>every</b> action carries it; the convention tests fail on an action without it, which keeps the
/// "this endpoint is open on purpose" decision explicit in code review. The marker has no runtime behaviour.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class HasPermissionSkipValidateAttribute : Attribute
{
}
