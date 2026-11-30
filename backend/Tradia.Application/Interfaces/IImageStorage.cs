namespace Tradia.Application.Interfaces
{
    /// <summary>
    /// Interface du stockage des images (pages, couvertures). Les chemins sont toujours
    /// relatifs à une racine que l'implémentation connaît : la base ne garde que ces chemins.
    /// </summary>
    public interface IImageStorage
    {
        /// <summary>
        /// Enregistre une image, en remplaçant celle qui porte déjà ce chemin.
        /// </summary>
        /// <param name="relativePath">Le chemin de l'image, relatif à la racine du stockage.</param>
        /// <param name="content">Le contenu de l'image.</param>
        /// <param name="ct">Le jeton d'annulation.</param>
        /// <exception cref="ArgumentException">Le chemin est vide ou sort de la racine du stockage.</exception>
        Task SaveAsync(string relativePath, Stream content, CancellationToken ct);

        /// <summary>
        /// Ouvre une image en lecture. L'appelant ferme le flux.
        /// </summary>
        /// <param name="relativePath">Le chemin de l'image, relatif à la racine du stockage.</param>
        /// <param name="ct">Le jeton d'annulation.</param>
        /// <returns>Le flux de l'image, ou <c>null</c> si elle n'existe pas.</returns>
        /// <exception cref="ArgumentException">Le chemin est vide ou sort de la racine du stockage.</exception>
        Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct);

        /// <summary>
        /// Supprime une image. Sans effet si elle n'existe pas.
        /// </summary>
        /// <param name="relativePath">Le chemin de l'image, relatif à la racine du stockage.</param>
        /// <param name="ct">Le jeton d'annulation.</param>
        /// <exception cref="ArgumentException">Le chemin est vide ou sort de la racine du stockage.</exception>
        Task DeleteAsync(string relativePath, CancellationToken ct);
    }
}
