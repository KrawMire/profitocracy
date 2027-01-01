using Profitocracy.Core.Exceptions;
using Profitocracy.Core.Integrations;
using Profitocracy.Mobile.Resources.Strings;

namespace Profitocracy.Mobile.Services;

public class BackupImportService(IBackupProvider backupProvider)
{
    /// <summary>
    /// Imports the backup the user selects.
    /// </summary>
    /// <returns>False if the user cancels the file picker.</returns>
    public async Task<bool> PickAndImportAsync(IProgress<(int Current, int Total)>? progress = null)
    {
        var pickOptions = new PickOptions
        {
            PickerTitle = AppResources.ImportExport_SelectBackupFile,
        };

        var result = await FilePicker.Default.PickAsync(pickOptions);

        if (result is null)
        {
            return false;
        }

        var correctExtension = result.FileName.EndsWith(
            backupProvider.BackupFileExtension,
            StringComparison.InvariantCultureIgnoreCase);

        if (!correctExtension)
        {
            throw new Exception(AppResources.CommonError_WrongFileExtension);
        }

        await using var backupFileStream = await result.OpenReadAsync();

        try
        {
            await backupProvider.ImportDataAsync(backupFileStream, progress);
        }
        catch (InvalidBackupException ex)
        {
            throw new Exception(AppResources.CommonError_InvalidBackup, ex);
        }

        return true;
    }
}
