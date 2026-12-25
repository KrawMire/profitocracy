namespace Profitocracy.Mobile.Models.Transactions;

public class TransactionCategoryModel
{
    public required Guid CategoryId { get; set; }
    public required string Name { get; set; }
    public string? IconKey { get; init; }
}
