using Microsoft.Extensions.Options;
using Tradia.Application.Interfaces;

namespace Tradia.Infrastructure.Storage
{
    /// <summary>
    /// Stocke les images comme des fichiers, sous un dossier racine.
    /// </summary>
    public class DiskImageStorage : IImageStorage
    {
        private readonly string rootPath;
        private readonly StringComparison pathComparison;

        /// <summary>
        /// Initialise le stockage sur le dossier racine configuré.
        /// </summary>
        /// <param name="options">Les réglages du stockage.</param>
        public DiskImageStorage(IOptions<StorageOptions> options)
        {
            // Racine absolue et terminée par un séparateur : sert de préfixe à vérifier,
            // sans qu'un dossier voisin comme « storage-autre » passe pour un sous-dossier.
            string fullRoot = Path.GetFullPath(options.Value.RootPath);
            rootPath = Path.TrimEndingDirectorySeparator(fullRoot) + Path.DirectorySeparatorChar;

            // Windows ne distingue pas les majuscules dans les chemins, Linux si.
            pathComparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        }

        /// <inheritdoc />
        public async Task SaveAsync(string relativePath, Stream content, CancellationToken ct)
        {
            string fullPath = ResolvePath(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

            await using FileStream file = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await content.CopyToAsync(file, ct);
        }

        /// <inheritdoc />
        public Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct)
        {
            string fullPath = ResolvePath(relativePath);
            if (!File.Exists(fullPath))
            {
                return Task.FromResult<Stream?>(null);
            }

            Stream file = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            return Task.FromResult<Stream?>(file);
        }

        /// <inheritdoc />
        public Task DeleteAsync(string relativePath, CancellationToken ct)
        {
            string fullPath = ResolvePath(relativePath);

            // File.Delete ignore un fichier absent, mais plante si son dossier n'existe pas.
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Transforme un chemin relatif en chemin complet, en refusant tout ce qui sortirait
        /// de la racine (<c>..</c>, chemin absolu) : le chemin peut venir d'une archive déposée.
        /// </summary>
        /// <param name="relativePath">Le chemin relatif à la racine.</param>
        /// <returns>Le chemin complet, garanti sous la racine.</returns>
        /// <exception cref="ArgumentException">Le chemin est vide ou sort de la racine.</exception>
        private string ResolvePath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                throw new ArgumentException("Le chemin de l'image est obligatoire.", nameof(relativePath));
            }

            // Un chemin absolu ferait ignorer la racine à Path.Combine : le contrôle
            // ci-dessous le refuse, comme tout chemin remontant par « .. ».
            string fullPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
            if (!fullPath.StartsWith(rootPath, pathComparison))
            {
                throw new ArgumentException("Le chemin de l'image sort du dossier de stockage.", nameof(relativePath));
            }

            return fullPath;
        }
    }
}
