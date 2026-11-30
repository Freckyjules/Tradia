using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tradia.Pipeline.Abstractions;
using Tradia.Pipeline.Models;

namespace Tradia.Pipeline.Traduction.Moteurs.ClaudeCli
{
    /// <summary>
    /// Traduit une planche en confiant tout son dialogue à Claude, par la ligne de
    /// commande <c>claude -p</c> et l'abonnement de la machine.
    /// </summary>
    /// <remarks>
    /// Contrairement aux modèles locaux, qui traduisent phrase par phrase, toute la
    /// planche part en <b>un seul appel</b>, bulles dans l'ordre de lecture : Claude voit
    /// le dialogue entier et peut choisir un temps, un registre ou le genre d'un
    /// pronom d'après les répliques voisines. C'est exactement ce que le contrat de
    /// <see cref="ITraducteur"/> réserve aux moteurs qui en sont capables.
    /// <para>
    /// La réponse est contrainte par un schéma JSON (<c>--json-schema</c>) : une
    /// traduction par identifiant de zone. On ne cherche donc pas les traductions dans
    /// du texte libre, et une bulle oubliée se voit tout de suite — elle garde un
    /// texte traduit à <c>null</c>, comme le contrat le prévoit.
    /// </para>
    /// <para>
    /// La consigne système remplace celle de Claude Code (<c>--system-prompt</c>) et
    /// aucun outil n'est accordé (<c>--tools ""</c>) : on veut un traducteur, pas un
    /// agent qui explorerait le disque. Chaque appel est sans mémoire
    /// (<c>--no-session-persistence</c>), ce qui respecte la règle « aucune mémoire
    /// cachée » du contrat.
    /// </para>
    /// <para>
    /// L'environnement de la machine est écarté : aucun réglage utilisateur ni projet
    /// (<c>--setting-sources ""</c>), aucun serveur MCP (<c>--strict-mcp-config</c>),
    /// aucune skill (<c>--disable-slash-commands</c>). Sans ça, <c>claude</c> joint à
    /// chaque appel les <c>CLAUDE.md</c>, skills, plugins et outils MCP de la machine :
    /// mesuré sur une planche de sept bulles, environ 39 000 tokens d'entrée au lieu
    /// de 2 000, pour la même traduction.
    /// </para>
    /// <para>
    /// Rien n'est chargé en mémoire : <see cref="Dispose"/> ne fait rien.
    /// </para>
    /// </remarks>
    public class TraductionClaudeCli : ITraducteur
    {
        /// <summary>
        /// Modèle utilisé quand rien d'autre n'est précisé : un bon compromis entre
        /// qualité de traduction, durée d'un appel et consommation du quota.
        /// </summary>
        public const string ModeleParDefaut = "sonnet";

        private const string ConsigneSysteme =
            "Tu es un traducteur professionnel de mangas, de l'anglais vers le français.\n" +
            "Tu reçois un JSON {\"zones\": [{\"id\", \"texte\"}]} : les bulles d'une même planche, " +
            "dans l'ordre de lecture. Elles forment un dialogue : sers-toi des répliques voisines " +
            "pour choisir le temps, le registre, le tutoiement ou le vouvoiement, le genre.\n" +
            "Règles :\n" +
            "- Traduis le sens et le ton, pas mot à mot. Écris un français naturel, comme dans " +
            "un manga publié en France.\n" +
            "- Reste concis : la traduction doit tenir dans la même bulle que l'original.\n" +
            "- Le texte vient d'une reconnaissance de caractères : il est souvent tout en " +
            "majuscules et peut contenir des erreurs. Corrige-les d'après le contexte.\n" +
            "- Écris toujours en casse normale (majuscule en début de phrase et aux noms propres " +
            "seulement), même si l'original est tout en majuscules, et même pour un cri : " +
            "l'intensité passe par la ponctuation.\n" +
            "- Garde les noms propres. Adapte les onomatopées en français.\n" +
            "- Si un texte n'est que du bruit sans sens, rends une chaîne vide pour cet id.\n" +
            "- Rends exactement une traduction par id reçu, sans note ni commentaire.";

        private const string Demande =
            "Traduis en français les bulles de manga fournies en JSON sur l'entrée standard.";

        private const string Schema =
            "{\"type\":\"object\",\"properties\":{\"traductions\":{\"type\":\"array\",\"items\":" +
            "{\"type\":\"object\",\"properties\":{\"id\":{\"type\":\"integer\"},\"texte\":" +
            "{\"type\":\"string\"}},\"required\":[\"id\",\"texte\"],\"additionalProperties\":false}}}," +
            "\"required\":[\"traductions\"],\"additionalProperties\":false}";

