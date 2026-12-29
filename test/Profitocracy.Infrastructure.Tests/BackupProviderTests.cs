using Microsoft.Extensions.DependencyInjection;
using Profitocracy.Core.Domain.Model.Categories.Factories;
using Profitocracy.Core.Domain.Model.Profiles;
using Profitocracy.Core.Domain.Model.Profiles.Factories;
using Profitocracy.Core.Domain.Model.Shared.ValueObjects;
using Profitocracy.Core.Domain.Model.Transactions.Factories;
using Profitocracy.Core.Domain.Model.Transactions.ValueObjects;
using Profitocracy.Core.Exceptions;
using Profitocracy.Core.Integrations;
using Profitocracy.Core.Persistence;
using System.Text;

namespace Profitocracy.Infrastructure.Tests;

public sealed class BackupProviderTests : IDisposable
{
    private readonly List<string> _directories = [];

    [Fact]
    public async Task Import_IntoEmptyDatabase_RestoresTheProfileThatWasCurrent()
    {
        var source = CreateDevice();
        await AddProfile(source, "First", isCurrent: false);
        await AddProfile(source, "Second", isCurrent: true);
        var target = CreateDevice();

        await Import(target, await Export(source));

        var profiles = await Profiles(target);
        Assert.Equal(2, profiles.Count);
        var current = Assert.Single(profiles, p => p.IsCurrent);
        Assert.Equal("Second", current.Name);
        var category = Assert.Single(await target.GetRequiredService<ICategoryRepository>().GetAllByProfileId(current.Id));
        var transaction = Assert.Single(await target.GetRequiredService<ITransactionRepository>().GetAllByProfileId(current.Id));
        Assert.Equal(category.Id, transaction.Category!.Id);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Import_WithoutCurrentProfileInBackup_ChoosesTheFirst(int count)
    {
        var source = CreateDevice();
        for (var i = 0; i < count; i++)
        {
            await AddProfile(source, $"Profile {i}", isCurrent: false);
        }

        var firstName = (await Profiles(source))[0].Name;
        var target = CreateDevice();

        await Import(target, await Export(source));

        Assert.Equal(firstName, Assert.Single(await Profiles(target), p => p.IsCurrent).Name);
    }

    [Fact]
    public async Task Import_WithExistingCurrentProfile_KeepsIt()
    {
        var source = CreateDevice();
        await AddProfile(source, "Imported", isCurrent: true);
        var target = CreateDevice();
        await AddProfile(target, "Existing", isCurrent: true);

        await Import(target, await Export(source));

        var profiles = await Profiles(target);
        Assert.Equal(2, profiles.Count);
        Assert.Equal("Existing", Assert.Single(profiles, p => p.IsCurrent).Name);
    }

    [Fact]
    public async Task Import_ReportsProgressUpToTheTotal()
    {
        var source = CreateDevice();
        await AddProfile(source, "Profile", isCurrent: true);
        var progress = new ProgressLog();

        await CreateDevice().GetRequiredService<IBackupProvider>()
            .ImportDataAsync(ToStream(await Export(source)), progress);

        Assert.Equal([(1, 3), (2, 3), (3, 3)], progress.Values);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a backup")]
    [InlineData("<BackupModelV1 />")]
    [InlineData("<BackupModelV1><Profiles /></BackupModelV1>")]
    public async Task Import_OfInvalidFile_Throws(string backup)
    {
        await AssertRejected(backup);
    }

    [Theory]
    [InlineData("<CurrencyCode>USD</CurrencyCode>", "<CurrencyCode>???</CurrencyCode>")]
    [InlineData("</Transactions>", "")]
    public async Task Import_OfDamagedBackup_LeavesNothing(string text, string replacement)
    {
        var source = CreateDevice();
        await AddProfile(source, "Profile", isCurrent: true);
        var backup = await Export(source);
        Assert.Contains(text, backup);

        await AssertRejected(backup.Replace(text, replacement));
    }

    [Fact]
    public async Task Import_OfTransactionWithUnknownProfile_LeavesNothing()
    {
        var source = CreateDevice();
        await AddProfile(source, "Profile", isCurrent: true);
        var backup = await Export(source);
        var profileId = (await Profiles(source))[0].Id.ToString();
        var transactions = backup.IndexOf("<Transactions>", StringComparison.Ordinal);

        await AssertRejected(backup[..transactions]
            + backup[transactions..].Replace(profileId, Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task Import_FailedWhileWriting_LeavesNothing()
    {
        var source = CreateDevice();
        await AddProfile(source, "Profile", isCurrent: true);
        var target = CreateDevice();
        var stream = ToStream(await Export(source));

        await Assert.ThrowsAsync<IOException>(() => target.GetRequiredService<IBackupProvider>()
            .ImportDataAsync(stream, new ProgressLog { FailAt = 2 }));

        Assert.Empty(await Profiles(target));
    }

    public void Dispose()
    {
        SQLite.SQLiteAsyncConnection.ResetPool();
        _directories.ForEach(d => Directory.Delete(d, recursive: true));
    }

    private ServiceProvider CreateDevice()
    {
        var directory = Directory.CreateTempSubdirectory("profitocracy-tests-").FullName;
        _directories.Add(directory);

        return new ServiceCollection()
            .RegisterInfrastructureServices(new InfrastructureConfiguration { AppDirectoryPath = directory })
            .BuildServiceProvider();
    }

    private static async Task AddProfile(IServiceProvider device, string name, bool isCurrent)
    {
        var usd = Currency.AvailableCurrencies.Usd;
        var profile = await device.GetRequiredService<IProfileRepository>().Create(new ProfileBuilder()
            .AddName(name)
            .AddCurrency(usd)
            .AddIsCurrent(isCurrent)
            .Build());
        var category = await device.GetRequiredService<ICategoryRepository>()
            .Create(CategoryFactory.CreateCategory(null, profile.Id, "Food", 100, null));
        await device.GetRequiredService<ITransactionRepository>().Create(TransactionFactory.CreateTransaction(
            null, 10, profile.Id, usd, TransactionType.Expense, SpendingType.Main, DateTime.Now, null, null,
            new(category.Id) { Name = category.Name }, null));
    }

    private static Task<List<Profile>> Profiles(IServiceProvider device)
        => device.GetRequiredService<IProfileRepository>().GetAllProfiles();

    private static async Task<string> Export(IServiceProvider device)
    {
        await using var stream = await device.GetRequiredService<IBackupProvider>().ExportDataAsync(true, true, true);
        return await new StreamReader(stream).ReadToEndAsync();
    }

    private static Task Import(IServiceProvider device, string backup)
        => device.GetRequiredService<IBackupProvider>().ImportDataAsync(ToStream(backup));

    private async Task AssertRejected(string backup)
    {
        var target = CreateDevice();

        await Assert.ThrowsAsync<InvalidBackupException>(() => Import(target, backup));

        Assert.Empty(await Profiles(target));
    }

    private static MemoryStream ToStream(string text) => new(Encoding.UTF8.GetBytes(text));

    private sealed class ProgressLog : IProgress<(int Current, int Total)>
    {
        public List<(int, int)> Values { get; } = [];
        public int? FailAt { get; init; }

        public void Report((int Current, int Total) value)
        {
            if (value.Current == FailAt)
            {
                throw new IOException("Disk is full");
            }

            Values.Add(value);
        }
    }
}
