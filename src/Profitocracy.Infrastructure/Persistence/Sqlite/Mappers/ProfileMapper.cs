using Profitocracy.Core.Domain.Model.Profiles;
using Profitocracy.Core.Domain.Model.Profiles.Factories;
using Profitocracy.Core.Domain.Model.Shared.ValueObjects;
using Profitocracy.Infrastructure.Abstractions.Internal;
using Profitocracy.Infrastructure.Persistence.Sqlite.Models.Profile;

namespace Profitocracy.Infrastructure.Persistence.Sqlite.Mappers;

internal class ProfileMapper : IInfrastructureMapper<Profile, ProfileModel>
{
    public Profile MapToDomain(ProfileModel model)
    {
        var builder = new ProfileBuilder(model.Id)
            .AddBalance(model.Balance)
            .AddName(model.Name)
            .AddStartDate(model.StartTimestamp, model.InitialBalance)
            .AddCurrency(Currency.AvailableCurrencies.All[model.CurrencyCode])
            .AddIsCurrent(model.IsCurrent);

        if (model.BillingStartDate is not null && model.BillingEndDate is not null)
        {
            builder.AddBillingPeriod(
                (DateTime)model.BillingStartDate,
                (DateTime)model.BillingEndDate);
        }

        if (model.Categories is null)
        {
            return builder.Build();
        }

        foreach (var modelCategory in model.Categories)
        {
            builder.AddCategoryExpense(
                modelCategory.CategoryId,
                modelCategory.Name,
                modelCategory.PlannedAmount,
                modelCategory.IconKey);
        }

        return builder.Build();
    }

    public ProfileModel MapToModel(Profile entity)
    {
        var categories = entity.CategoriesExpenses
            .Select(c => new ProfileCategoryModel
            {
                CategoryId = c.Id,
                Name = c.Name,
                IconKey = c.IconKey,
                PlannedAmount = c.PlannedAmount
            })
            .ToList();

        return new ProfileModel
        {
            Id = entity.Id,
            Name = entity.Name,
            StartTimestamp = entity.StartDate.Timestamp,
            InitialBalance = entity.StartDate.InitialBalance,
            BillingStartDate = entity.BillingPeriod.DateFrom,
            BillingEndDate = entity.BillingPeriod.DateTo,
            Balance = entity.Balance,
            IsCurrent = entity.IsCurrent,
            Categories = categories,
            CurrencyCode = entity.Settings.Currency.Code
        };
    }
}