        private static readonly JsonSerializerOptions EcritureLisible = new JsonSerializerOptions
        {
            // Les accents et apostrophes restent lisibles dans ce qui part vers claude,
            // au lieu de séquences é : c'est du texte à traduire, pas du HTML.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly ILanceurDeClaude lanceur;
        private readonly string modele;

        /// <summary>
        /// Le modèle Claude demandé à chaque appel.
        /// </summary>
        public string Modele
        {
            get { return modele; }
        }

        /// <summary>
        /// Initialise le traducteur avec le modèle par défaut.
        /// </summary>
        /// <param name="lanceur">Ce qui exécute réellement <c>claude</c>.</param>
        /// <exception cref="ArgumentNullException">
        /// Levée si <paramref name="lanceur"/> vaut <c>null</c>.
        /// </exception>
        public TraductionClaudeCli(ILanceurDeClaude lanceur)
            : this(lanceur, ModeleParDefaut)
        {
        }

        /// <summary>
        /// Initialise le traducteur.
        /// </summary>
        /// <param name="lanceur">Ce qui exécute réellement <c>claude</c>.</param>
        /// <param name="modele">
        /// Le modèle à demander, sous la forme acceptée par <c>claude --model</c>
        /// (<c>sonnet</c>, <c>opus</c>, ou un nom complet).
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Levée si <paramref name="lanceur"/> vaut <c>null</c>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Levée si <paramref name="modele"/> est vide.
        /// </exception>
        public TraductionClaudeCli(ILanceurDeClaude lanceur, string modele)
        {
            if (string.IsNullOrWhiteSpace(modele))
            {
                throw new ArgumentException("Le modèle Claude doit être renseigné.", nameof(modele));
            }

            this.lanceur = lanceur ?? throw new ArgumentNullException(nameof(lanceur));
            this.modele = modele;
        }

        /// <inheritdoc />
        /// <exception cref="InvalidOperationException">
        /// Levée si <c>claude</c> signale une erreur ou rend une réponse illisible.
        /// </exception>
        public async Task<Planche> TraduireAsync(Planche planche, CancellationToken jetonAnnulation = default)
        {
            if (planche == null)
            {
                throw new ArgumentNullException(nameof(planche));
            }

            List<int> aTraduire = ChoisirLesZones(planche.Zones);

            // Rien à traduire : inutile de dépenser un appel et plusieurs secondes.
            if (aTraduire.Count == 0)
            {
                return planche.AvecZones(planche.Zones);
            }

            string entree = Serialiser(planche.Zones, aTraduire);

            SortieDeClaude sortie = await lanceur.ExecuterAsync(ConstruireLesArguments(), entree, jetonAnnulation);

            Dictionary<int, string> traductions = Interpreter(sortie);

            foreach (int identifiant in aTraduire)
            {
                if (traductions.TryGetValue(identifiant, out string? texte))
                {
                    planche.Zones[identifiant].TexteTraduit = texte;
                }
            }

            return planche.AvecZones(planche.Zones);
        }

        /// <summary>
        /// Ne libère rien : ce traducteur ne retient aucune ressource entre deux appels.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Construit les arguments passés à <c>claude</c> pour chaque planche.
        /// </summary>
        /// <returns>Les arguments, un par case.</returns>
        public IReadOnlyList<string> ConstruireLesArguments()
        {
            return new List<string>
            {
                "-p", Demande,
                "--output-format", "json",
                "--json-schema", Schema,
                "--system-prompt", ConsigneSysteme,
                "--tools", string.Empty,
                "--no-session-persistence",
                "--setting-sources", string.Empty,
                "--strict-mcp-config",
                "--disable-slash-commands",
                "--model", modele
            };
        }

        /// <summary>
        /// Retient les zones qui portent du texte, rangées dans l'ordre de lecture ;
        /// l'identifiant d'une zone est sa position dans la planche.
        /// </summary>
        private static List<int> ChoisirLesZones(IReadOnlyList<ZoneDeTexte> zones)
        {
            return Enumerable.Range(0, zones.Count)
                .Where(indice => !string.IsNullOrWhiteSpace(zones[indice].TexteOriginal))
                .OrderBy(indice => zones[indice].OrdreDeLecture ?? int.MaxValue)
                .ThenBy(indice => indice)
                .ToList();
        }

        private static string Serialiser(IReadOnlyList<ZoneDeTexte> zones, List<int> aTraduire)
        {
            JsonArray tableau = new JsonArray();

            foreach (int identifiant in aTraduire)
            {
                tableau.Add(new JsonObject
                {
                    ["id"] = identifiant,
                    ["texte"] = zones[identifiant].TexteOriginal
                });
            }

            JsonObject racine = new JsonObject { ["zones"] = tableau };

            return racine.ToJsonString(EcritureLisible);
        }

        private static Dictionary<int, string> Interpreter(SortieDeClaude sortie)
        {
            JsonDocument enveloppe;

            try
            {
                enveloppe = JsonDocument.Parse(sortie.Sortie);
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException(
                    $"claude a rendu une sortie illisible (code {sortie.CodeDeSortie}). " +
                    $"Sortie d'erreur : {Resumer(sortie.Erreurs)}",
                    exception);
            }

            using (enveloppe)
            {
                JsonElement racine = enveloppe.RootElement;

                if (racine.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidOperationException(
                        $"claude a rendu un JSON inattendu : {Resumer(sortie.Sortie)}");
                }

                if (sortie.CodeDeSortie != 0 || EstEnErreur(racine))
                {
                    throw new InvalidOperationException(
                        $"claude a signalé une erreur (code {sortie.CodeDeSortie}) : " +
                        $"{Resumer(LireLeTexte(racine) ?? sortie.Erreurs)}");
                }

                return LireLesTraductions(TrouverLaReponse(racine));
            }
        }

        private static bool EstEnErreur(JsonElement racine)
        {
            return racine.TryGetProperty("is_error", out JsonElement erreur)
                && erreur.ValueKind == JsonValueKind.True;
        }

        private static string? LireLeTexte(JsonElement racine)
        {
            if (racine.TryGetProperty("result", out JsonElement texte) && texte.ValueKind == JsonValueKind.String)
            {
                return texte.GetString();
            }

            return null;
        }

        /// <summary>
        /// Trouve la réponse structurée. Avec <c>--json-schema</c>, elle arrive à part
        /// dans <c>structured_output</c> ; on accepte aussi un JSON écrit dans le texte de
        /// la réponse, pour ne pas dépendre d'un détail de la ligne de commande.
        /// </summary>
        private static JsonElement TrouverLaReponse(JsonElement racine)
        {
            if (racine.TryGetProperty("structured_output", out JsonElement structuree)
                && structuree.ValueKind == JsonValueKind.Object)
            {
                return structuree.Clone();
            }

            string? texte = LireLeTexte(racine);

            if (texte != null)
            {
                try
                {
                    using JsonDocument document = JsonDocument.Parse(RetirerLesBalisesDeCode(texte));

                    return document.RootElement.Clone();
                }
                catch (JsonException)
                {
                    // Pas du JSON : l'erreur ci-dessous le dira, avec le texte reçu.
                }
            }

            throw new InvalidOperationException(
                $"claude n'a rendu aucune traduction exploitable : {Resumer(texte ?? string.Empty)}");
        }

        private static Dictionary<int, string> LireLesTraductions(JsonElement reponse)
        {
            if (reponse.ValueKind != JsonValueKind.Object
                || !reponse.TryGetProperty("traductions", out JsonElement liste)
                || liste.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException(
                    $"La réponse de claude ne contient pas de liste « traductions » : {Resumer(reponse.GetRawText())}");
            }

            Dictionary<int, string> traductions = new Dictionary<int, string>();

            foreach (JsonElement element in liste.EnumerateArray())
            {
                if (element.ValueKind == JsonValueKind.Object
                    && element.TryGetProperty("id", out JsonElement id)
                    && id.TryGetInt32(out int identifiant)
                    && element.TryGetProperty("texte", out JsonElement texte)
                    && texte.ValueKind == JsonValueKind.String)
                {
                    // Un identifiant répété garde sa première traduction : la suivante
                    // ne peut être qu'une redite ou une confusion.
                    traductions.TryAdd(identifiant, texte.GetString() ?? string.Empty);
                }
            }

            return traductions;
        }

        private static string RetirerLesBalisesDeCode(string texte)
        {
            string nettoye = texte.Trim();

            if (!nettoye.StartsWith("```", StringComparison.Ordinal))
            {
                return nettoye;
            }

            int debut = nettoye.IndexOf('\n');
            int fin = nettoye.LastIndexOf("```", StringComparison.Ordinal);

            return debut >= 0 && fin > debut ? nettoye.Substring(debut + 1, fin - debut - 1) : nettoye;
        }

        private static string Resumer(string texte)
        {
            const int Longueur = 500;

            string nettoye = texte.Trim();

            return nettoye.Length <= Longueur ? nettoye : nettoye.Substring(0, Longueur) + "…";
        }
    }
}
