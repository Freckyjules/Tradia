namespace Tradia.Domain.Entities
{
    /// <summary>
    /// Représente un tome d'un manga : ses pages d'origine et ses traductions.
    /// </summary>
    public class Volume
    {
        private readonly List<Page> pages;
        private readonly List<Translation> translations;

        /// <summary>
        /// Identifiant unique du tome.
        /// </summary>
        public int Id { get; private set; }

        /// <summary>
        /// Identifiant du manga auquel le tome appartient.
        /// </summary>
        public int MangaId { get; private set; }

        /// <summary>
        /// Numéro du tome dans le manga, à partir de 1.
        /// </summary>
        public int Number { get; private set; }

        /// <summary>
        /// Pages d'origine du tome.
        /// </summary>
        public IReadOnlyCollection<Page> Pages => pages;

        /// <summary>
        /// Traductions du tome.
        /// </summary>
        public IReadOnlyCollection<Translation> Translations => translations;

        /// <summary>
        /// Réservé à EF Core, qui en a besoin pour relire la base.
        /// </summary>
        private Volume()
        {
            pages = new List<Page>();
            translations = new List<Translation>();
        }

        /// <summary>
        /// Crée un tome sans page. Seul <see cref="Manga.AddVolume"/> l'appelle, pour
        /// qu'un tome ne reste jamais sans manga.
        /// </summary>
        /// <param name="number">Le numéro du tome.</param>
        /// <exception cref="ArgumentOutOfRangeException">Le numéro n'est pas strictement positif.</exception>
        internal Volume(int number)
        {
            if (number < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(number), "Le numéro de tome commence à 1.");
            }

            Number = number;
            pages = new List<Page>();
            translations = new List<Translation>();
        }

        /// <summary>
        /// Ajoute une page d'origine au tome.
        /// </summary>
        /// <param name="number">Le numéro de la page dans le tome.</param>
        /// <param name="imagePath">Le chemin de l'image, relatif à la racine du stockage.</param>
        /// <returns>La page créée.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Le numéro n'est pas strictement positif.</exception>
        /// <exception cref="ArgumentException">Le chemin est vide.</exception>
        /// <exception cref="InvalidOperationException">Le tome a déjà une page portant ce numéro.</exception>
        public Page AddPage(int number, string imagePath)
        {
            if (pages.Any(p => p.Number == number))
            {
                throw new InvalidOperationException($"La page {number} existe déjà dans ce tome.");
            }

            Page page = new Page(number, imagePath);
            pages.Add(page);
            return page;
        }

        /// <summary>
        /// Ajoute une traduction au tome.
        /// </summary>
        /// <param name="engine">Le moteur de traduction employé.</param>
        /// <param name="targetLanguage">La langue de la traduction.</param>
        /// <returns>La traduction créée, sans page pour l'instant.</returns>
        /// <exception cref="ArgumentException">Le moteur ou la langue est vide.</exception>
        public Translation AddTranslation(string engine, string targetLanguage)
        {
            Translation translation = new Translation(engine, targetLanguage);
            translations.Add(translation);
            return translation;
        }
    }
}
