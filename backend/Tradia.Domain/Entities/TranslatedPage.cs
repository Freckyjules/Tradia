namespace Tradia.Domain.Entities
{
    /// <summary>
    /// Représente la version traduite d'une page d'origine, dans une traduction donnée.
    /// </summary>
    public class TranslatedPage
    {
        /// <summary>
        /// Identifiant unique de la page traduite.
        /// </summary>
        public int Id { get; private set; }

        /// <summary>
        /// Identifiant de la traduction à laquelle la page appartient.
        /// </summary>
        public int TranslationId { get; private set; }

        /// <summary>
        /// Identifiant de la page d'origine dont celle-ci est la traduction.
        /// </summary>
        public int PageId { get; private set; }

        /// <summary>
        /// Chemin de l'image traduite, relatif à la racine du stockage.
        /// </summary>
        public string ImagePath { get; private set; }

        /// <summary>
        /// Réservé à EF Core, qui en a besoin pour relire la base.
        /// </summary>
        private TranslatedPage()
        {
            ImagePath = string.Empty;
        }

        /// <summary>
        /// Crée une page traduite. Seul <see cref="Translation.AddPage"/> l'appelle.
        /// </summary>
        /// <param name="pageId">L'identifiant de la page d'origine.</param>
        /// <param name="imagePath">Le chemin de l'image traduite, relatif à la racine du stockage.</param>
        /// <exception cref="ArgumentException">Le chemin est vide.</exception>
        internal TranslatedPage(int pageId, string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                throw new ArgumentException("Le chemin de l'image est obligatoire.", nameof(imagePath));
            }

            PageId = pageId;
            ImagePath = imagePath;
        }
    }
}
