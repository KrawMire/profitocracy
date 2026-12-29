using Profitocracy.Core.Domain.SharedKernel;

namespace Profitocracy.Core.Domain.Model.Profiles.Entities;

public class ProfileCategory(Guid categoryId) : Entity<Guid>(categoryId)
{
    public required string Name { get; set; }
    public required decimal ActualAmount { get; set; }
    public string? IconKey { get; init; }
    public decimal? PlannedAmount { get; set; }
}
