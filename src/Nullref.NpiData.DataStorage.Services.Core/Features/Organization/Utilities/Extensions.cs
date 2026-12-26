using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Utilities;

/// <summary>An organization's clinician count within a taxonomy and state, joined to its identity, before it is mapped to a model.</summary>
internal sealed class RankRow
{
    public Guid OrganizationId { get; set; }

    public int ClinicianCount { get; set; }
}

/// <summary>A leaderboard row as the query projects it; <see cref="Extensions.ToListModel"/> maps it.</summary>
internal sealed class OrganizationRow : IEntity
{
    public string Npi { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? City { get; set; }

    public string? State { get; set; }

    public int ClinicianCount { get; set; }
}

public static class Extensions
{
    internal static OrganizationListModel ToListModel(this OrganizationRow item) => new()
    {
        Npi = item.Npi,
        Name = item.Name,
        City = item.City,
        State = item.State,
        ClinicianCount = item.ClinicianCount,
    };
}
