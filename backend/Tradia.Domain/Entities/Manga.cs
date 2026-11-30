namespace Tradia.Domain.Entities
{
    /// <summary>
    /// Représente un manga du catalogue : un titre et ses tomes.
    /// </summary>
    /// <remarks>
    /// Un manga a toujours un titre et une langue d'origine : le seul constructeur public
    /// les exige. Ses tomes ne s'ajoutent que par <see cref="AddVolume"/>, qui garde la date
    /// de dernier ajout à jour.
    /// </remarks>
    public class Manga
    {
        private readonly List<Volume> volumes;

        /// <summary>
        /// Identifiant unique du manga.
        /// </summary>
        public int Id { get; private set; }

        /// <summary>
        /// Titre du manga.
        /// </summary>
        public string Title { get; private set; }

        /// <summary>
        /// Description facultative.
        /// </summary>
        public string? Description { get; private set; }

        /// <summary>
        /// Langue d'origine du manga (VO).
        /// </summary>
        public string OriginalLanguage { get; private set; }

        /// <summary>
        /// Chemin de l'image de couverture, relatif à la racine du stockage. Vide tant
        /// qu'aucune couverture n'est choisie.
        /// </summary>
        public string? CoverPath { get; private set; }

        /// <summary>
        /// Date (UTC) du dernier tome déposé : c'est elle qui range les mangas du plus
        /// récent au plus ancien.
        /// </summary>
        public DateTime LastAddedAt { get; private set; }

        /// <summary>
        /// Tomes du manga.
        /// </summary>
        public IReadOnlyCollection<Volume> Volumes => volumes;

        /// <summary>
        /// Réservé à EF Core, qui en a besoin pour relire la base.
        /// </summary>
        private Manga()
        {
            Title = string.Empty;
            OriginalLanguage = string.Empty;
            volumes = new List<Volume>();
        }

        /// <summary>
        /// Crée un manga sans tome.
        /// </summary>
        /// <param name="title">Le titre du manga.</param>
        /// <param name="originalLanguage">La langue d'origine.</param>
        /// <param name="addedAt">La date (UTC) de création, point de départ de <see cref="LastAddedAt"/>.</param>
        /// <param name="description">La description, si elle est connue.</param>
        /// <exception cref="ArgumentException">Le titre ou la langue d'origine est vide.</exception>
        public Manga(string title, string originalLanguage, DateTime addedAt, string? description = null)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("Le titre est obligatoire.", nameof(title));
            }

            if (string.IsNullOrWhiteSpace(originalLanguage))
            {
                throw new ArgumentException("La langue d'origine est obligatoire.", nameof(originalLanguage));
            }

            Title = title;
            OriginalLanguage = originalLanguage;
            Description = string.IsNullOrWhiteSpace(description) ? null : description;
            LastAddedAt = addedAt;
            volumes = new List<Volume>();
        }

        /// <summary>
        /// Ajoute un tome au manga et avance la date de dernier ajout.
        /// </summary>
        /// <param name="number">Le numéro du tome.</param>
        /// <param name="addedAt">La date (UTC) du dépôt.</param>
        /// <returns>Le tome créé, sans page pour l'instant.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Le numéro n'est pas strictement positif.</exception>
        /// <exception cref="InvalidOperationException">Le manga a déjà un tome portant ce numéro.</exception>
        public Volume AddVolume(int number, DateTime addedAt)
        {
            if (volumes.Any(v => v.Number == number))
            {
                throw new InvalidOperationException($"Le tome {number} existe déjà dans ce manga.");
            }

            Volume volume = new Volume(number);
            volumes.Add(volume);
            LastAddedAt = addedAt;
            return volume;
        }

        /// <summary>
        /// Définit l'image de couverture du manga.
        /// </summary>
        /// <param name="coverPath">Le chemin de l'image, relatif à la racine du stockage.</param>
        /// <exception cref="ArgumentException">Le chemin est vide.</exception>
        public void SetCover(string coverPath)
        {
            if (string.IsNullOrWhiteSpace(coverPath))
            {
                throw new ArgumentException("Le chemin de la couverture est obligatoire.", nameof(coverPath));
            }

            CoverPath = coverPath;
        }
    }
}
