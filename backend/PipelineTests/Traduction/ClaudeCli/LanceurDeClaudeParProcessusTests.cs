using Tradia.Pipeline.Traduction.Moteurs.ClaudeCli;

namespace Tradia.PipelineTests.Traduction.ClaudeCli
{
    /// <summary>
    /// Vérifie le lancement de processus avec <c>cmd.exe</c> à la place de
    /// <c>claude</c> : la mécanique (entrée, sorties, code, délai) est la même, sans
    /// réseau ni connexion.
    /// </summary>
    public class LanceurDeClaudeParProcessusTests
    {
        private const string Cmd = "cmd.exe";

        /// <summary>
        /// Ce qui est écrit sur l'entrée standard ressort intact sur la sortie.
        /// </summary>
        [Fact]
        public async Task Executer_TransmetLEntreeEtRendLaSortie()
        {
            LanceurDeClaudeParProcessus lanceur = new LanceurDeClaudeParProcessus(Cmd);

            SortieDeClaude sortie = await lanceur.ExecuterAsync(
                new[] { "/c", "more" }, "{\"texte\":\"HELLO\"}", TestContext.Current.CancellationToken);

            Assert.Equal(0, sortie.CodeDeSortie);
            Assert.Equal("{\"texte\":\"HELLO\"}", sortie.Sortie.Trim());
        }

        /// <summary>
        /// Le code de sortie du processus est rendu tel quel.
        /// </summary>
        [Fact]
        public async Task Executer_RendLeCodeDeSortie()
        {
            LanceurDeClaudeParProcessus lanceur = new LanceurDeClaudeParProcessus(Cmd);

            SortieDeClaude sortie = await lanceur.ExecuterAsync(
                new[] { "/c", "exit 3" }, string.Empty, TestContext.Current.CancellationToken);

            Assert.Equal(3, sortie.CodeDeSortie);
        }

        /// <summary>
        /// Un processus qui dépasse le délai est arrêté et signalé.
        /// </summary>
        [Fact]
        public async Task Executer_DelaiDepasse_LeveTimeoutException()
        {
            LanceurDeClaudeParProcessus lanceur =
                new LanceurDeClaudeParProcessus(Cmd, TimeSpan.FromMilliseconds(300));

            await Assert.ThrowsAsync<TimeoutException>(
                () => lanceur.ExecuterAsync(
                    new[] { "/c", "ping -n 30 127.0.0.1 > nul" }, string.Empty, TestContext.Current.CancellationToken));
        }

        /// <summary>
        /// Un exécutable introuvable est signalé avec la clé de configuration à vérifier.
        /// </summary>
        [Fact]
        public async Task Executer_ExecutableIntrouvable_LeveInvalidOperationException()
        {
            LanceurDeClaudeParProcessus lanceur = new LanceurDeClaudeParProcessus(@"C:\nexiste\pas\claude.exe");

            InvalidOperationException erreur = await Assert.ThrowsAsync<InvalidOperationException>(
                () => lanceur.ExecuterAsync(new[] { "-p" }, string.Empty, TestContext.Current.CancellationToken));

            Assert.Contains("modeles.local.json", erreur.Message);
        }

        /// <summary>
        /// Les variables d'une session Claude Code englobante ne sont pas transmises.
        /// </summary>
        [Fact]
        public async Task Executer_RetireLesVariablesDeLaSessionEnglobante()
        {
            Environment.SetEnvironmentVariable("CLAUDE_CODE_TEST_TRADIA", "fuite");

            try
            {
                LanceurDeClaudeParProcessus lanceur = new LanceurDeClaudeParProcessus(Cmd);

                SortieDeClaude sortie = await lanceur.ExecuterAsync(
                    new[] { "/c", "echo [%CLAUDE_CODE_TEST_TRADIA%]" }, string.Empty, TestContext.Current.CancellationToken);

                Assert.DoesNotContain("fuite", sortie.Sortie);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CLAUDE_CODE_TEST_TRADIA", null);
            }
        }
    }
}
