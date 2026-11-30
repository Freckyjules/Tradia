using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Tradia.Domain.Entities;
using Tradia.Infrastructure.Data;

namespace Tradia.IntegrationTests.Data
{
    /// <summary>
    /// Vérifie que le catalogue survit à un redémarrage : la base est un vrai fichier SQLite,
    /// rouvert par un contexte neuf, comme après le redémarrage de l'API.
    /// </summary>
    public class CatalogPersistenceTests : IDisposable
    {
        private readonly string databasePath;
        private readonly DateTime now;

        /// <summary>
        /// Prépare un fichier de base propre à ce test, créé par les vraies migrations.
        /// </summary>
        public CatalogPersistenceTests()
        {
            databasePath = Path.Combine(Path.GetTempPath(), "tradia-tests-" + Guid.NewGuid().ToString("N") + ".db");
            now = new DateTime(2026, 11, 4, 10, 0, 0, DateTimeKind.Utc);

            using TradiaDbContext context = CreateContext();
            context.Database.Migrate();
        }

        /// <summary>
        /// Ferme les connexions et supprime le fichier de base.
        /// </summary>
        public void Dispose()
        {
            // Le pool garde le fichier ouvert : sous Windows, il ne pourrait pas être supprimé.
            SqliteConnection.ClearAllPools();
            File.Delete(databasePath);
        }

        /// <summary>
        /// Un manga déposé et traduit, avec ses tomes, ses pages et ses traductions, est
        /// toujours là quand on rouvre la base.
        /// </summary>
        [Fact]
        public async Task Catalog_ShouldSurviveARestart()
        {
            await using (TradiaDbContext context = CreateContext())
            {
                Manga manga = new Manga("Naruto", "en", now, "Un ninja.");
                Volume volume = manga.AddVolume(1, now);
                Page page = volume.AddPage(1, "mangas/1/volumes/1/original/001.jpg");
                Translation translation = volume.AddTranslation("opus-mt", "fr");
                context.Mangas.Add(manga);
                await context.SaveChangesAsync();

                translation.AddPage(page, "mangas/1/volumes/1/translations/1/001.jpg");
                await context.SaveChangesAsync();
            }

            await using (TradiaDbContext reopened = CreateContext())
            {
                Manga manga = await reopened.Mangas
                    .Include(m => m.Volumes).ThenInclude(v => v.Pages)
                    .Include(m => m.Volumes).ThenInclude(v => v.Translations).ThenInclude(t => t.Pages)
                    .SingleAsync();

                Assert.Equal("Naruto", manga.Title);
                Assert.Equal("Un ninja.", manga.Description);
                Assert.Equal(now, manga.LastAddedAt);

                Volume volume = Assert.Single(manga.Volumes);
                Page page = Assert.Single(volume.Pages);
                Assert.Equal("mangas/1/volumes/1/original/001.jpg", page.ImagePath);

                Translation translation = Assert.Single(volume.Translations);
                Assert.Equal("opus-mt", translation.Engine);
                TranslatedPage translatedPage = Assert.Single(translation.Pages);
                Assert.Equal(page.Id, translatedPage.PageId);
            }
        }

        /// <summary>
        /// Supprimer un manga supprime en cascade ses tomes, pages, traductions et pages traduites.
        /// </summary>
        [Fact]
        public async Task DeletingAManga_ShouldDeleteEverythingItOwns()
        {
            await using (TradiaDbContext context = CreateContext())
            {
                Manga manga = new Manga("Naruto", "en", now);
                Volume volume = manga.AddVolume(1, now);
                Page page = volume.AddPage(1, "a.jpg");
                Translation translation = volume.AddTranslation("opus-mt", "fr");
                context.Mangas.Add(manga);
                await context.SaveChangesAsync();
                translation.AddPage(page, "b.jpg");
                await context.SaveChangesAsync();
            }

            await using (TradiaDbContext context = CreateContext())
            {
                await context.Mangas.ExecuteDeleteAsync();
            }

            await using (TradiaDbContext reopened = CreateContext())
            {
                Assert.Empty(await reopened.Volumes.ToListAsync());
                Assert.Empty(await reopened.Pages.ToListAsync());
                Assert.Empty(await reopened.Translations.ToListAsync());
                Assert.Empty(await reopened.TranslatedPages.ToListAsync());
            }
        }

        /// <summary>
        /// La base refuse deux tomes de même numéro dans un manga, même si le domaine est contourné.
        /// </summary>
        [Fact]
        public async Task Database_ShouldRefuseTwoVolumesWithTheSameNumber()
        {
            await using TradiaDbContext context = CreateContext();
            Manga manga = new Manga("Naruto", "en", now);
            manga.AddVolume(1, now);
            context.Mangas.Add(manga);
            await context.SaveChangesAsync();

            await Assert.ThrowsAsync<SqliteException>(() => context.Database.ExecuteSqlRawAsync(
                "INSERT INTO Volumes (MangaId, Number) VALUES ({0}, 1)", manga.Id));
        }

        /// <summary>
        /// Crée un contexte sur le fichier de base du test.
        /// </summary>
        /// <returns>Un contexte neuf : chaque appel simule une nouvelle requête ou un redémarrage.</returns>
        private TradiaDbContext CreateContext()
        {
            DbContextOptions<TradiaDbContext> options = new DbContextOptionsBuilder<TradiaDbContext>()
                .UseSqlite("Data Source=" + databasePath)
                .Options;
            return new TradiaDbContext(options);
        }
    }
}
