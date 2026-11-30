namespace Tradia.Pipeline.Traduction.Moteurs.ClaudeCli
{
    /// <summary>
    /// Exécute la ligne de commande <c>claude</c> une fois et rend ce qu'elle a écrit.
    /// </summary>
    /// <remarks>
    /// Cette séparation existe pour les tests : le traducteur construit la demande et
    /// interprète la réponse, ce qui se vérifie en millisecondes avec une doublure,
    /// alors qu'un vrai appel prend plusieurs secondes, consomme le quota de
    /// l'abonnement et exige d'être connecté.
    /// </remarks>
    public interface ILanceurDeClaude
    {
        /// <summary>
        /// Lance <c>claude</c> avec les arguments donnés, lui écrit l'entrée sur son
        /// entrée standard et attend qu'il se termine.
        /// </summary>
        /// <param name="arguments">Les arguments, un par case, sans échappement.</param>
        /// <param name="entree">Le texte à écrire sur l'entrée standard.</param>
        /// <param name="jetonAnnulation">Jeton permettant d'interrompre l'appel.</param>
        /// <returns>Le code de sortie et les deux flux du processus.</returns>
        /// <exception cref="InvalidOperationException">
        /// Levée si le processus ne peut pas être lancé.
        /// </exception>
        /// <exception cref="TimeoutException">
        /// Levée si le processus dépasse le délai accordé.
        /// </exception>
        /// <exception cref="OperationCanceledException">
        /// Levée si l'appel est interrompu via <paramref name="jetonAnnulation"/>.
        /// </exception>
        Task<SortieDeClaude> ExecuterAsync(
            IReadOnlyList<string> arguments, string entree, CancellationToken jetonAnnulation = default);
    }
}
