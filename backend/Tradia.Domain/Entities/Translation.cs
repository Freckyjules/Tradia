namespace Tradia.Domain.Entities
{
    /// <summary>
    /// Représente la traduction d'un tome : un moteur, une langue et les pages traduites.
    /// </summary>
    public class Translation
    {
        private readonly List<TranslatedPage> pages;

        /// <summary>
        /// Identifiant unique de la traduction.
        /// </summary>
        public int Id { get; private set; }

        /// <summary>
        /// Identifiant du tome traduit.
        /// </summary>
        public int VolumeId { get; private set; }

        /// <summary>
        /// Moteur de traduction employé (par exemple « opus-mt » ou « nllb »).
        /// </summary>
        public string Engine { get; private set; }

        /// <summary>
        /// Langue de la traduction.
        /// </summary>
        public string TargetLanguage { get; private set; }

        /// <summary>
        /// Pages traduites jusqu'ici.
        /// </summary>
        public IReadOnlyCollection<TranslatedPage> Pages => pages;

        /// <summary>
        /// Réservé à EF Core, qui en a besoin pour relire la base.
        /// </summary>
        private Translation()
        {
            Engine = string.Empty;
            TargetLanguage = string.Empty;
            pages = new List<TranslatedPage>();
        }

        /// <summary>
        /// Crée une traduction sans page. Seul <see cref="Volume.AddTranslation"/> l'appelle.
        /// </summary>
        /// <param name="engine">Le moteur de traduction.</param>
        /// <param name="targetLanguage">La langue de la traduction.</param>
        /// <exception cref="ArgumentException">Le moteur ou la langue est vide.</exception>
        internal Translation(string engine, string targetLanguage)
        {
            if (string.IsNullOrWhiteSpace(engine))
            {
                throw new ArgumentException("Le moteur est obligatoire.", nameof(engine));
            }

            if (string.IsNullOrWhiteSpace(targetLanguage))
            {
                throw new ArgumentException("La langue de traduction est obligatoire.", nameof(targetLanguage));
            }

            Engine = engine;
            TargetLanguage = targetLanguage;
            pages = new List<TranslatedPage>();
        }

        /// <summary>
        /// Ajoute la version traduite d'une page d'origine.
        /// </summary>
        /// <param name="page">La page d'origine traduite, déjà enregistrée.</param>
        /// <param name="imagePath">Le chemin de l'image traduite, relatif à la racine du stockage.</param>
        /// <returns>La page traduite créée.</returns>
        /// <exception cref="ArgumentException">Le chemin est vide.</exception>
        /// <exception cref="InvalidOperationException">La page d'origine n'est pas encore enregistrée, ou elle est déjà traduite ici.</exception>
        public TranslatedPage AddPage(Page page, string imagePath)
        {
            if (page.Id == 0)
            {
                throw new InvalidOperationException("La page d'origine doit être enregistrée avant d'être traduite.");
            }

            if (pages.Any(p => p.PageId == page.Id))
            {
                throw new InvalidOperationException("Cette page est déjà traduite.");
            }

            TranslatedPage translatedPage = new TranslatedPage(page.Id, imagePath);
            pages.Add(translatedPage);
            return translatedPage;
        }
    }
}
