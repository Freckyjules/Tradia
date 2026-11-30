namespace Tradia.Domain.Entities
{
    /// <summary>
    /// Représente une page d'origine (VO) d'un tome.
    /// </summary>
    /// <remarks>
    /// La base ne garde que le chemin de l'image : le fichier vit dans le stockage.
    /// </remarks>
    public class Page
    {
        /// <summary>
        /// Identifiant unique de la page.
        /// </summary>
        public int Id { get; private set; }

        /// <summary>
        /// Identifiant du tome auquel la page appartient.
        /// </summary>
        public int VolumeId { get; private set; }

        /// <summary>
        /// Numéro de la page dans le tome, à partir de 1.
        /// </summary>
        public int Number { get; private set; }

        /// <summary>
        /// Chemin de l'image, relatif à la racine du stockage.
        /// </summary>
        public string ImagePath { get; private set; }

        /// <summary>
        /// Réservé à EF Core, qui en a besoin pour relire la base.
        /// </summary>
        private Page()
        {
            ImagePath = string.Empty;
        }

        /// <summary>
        /// Crée une page. Seul <see cref="Volume.AddPage"/> l'appelle.
        /// </summary>
        /// <param name="number">Le numéro de la page.</param>
        /// <param name="imagePath">Le chemin de l'image, relatif à la racine du stockage.</param>
        /// <exception cref="ArgumentOutOfRangeException">Le numéro n'est pas strictement positif.</exception>
        /// <exception cref="ArgumentException">Le chemin est vide.</exception>
        internal Page(int number, string imagePath)
        {
            if (number < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(number), "Le numéro de page commence à 1.");
            }

            if (string.IsNullOrWhiteSpace(imagePath))
            {
                throw new ArgumentException("Le chemin de l'image est obligatoire.", nameof(imagePath));
            }

            Number = number;
            ImagePath = imagePath;
        }
    }
}
