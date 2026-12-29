using Profitocracy.Core.Domain.Model.Profiles;
using Profitocracy.Core.Domain.Model.Transactions;
using Profitocracy.Core.Exceptions;
using Profitocracy.Core.Integrations;
using Profitocracy.Infrastructure.Abstractions.Internal;
using Profitocracy.Infrastructure.Integrations.Models;
using Profitocracy.Infrastructure.Persistence.Sqlite.Configuration;
using Profitocracy.Infrastructure.Persistence.Sqlite.Models.Profile;
using Profitocracy.Infrastructure.Persistence.Sqlite.Models.Transaction;
using Profitocracy.Infrastructure.Persistence.Sqlite.Repositories;
using System.Xml.Serialization;

namespace Profitocracy.Infrastructure.Integrations;

internal sealed class BackupProvider : IBackupProvider
{
    private readonly DbConnection _database;
    private readonly ProfileRepository _profileRepository;
    private readonly CategoryRepository _categoryRepository;
    private readonly TransactionRepository _transactionRepository;
    private readonly IInfrastructureMapper<Profile, ProfileModel> _profileMapper;
    private readonly IInfrastructureMapper<Transaction, TransactionModel> _transactionMapper;

    public string BackupFileExtension => "v1pfbkp";

    public BackupProvider(
        DbConnection database,
        ProfileRepository profileRepository,
        CategoryRepository categoryRepository,
        TransactionRepository transactionRepository,
        IInfrastructureMapper<Profile, ProfileModel> profileMapper,
        IInfrastructureMapper<Transaction, TransactionModel> transactionMapper)
    {
        _database = database;
        _profileRepository = profileRepository;
        _categoryRepository = categoryRepository;
        _transactionRepository = transactionRepository;
        _profileMapper = profileMapper;
        _transactionMapper = transactionMapper;
    }

    public async Task ImportDataAsync(Stream backupFileStream, IProgress<(int Current, int Total)>? progress = null)
    {
        var (model, currentProfile) = ReadBackup(backupFileStream);

        object[] items = [.. model.Profiles!, .. model.Categories ?? [], .. model.Transactions ?? []];

        await _database.Init();
        await _database.Database.RunInTransactionAsync(connection =>
        {
            currentProfile.IsCurrent = connection.Table<ProfileModel>().FirstOrDefault(p => p.IsCurrent) is null;

            for (var i = 0; i < items.Length; i++)
            {
                connection.Insert(items[i]);
                progress?.Report((i + 1, items.Length));
            }
        });
    }

    /// <summary>
    /// Assigns new IDs to the backup data before writing anything to the database.
    /// </summary>
    /// <returns>The backup and the profile to use if none is selected locally.</returns>
    private (BackupModelV1 Model, ProfileModel CurrentProfile) ReadBackup(Stream backupFileStream)
    {
        try
        {
            var model = (BackupModelV1)new XmlSerializer(typeof(BackupModelV1)).Deserialize(backupFileStream)!;
            var currentProfile = model.Profiles!.FirstOrDefault(p => p.IsCurrent) ?? model.Profiles![0];

            PrepareForImport(model);

            return (model, currentProfile);
        }
        catch (Exception ex)
        {
            throw new InvalidBackupException(ex);
        }
    }

    private void PrepareForImport(BackupModelV1 model)
    {
        var newProfileIds = new Dictionary<Guid, Guid>();

        foreach (var profile in model.Profiles!)
        {
            var newId = Guid.NewGuid();
            newProfileIds.Add(profile.Id, newId);
            profile.Id = newId;
            profile.IsCurrent = false;

            // Reject unreadable profiles before writing to the database.
            _ = _profileMapper.MapToDomain(profile);
        }

        var newCategoryIds = new Dictionary<Guid, Guid>();

        foreach (var category in model.Categories ?? [])
        {
            var newId = Guid.NewGuid();
            newCategoryIds.Add(category.Id, newId);
            category.Id = newId;
            category.ProfileId = newProfileIds[category.ProfileId];
        }

        foreach (var transaction in model.Transactions ?? [])
        {
            transaction.Id = Guid.NewGuid();
            transaction.ProfileId = newProfileIds[transaction.ProfileId];

            if (transaction.CategoryId is not null)
            {
                transaction.CategoryId = newCategoryIds[transaction.CategoryId.Value];
            }

            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            transaction.SourceCurrencyCode ??= model.Profiles.First(p => p.Id == transaction.ProfileId).CurrencyCode;

            _ = _transactionMapper.MapToDomain(transaction);
        }
    }

    public async Task<Stream> ExportDataAsync(bool includeProfiles, bool includeCategories, bool includeTransactions)
    {
        if (!includeProfiles)
        {
            return Stream.Null;
        }

        var backupModel = new BackupModelV1
        {
            Profiles = await _profileRepository.GetAllProfilesInternal(),
        };

        if (includeCategories)
        {
            backupModel.Categories = [];

            foreach (var profile in backupModel.Profiles)
            {
                var categories = await _categoryRepository.GetAllByProfileIdInternal(profile.Id);
                backupModel.Categories.AddRange(categories);
            }
        }

        if (includeTransactions)
        {
            backupModel.Transactions = [];

            foreach (var profile in backupModel.Profiles)
            {
                var transactions = await _transactionRepository.GetAllByProfileIdInternal(profile.Id);
                backupModel.Transactions.AddRange(transactions);
            }
        }

        var ms = new MemoryStream();
        var serializer = new XmlSerializer(typeof(BackupModelV1));

        serializer.Serialize(ms, backupModel);

        await ms.FlushAsync();
        ms.Seek(0, SeekOrigin.Begin);

        return ms;
    }
}
