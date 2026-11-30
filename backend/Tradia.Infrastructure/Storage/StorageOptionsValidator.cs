using Microsoft.Extensions.Options;

namespace Tradia.Infrastructure.Storage
{
    /// <summary>
    /// Vérifie au démarrage que les réglages du stockage sont complets.
    /// </summary>
    public class StorageOptionsValidator : IValidateOptions<StorageOptions>
    {
        /// <inheritdoc />
        public ValidateOptionsResult Validate(string? name, StorageOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.RootPath))
            {
                return ValidateOptionsResult.Fail("Storage:RootPath est obligatoire : indiquer le dossier où ranger les images.");
            }

            return ValidateOptionsResult.Success;
        }
    }
}
