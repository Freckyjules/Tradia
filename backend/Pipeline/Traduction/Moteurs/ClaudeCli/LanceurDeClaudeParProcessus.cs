using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Tradia.Pipeline.Traduction.Moteurs.ClaudeCli
{
    /// <summary>
    /// Lance la ligne de commande <c>claude</c> dans un processus séparé.
    /// </summary>
    /// <remarks>
    /// Les arguments passent un par un par <see cref="ProcessStartInfo.ArgumentList"/>,
    /// jamais en une seule chaîne : la consigne et le schéma contiennent guillemets et
    /// accolades, et les échapper à la main pour Windows est une source d'erreurs
    /// garantie. Le texte à traduire passe par l'entrée standard pour la même raison,
    /// et parce qu'une ligne de commande Windows est limitée en longueur.
    /// <para>
    /// Les deux sorties sont lues en même temps que le processus tourne. Les lire
    /// l'une après l'autre peut bloquer : si <c>claude</c> remplit le tampon de la
    /// sortie d'erreur pendant qu'on attend la sortie standard, chacun attend l'autre.
    /// </para>
    /// <para>
    /// Les variables d'une session Claude Code englobante sont retirées de
    /// l'environnement transmis. Quand le pipeline est lui-même lancé depuis Claude
    /// Code (l'application de bureau, un terminal intégré), ces variables désignent le
    /// proxy et les jetons de cette session-là, et l'appel partirait avec une
    /// identité qui n'est pas la sienne. <c>CLAUDE_CODE_OAUTH_TOKEN</c> est gardée : c'est
    /// justement elle qui connecte une machine sans navigateur.
    /// </para>
    /// </remarks>
    public class LanceurDeClaudeParProcessus : ILanceurDeClaude
    {
        /// <summary>
        /// Délai accordé par défaut à un appel. Une planche se traduit en quelques
        /// dizaines de secondes ; au-delà de cinq minutes, quelque chose est bloqué.
        /// </summary>
        public static readonly TimeSpan DelaiParDefaut = TimeSpan.FromMinutes(5);

        private readonly string executable;
        private readonly TimeSpan delai;

        /// <summary>
        /// Le programme lancé, tel que configuré.
        /// </summary>
        public string Executable
        {
            get { return executable; }
        }

        /// <summary>
        /// Initialise le lanceur avec le délai par défaut.
        /// </summary>
        /// <param name="executable">Chemin de l'exécutable <c>claude</c>.</param>
        /// <exception cref="ArgumentException">
        /// Levée si <paramref name="executable"/> est vide.
        /// </exception>
        public LanceurDeClaudeParProcessus(string executable)
            : this(executable, DelaiParDefaut)
        {
        }

        /// <summary>
        /// Initialise le lanceur.
        /// </summary>
        /// <param name="executable">Chemin de l'exécutable <c>claude</c>.</param>
        /// <param name="delai">Durée au-delà de laquelle un appel est abandonné.</param>
        /// <exception cref="ArgumentException">
        /// Levée si <paramref name="executable"/> est vide.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Levée si <paramref name="delai"/> n'est pas strictement positif.
        /// </exception>
        public LanceurDeClaudeParProcessus(string executable, TimeSpan delai)
        {
            if (string.IsNullOrWhiteSpace(executable))
            {
                throw new ArgumentException(
                    "Le chemin de l'exécutable claude doit être renseigné.", nameof(executable));
            }

            if (delai <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(delai), delai, "Le délai d'un appel doit être strictement positif.");
            }

            this.executable = executable;
            this.delai = delai;
        }

        /// <inheritdoc />
        public async Task<SortieDeClaude> ExecuterAsync(
            IReadOnlyList<string> arguments, string entree, CancellationToken jetonAnnulation = default)
        {
            ArgumentNullException.ThrowIfNull(arguments);
            ArgumentNullException.ThrowIfNull(entree);

            using Process processus = new Process();
            processus.StartInfo = Preparer(arguments);

            Demarrer(processus);

            using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(jetonAnnulation);
            limite.CancelAfter(delai);

            try
            {
                Task<string> lectureSortie = processus.StandardOutput.ReadToEndAsync(limite.Token);
                Task<string> lectureErreurs = processus.StandardError.ReadToEndAsync(limite.Token);

                await Ecrire(processus, entree, limite.Token);
                await processus.WaitForExitAsync(limite.Token);

                return new SortieDeClaude(processus.ExitCode, await lectureSortie, await lectureErreurs);
            }
            catch (OperationCanceledException)
            {
                Arreter(processus);

                if (jetonAnnulation.IsCancellationRequested)
                {
                    throw;
                }

                throw new TimeoutException(
                    $"claude n'a pas répondu en {delai.TotalSeconds} secondes ; le processus a été arrêté.");
            }
        }

        private ProcessStartInfo Preparer(IReadOnlyList<string> arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(executable);

            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardInput = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;

            // Sans marque d'ordre d'octets : claude lirait sinon trois octets parasites
            // en tête du JSON.
            info.StandardInputEncoding = new UTF8Encoding(false);
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;

            foreach (string argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            RetirerLaSessionEnglobante(info.Environment);

            return info;
        }

        private void Demarrer(Process processus)
        {
            try
            {
                processus.Start();
            }
            catch (Win32Exception exception)
            {
                throw new InvalidOperationException(
                    $"Impossible de lancer « {executable} ». Vérifier la clé « claude » de " +
                    "modeles.local.json : elle doit donner le chemin complet de claude.exe.",
                    exception);
            }
        }

        private static async Task Ecrire(Process processus, string entree, CancellationToken jetonAnnulation)
        {
            try
            {
                await processus.StandardInput.WriteAsync(entree.AsMemory(), jetonAnnulation);
                processus.StandardInput.Close();
            }
            catch (IOException)
            {
                // Le processus s'est arrêté avant d'avoir tout lu (argument refusé,
                // session expirée…). La raison est dans ses sorties, qu'on lit ensuite :
                // c'est elle qu'il faut montrer, pas ce tuyau cassé.
            }
        }

        private static void Arreter(Process processus)
        {
            try
            {
                processus.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Déjà terminé entre-temps : il n'y a plus rien à arrêter.
            }
        }

        private static void RetirerLaSessionEnglobante(IDictionary<string, string?> environnement)
        {
            List<string> aRetirer = environnement.Keys
                .Where(EstPropreALaSessionEnglobante)
                .ToList();

            foreach (string cle in aRetirer)
            {
                environnement.Remove(cle);
            }
        }

        private static bool EstPropreALaSessionEnglobante(string cle)
        {
            if (cle == "CLAUDE_CODE_OAUTH_TOKEN")
            {
                return false;
            }

            return cle == "CLAUDECODE"
                || cle == "ANTHROPIC_BASE_URL"
                || cle.StartsWith("CLAUDE_CODE_", StringComparison.Ordinal);
        }
    }
}
