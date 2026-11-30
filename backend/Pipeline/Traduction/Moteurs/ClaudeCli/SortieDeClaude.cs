namespace Tradia.Pipeline.Traduction.Moteurs.ClaudeCli
{
    /// <summary>
    /// Ce qu'un appel à la ligne de commande <c>claude</c> a rendu : son code de
    /// sortie et ses deux flux, tels quels.
    /// </summary>
    /// <remarks>
    /// Le code de sortie seul ne suffit pas : en cas d'échec, <c>claude -p
    /// --output-format json</c> écrit quand même un JSON sur la sortie standard, et
    /// c'est lui qui porte la vraie raison (session expirée, quota atteint…). On garde
    /// donc tout, et c'est le traducteur qui décide quoi en montrer.
    /// </remarks>
    public class SortieDeClaude
    {
        private int codeDeSortie;
        private string sortie;
        private string erreurs;

        /// <summary>
        /// Code de sortie du processus ; zéro quand tout s'est bien passé.
        /// </summary>
        public int CodeDeSortie
        {
            get { return codeDeSortie; }
        }

        /// <summary>
        /// Ce que le processus a écrit sur sa sortie standard.
        /// </summary>
        public string Sortie
        {
            get { return sortie; }
        }

        /// <summary>
        /// Ce que le processus a écrit sur sa sortie d'erreur.
        /// </summary>
        public string Erreurs
        {
            get { return erreurs; }
        }

        /// <summary>
        /// Initialise le résultat d'un appel.
        /// </summary>
        /// <param name="codeDeSortie">Le code de sortie du processus.</param>
        /// <param name="sortie">Le contenu de la sortie standard.</param>
        /// <param name="erreurs">Le contenu de la sortie d'erreur.</param>
        /// <exception cref="ArgumentNullException">
        /// Levée si <paramref name="sortie"/> ou <paramref name="erreurs"/> vaut <c>null</c>.
        /// </exception>
        public SortieDeClaude(int codeDeSortie, string sortie, string erreurs)
        {
            this.codeDeSortie = codeDeSortie;
            this.sortie = sortie ?? throw new ArgumentNullException(nameof(sortie));
            this.erreurs = erreurs ?? throw new ArgumentNullException(nameof(erreurs));
        }
    }
}
