using System.Text.Json;
using System.Text.Json.Nodes;
using Tradia.Pipeline.Abstractions;
using Tradia.Pipeline.Models;
using Tradia.Pipeline.Traduction.Moteurs.ClaudeCli;

namespace Tradia.PipelineTests.Traduction.ClaudeCli
{
    /// <summary>
    /// Vérifie la traduction par Claude avec une doublure : aucun appel réel, aucun
    /// réseau, aucun quota consommé.
    /// </summary>
    /// <remarks>
    /// On vérifie ce que ce traducteur maîtrise : ce qu'il envoie, comment il range
    /// les réponses, et qu'il signale franchement toute réponse inexploitable. Ce que
    /// Claude traduit réellement se voit dans le test d'intégration.
    /// </remarks>
    public class TraductionClaudeCliTests : ContratDeTraducteur
    {
        private FauxLanceurDeClaude lanceur;

        /// <summary>
        /// Prépare une doublure neuve qui traduit chaque zone par « FR » suivi de son texte.
        /// </summary>
        public TraductionClaudeCliTests()
        {
            lanceur = new FauxLanceurDeClaude();
        }

        /// <inheritdoc />
        protected override ITraducteur Creer()
        {
            return new TraductionClaudeCli(lanceur);
        }

        /// <summary>
        /// Chaque zone reçoit la traduction rendue pour son identifiant.
        /// </summary>
        [Fact]
        public async Task Traduire_RangeChaqueTraductionDansSaZone()
        {
            Planche planche = PlancheAvec(Zone("HELLO"), Zone("BYE"));

            Planche traduite = await new TraductionClaudeCli(lanceur)
                .TraduireAsync(planche, TestContext.Current.CancellationToken);

            Assert.Equal("FR HELLO", traduite.Zones[0].TexteTraduit);
            Assert.Equal("FR BYE", traduite.Zones[1].TexteTraduit);
        }

        /// <summary>
        /// Toute la planche part en un seul appel, bulles dans l'ordre de lecture et
        /// non dans l'ordre de détection.
        /// </summary>
        [Fact]
        public async Task Traduire_EnvoieToutesLesBullesEnUnAppelDansLOrdreDeLecture()
        {
            ZoneDeTexte seconde = Zone("SECOND");
            seconde.OrdreDeLecture = 1;
            ZoneDeTexte premiere = Zone("FIRST");
            premiere.OrdreDeLecture = 0;

            await new TraductionClaudeCli(lanceur)
                .TraduireAsync(PlancheAvec(seconde, premiere), TestContext.Current.CancellationToken);

            string entree = Assert.Single(lanceur.Entrees);

            Assert.Equal(new[] { "FIRST", "SECOND" }, TextesEnvoyes(entree));
        }

        /// <summary>
        /// Une zone sans texte n'est pas envoyée et reste non traduite.
        /// </summary>
        [Fact]
        public async Task Traduire_ZoneVide_NestPasEnvoyee()
        {
            Planche planche = PlancheAvec(Zone("HELLO"), Zone("   "));

            Planche traduite = await new TraductionClaudeCli(lanceur)
                .TraduireAsync(planche, TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "HELLO" }, TextesEnvoyes(Assert.Single(lanceur.Entrees)));
            Assert.Null(traduite.Zones[1].TexteTraduit);
        }

        /// <summary>
        /// Une planche sans aucun texte ne dépense pas d'appel.
        /// </summary>
        [Fact]
        public async Task Traduire_SansTexte_NAppellePasClaude()
        {
            await new TraductionClaudeCli(lanceur)
                .TraduireAsync(PlancheAvec(Zone(string.Empty)), TestContext.Current.CancellationToken);

            Assert.Empty(lanceur.Entrees);
        }

        /// <summary>
        /// Une bulle oubliée par Claude garde un texte traduit à <c>null</c>, comme le
        /// contrat le prévoit pour ce qui reste à faire.
        /// </summary>
        [Fact]
        public async Task Traduire_BulleOubliee_GardeUneTraductionNulle()
        {
            FauxLanceurDeClaude oublieux = new FauxLanceurDeClaude(
                _ => FauxLanceurDeClaude.Reussite(Traductions((0, "Salut"))));

            Planche traduite = await new TraductionClaudeCli(oublieux)
                .TraduireAsync(PlancheAvec(Zone("HI"), Zone("BYE")), TestContext.Current.CancellationToken);

            Assert.Equal("Salut", traduite.Zones[0].TexteTraduit);
            Assert.Null(traduite.Zones[1].TexteTraduit);
        }

        /// <summary>
        /// Un identifiant que personne n'a envoyé est ignoré, sans rien écraser.
        /// </summary>
        [Fact]
        public async Task Traduire_IdentifiantInconnu_EstIgnore()
        {
            FauxLanceurDeClaude confus = new FauxLanceurDeClaude(
                _ => FauxLanceurDeClaude.Reussite(Traductions((0, "Salut"), (42, "Intrus"))));

            Planche traduite = await new TraductionClaudeCli(confus)
                .TraduireAsync(PlancheAvec(Zone("HI")), TestContext.Current.CancellationToken);

            Assert.Equal("Salut", Assert.Single(traduite.Zones).TexteTraduit);
        }

        /// <summary>
        /// Une réponse écrite en texte, entre balises de code, est acceptée aussi.
        /// </summary>
        [Fact]
        public async Task Traduire_ReponseEnTexte_EstLueAussi()
        {
            string texte = "```json\n" + Traductions((0, "Salut")).ToJsonString() + "\n```";
            JsonObject enveloppe = new JsonObject { ["is_error"] = false, ["result"] = texte };
            FauxLanceurDeClaude bavard = new FauxLanceurDeClaude(
                _ => new SortieDeClaude(0, enveloppe.ToJsonString(), string.Empty));

            Planche traduite = await new TraductionClaudeCli(bavard)
                .TraduireAsync(PlancheAvec(Zone("HI")), TestContext.Current.CancellationToken);

            Assert.Equal("Salut", Assert.Single(traduite.Zones).TexteTraduit);
        }

