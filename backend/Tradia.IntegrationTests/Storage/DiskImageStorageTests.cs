using Microsoft.Extensions.Options;
using Tradia.Infrastructure.Storage;

namespace Tradia.IntegrationTests.Storage
{
    /// <summary>
    /// Tests de <see cref="DiskImageStorage"/> sur un vrai dossier temporaire.
    /// </summary>
    public class DiskImageStorageTests : IDisposable
    {
        private readonly string rootPath;
        private readonly DiskImageStorage storage;

        /// <summary>
        /// Prépare un stockage neuf sur un dossier temporaire propre à ce test.
        /// </summary>
        public DiskImageStorageTests()
        {
            rootPath = Path.Combine(Path.GetTempPath(), "tradia-tests-" + Guid.NewGuid().ToString("N"));
            storage = CreateStorage(rootPath);
        }

        /// <summary>
        /// Supprime le dossier temporaire.
        /// </summary>
        public void Dispose()
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }
        }

        /// <summary>
        /// Une image enregistrée se relit à l'identique, même dans des sous-dossiers à créer.
        /// </summary>
        [Fact]
        public async Task SaveAsync_ShouldAllowReadingTheSameBytes()
        {
            byte[] bytes = { 1, 2, 3, 4, 5 };

            await storage.SaveAsync("mangas/1/volumes/1/original/001.jpg", new MemoryStream(bytes), CancellationToken.None);

            await using Stream? stream = await storage.OpenReadAsync("mangas/1/volumes/1/original/001.jpg", CancellationToken.None);
            Assert.NotNull(stream);
            using MemoryStream copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            Assert.Equal(bytes, copy.ToArray());
        }

        /// <summary>
        /// Enregistrer sous un chemin déjà utilisé remplace l'ancienne image.
        /// </summary>
        [Fact]
        public async Task SaveAsync_ShouldReplaceExistingImage()
        {
            await storage.SaveAsync("a.jpg", new MemoryStream(new byte[] { 1, 1, 1 }), CancellationToken.None);

            await storage.SaveAsync("a.jpg", new MemoryStream(new byte[] { 9 }), CancellationToken.None);

            await using Stream? stream = await storage.OpenReadAsync("a.jpg", CancellationToken.None);
            Assert.Equal(1, stream!.Length);
        }

        /// <summary>
        /// Lire une image absente donne <c>null</c> et non une exception.
        /// </summary>
        [Fact]
        public async Task OpenReadAsync_ShouldReturnNull_WhenImageDoesNotExist()
        {
            Stream? stream = await storage.OpenReadAsync("absente.jpg", CancellationToken.None);

            Assert.Null(stream);
        }

        /// <summary>
        /// Une image supprimée ne peut plus être lue.
        /// </summary>
        [Fact]
        public async Task DeleteAsync_ShouldRemoveImage()
        {
            await storage.SaveAsync("a.jpg", new MemoryStream(new byte[] { 1 }), CancellationToken.None);

            await storage.DeleteAsync("a.jpg", CancellationToken.None);

            Assert.Null(await storage.OpenReadAsync("a.jpg", CancellationToken.None));
        }

        /// <summary>
        /// Supprimer une image absente est sans effet.
        /// </summary>
        [Fact]
        public async Task DeleteAsync_ShouldNotThrow_WhenImageDoesNotExist()
        {
            await storage.DeleteAsync("absente.jpg", CancellationToken.None);
        }

        /// <summary>
        /// Un chemin qui remonte hors de la racine, ou qui est absolu, est refusé : il pourrait
        /// venir d'un nom de fichier piégé dans une archive.
        /// </summary>
        /// <param name="path">Le chemin dangereux.</param>
        [Theory]
        [InlineData("../evasion.jpg")]
        [InlineData("mangas/../../evasion.jpg")]
        [InlineData("..")]
        [InlineData(".")]
        [InlineData("")]
        public async Task SaveAsync_ShouldRefuse_WhenPathEscapesTheRoot(string path)
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => storage.SaveAsync(path, new MemoryStream(new byte[] { 1 }), CancellationToken.None));
        }

        /// <summary>
        /// Un chemin absolu est refusé, car il ferait ignorer la racine.
        /// </summary>
        [Fact]
        public async Task SaveAsync_ShouldRefuse_WhenPathIsAbsolute()
        {
            string absolutePath = Path.Combine(Path.GetTempPath(), "evasion.jpg");

            await Assert.ThrowsAsync<ArgumentException>(
                () => storage.SaveAsync(absolutePath, new MemoryStream(new byte[] { 1 }), CancellationToken.None));
        }

        /// <summary>
        /// Un dossier voisin dont le nom commence comme la racine n'est pas un sous-dossier de la racine.
        /// </summary>
        [Fact]
        public async Task SaveAsync_ShouldRefuse_WhenPathTargetsASiblingFolder()
        {
            string siblingName = Path.GetFileName(rootPath) + "-voisin";

            await Assert.ThrowsAsync<ArgumentException>(
                () => storage.SaveAsync("../" + siblingName + "/a.jpg", new MemoryStream(new byte[] { 1 }), CancellationToken.None));
        }

        /// <summary>
        /// Changer la racine dans la configuration range les nouvelles images au nouvel endroit.
        /// </summary>
        [Fact]
        public async Task SaveAsync_ShouldWriteUnderTheConfiguredRoot()
        {
            string otherRoot = Path.Combine(Path.GetTempPath(), "tradia-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                DiskImageStorage otherStorage = CreateStorage(otherRoot);

                await otherStorage.SaveAsync("mangas/1/a.jpg", new MemoryStream(new byte[] { 1 }), CancellationToken.None);

                Assert.True(File.Exists(Path.Combine(otherRoot, "mangas", "1", "a.jpg")));
                Assert.False(Directory.Exists(rootPath));
            }
            finally
            {
                if (Directory.Exists(otherRoot))
                {
                    Directory.Delete(otherRoot, recursive: true);
                }
            }
        }

        /// <summary>
        /// Le réglage du dossier est obligatoire : sans lui, la validation échoue.
        /// </summary>
        [Fact]
        public void Validate_ShouldFail_WhenRootPathIsMissing()
        {
            StorageOptionsValidator validator = new StorageOptionsValidator();

            ValidateOptionsResult result = validator.Validate(null, new StorageOptions());

            Assert.True(result.Failed);
        }

        /// <summary>
        /// Crée un stockage sur le dossier donné.
        /// </summary>
        /// <param name="root">Le dossier racine.</param>
        /// <returns>Le stockage prêt à l'emploi.</returns>
        private static DiskImageStorage CreateStorage(string root)
        {
            StorageOptions options = new StorageOptions { RootPath = root };
            return new DiskImageStorage(Options.Create(options));
        }
    }
}
