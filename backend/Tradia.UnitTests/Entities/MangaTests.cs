using Tradia.Domain.Entities;

namespace Tradia.UnitTests.Entities
{
    /// <summary>
    /// Tests de <see cref="Manga"/> et de la construction de ses tomes.
    /// </summary>
    public class MangaTests
    {
        private readonly DateTime now;

        /// <summary>
        /// Fixe la date de référence des tests.
        /// </summary>
        public MangaTests()
        {
            now = new DateTime(2026, 11, 4, 10, 0, 0, DateTimeKind.Utc);
        }

        /// <summary>
        /// Un manga sans titre ne peut pas être créé.
        /// </summary>
        /// <param name="title">Le titre invalide.</param>
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Constructor_ShouldThrow_WhenTitleIsBlank(string title)
        {
            Assert.Throws<ArgumentException>(() => new Manga(title, "en", now));
        }

        /// <summary>
        /// Un manga sans langue d'origine ne peut pas être créé.
        /// </summary>
        [Fact]
        public void Constructor_ShouldThrow_WhenOriginalLanguageIsBlank()
        {
            Assert.Throws<ArgumentException>(() => new Manga("Naruto", " ", now));
        }

        /// <summary>
        /// Une description faite d'espaces compte comme une description absente.
        /// </summary>
        [Fact]
        public void Constructor_ShouldIgnoreDescription_WhenItIsBlank()
        {
            Manga manga = new Manga("Naruto", "en", now, "   ");

            Assert.Null(manga.Description);
        }

        /// <summary>
        /// Ajouter un tome avance la date de dernier ajout du manga.
        /// </summary>
        [Fact]
        public void AddVolume_ShouldUpdateLastAddedAt()
        {
            Manga manga = new Manga("Naruto", "en", now);
            DateTime later = now.AddDays(3);

            manga.AddVolume(1, later);

            Assert.Equal(later, manga.LastAddedAt);
        }

        /// <summary>
        /// Deux tomes d'un même manga ne peuvent pas avoir le même numéro.
        /// </summary>
        [Fact]
        public void AddVolume_ShouldThrow_WhenNumberAlreadyExists()
        {
            Manga manga = new Manga("Naruto", "en", now);
            manga.AddVolume(1, now);

            Assert.Throws<InvalidOperationException>(() => manga.AddVolume(1, now));
        }

        /// <summary>
        /// Les numéros de tome commencent à 1.
        /// </summary>
        [Fact]
        public void AddVolume_ShouldThrow_WhenNumberIsNotPositive()
        {
            Manga manga = new Manga("Naruto", "en", now);

            Assert.Throws<ArgumentOutOfRangeException>(() => manga.AddVolume(0, now));
        }

        /// <summary>
        /// La couverture ne peut pas être un chemin vide.
        /// </summary>
        [Fact]
        public void SetCover_ShouldThrow_WhenPathIsBlank()
        {
            Manga manga = new Manga("Naruto", "en", now);

            Assert.Throws<ArgumentException>(() => manga.SetCover(" "));
        }

        /// <summary>
        /// Deux pages d'un même tome ne peuvent pas avoir le même numéro.
        /// </summary>
        [Fact]
        public void AddPage_ShouldThrow_WhenNumberAlreadyExists()
        {
            Manga manga = new Manga("Naruto", "en", now);
            Volume volume = manga.AddVolume(1, now);
            volume.AddPage(1, "mangas/1/volumes/1/original/001.jpg");

            Assert.Throws<InvalidOperationException>(() => volume.AddPage(1, "mangas/1/volumes/1/original/001bis.jpg"));
        }

        /// <summary>
        /// Une page sans chemin d'image ne peut pas exister.
        /// </summary>
        [Fact]
        public void AddPage_ShouldThrow_WhenImagePathIsBlank()
        {
            Manga manga = new Manga("Naruto", "en", now);
            Volume volume = manga.AddVolume(1, now);

            Assert.Throws<ArgumentException>(() => volume.AddPage(1, string.Empty));
        }

        /// <summary>
        /// Une traduction exige un moteur et une langue.
        /// </summary>
        [Fact]
        public void AddTranslation_ShouldThrow_WhenEngineIsBlank()
        {
            Manga manga = new Manga("Naruto", "en", now);
            Volume volume = manga.AddVolume(1, now);

            Assert.Throws<ArgumentException>(() => volume.AddTranslation(" ", "fr"));
        }

        /// <summary>
        /// Une page d'origine pas encore enregistrée (sans identifiant) ne peut pas être traduite.
        /// </summary>
        [Fact]
        public void TranslationAddPage_ShouldThrow_WhenOriginalPageIsNotSaved()
        {
            Manga manga = new Manga("Naruto", "en", now);
            Volume volume = manga.AddVolume(1, now);
            Page page = volume.AddPage(1, "mangas/1/volumes/1/original/001.jpg");
            Translation translation = volume.AddTranslation("opus-mt", "fr");

            Assert.Throws<InvalidOperationException>(() => translation.AddPage(page, "mangas/1/volumes/1/traductions/1/001.jpg"));
        }
    }
}