        /// <summary>
        /// Une erreur signalée par claude remonte avec son message, au lieu de rendre
        /// une planche silencieusement non traduite.
        /// </summary>
        [Fact]
        public async Task Traduire_ClaudeEnErreur_LeveAvecLeMessage()
        {
            FauxLanceurDeClaude expire = new FauxLanceurDeClaude(
                _ => FauxLanceurDeClaude.Echec("OAuth session expired"));

            InvalidOperationException erreur = await Assert.ThrowsAsync<InvalidOperationException>(
                () => new TraductionClaudeCli(expire)
                    .TraduireAsync(PlancheAvec(Zone("HI")), TestContext.Current.CancellationToken));

            Assert.Contains("OAuth session expired", erreur.Message);
        }

        /// <summary>
        /// Un code de sortie non nul est une erreur, même si la sortie a l'air valide.
        /// </summary>
        [Fact]
        public async Task Traduire_CodeDeSortieNonNul_Leve()
        {
            FauxLanceurDeClaude casse = new FauxLanceurDeClaude(
                _ => new SortieDeClaude(2, FauxLanceurDeClaude.Reussite(Traductions((0, "Salut"))).Sortie, "boum"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new TraductionClaudeCli(casse)
                    .TraduireAsync(PlancheAvec(Zone("HI")), TestContext.Current.CancellationToken));
        }

        /// <summary>
        /// Une sortie qui n'est pas du JSON est signalée, avec la sortie d'erreur.
        /// </summary>
        [Fact]
        public async Task Traduire_SortieIllisible_LeveAvecLaSortieDErreur()
        {
            FauxLanceurDeClaude illisible = new FauxLanceurDeClaude(
                _ => new SortieDeClaude(1, "pas du json", "commande inconnue"));

            InvalidOperationException erreur = await Assert.ThrowsAsync<InvalidOperationException>(
                () => new TraductionClaudeCli(illisible)
                    .TraduireAsync(PlancheAvec(Zone("HI")), TestContext.Current.CancellationToken));

            Assert.Contains("commande inconnue", erreur.Message);
        }

        /// <summary>
        /// Une réponse sans liste de traductions est signalée.
        /// </summary>
        [Fact]
        public async Task Traduire_ReponseSansTraductions_Leve()
        {
            FauxLanceurDeClaude vide = new FauxLanceurDeClaude(
                _ => FauxLanceurDeClaude.Reussite(new JsonObject { ["autre"] = 1 }));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new TraductionClaudeCli(vide)
                    .TraduireAsync(PlancheAvec(Zone("HI")), TestContext.Current.CancellationToken));
        }

        /// <summary>
        /// Les arguments contraignent la réponse par un schéma, n'accordent aucun
        /// outil, ne gardent pas de session et demandent le modèle choisi.
        /// </summary>
        [Fact]
        public void ConstruireLesArguments_ContraintLaReponseEtNAccordeAucunOutil()
        {
            IReadOnlyList<string> arguments = new TraductionClaudeCli(lanceur, "opus").ConstruireLesArguments();

            Assert.Equal("-p", arguments[0]);
            Assert.Equal("json", Apres(arguments, "--output-format"));
            Assert.Equal(string.Empty, Apres(arguments, "--tools"));
            Assert.Equal("opus", Apres(arguments, "--model"));
            Assert.Contains("--no-session-persistence", arguments);

            using JsonDocument schema = JsonDocument.Parse(Apres(arguments, "--json-schema"));

            Assert.True(schema.RootElement.GetProperty("properties").TryGetProperty("traductions", out _));
        }

        /// <summary>
        /// Les arguments écartent les réglages, serveurs MCP et skills de la machine,
        /// qui multiplieraient par vingt les tokens envoyés à chaque planche.
        /// </summary>
        [Fact]
        public void ConstruireLesArguments_EcarteLEnvironnementDeLaMachine()
        {
            IReadOnlyList<string> arguments = new TraductionClaudeCli(lanceur).ConstruireLesArguments();

            Assert.Equal(string.Empty, Apres(arguments, "--setting-sources"));
            Assert.Contains("--strict-mcp-config", arguments);
            Assert.Contains("--disable-slash-commands", arguments);
        }

        /// <summary>
        /// Un modèle vide est refusé dès la construction.
        /// </summary>
        [Fact]
        public void Constructeur_ModeleVide_LeveArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new TraductionClaudeCli(lanceur, " "));
        }

        private static string Apres(IReadOnlyList<string> arguments, string option)
        {
            int position = arguments.ToList().IndexOf(option);

            Assert.True(position >= 0, $"Option {option} absente.");

            return arguments[position + 1];
        }

        private static List<string?> TextesEnvoyes(string entree)
        {
            using JsonDocument document = JsonDocument.Parse(entree);

            return document.RootElement.GetProperty("zones")
                .EnumerateArray()
                .Select(zone => zone.GetProperty("texte").GetString())
                .ToList();
        }

        private static JsonObject Traductions(params (int Id, string Texte)[] traductions)
        {
            JsonArray liste = new JsonArray();

            foreach ((int id, string texte) in traductions)
            {
                liste.Add(new JsonObject { ["id"] = id, ["texte"] = texte });
            }

            return new JsonObject { ["traductions"] = liste };
        }
    }
}
