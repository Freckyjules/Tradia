using System.Text.Json;
using System.Text.Json.Nodes;
using Tradia.Pipeline.Traduction.Moteurs.ClaudeCli;

namespace Tradia.PipelineTests.Traduction.ClaudeCli
{
    /// <summary>
    /// Doublure de <see cref="ILanceurDeClaude"/> : n'appelle jamais <c>claude</c>,
    /// retient ce qu'on lui a demandé et rend la sortie qu'on lui a préparée.
    /// </summary>
    /// <remarks>
    /// Sans préparation, elle se comporte comme un <c>claude</c> obéissant : elle relit
    /// les zones reçues et rend pour chacune « FR » suivi du texte d'origine, dans
    /// l'enveloppe JSON réelle de <c>claude -p --output-format json</c>.
    /// </remarks>
    public class FauxLanceurDeClaude : ILanceurDeClaude
    {
        private List<IReadOnlyList<string>> arguments;
        private List<string> entrees;
        private Func<string, SortieDeClaude> reponse;

        /// <summary>
        /// Les arguments de chaque appel reçu, dans l'ordre.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<string>> Arguments
        {
            get { return arguments; }
        }

        /// <summary>
        /// Le texte écrit sur l'entrée standard à chaque appel, dans l'ordre.
        /// </summary>
        public IReadOnlyList<string> Entrees
        {
            get { return entrees; }
        }

        /// <summary>
        /// Initialise une doublure qui traduit chaque zone par « FR » suivi de son texte.
        /// </summary>
        public FauxLanceurDeClaude()
            : this(Echo)
        {
        }

        /// <summary>
        /// Initialise une doublure qui rend la sortie calculée par la fonction donnée.
        /// </summary>
        /// <param name="reponse">Calcule la sortie à partir de l'entrée reçue.</param>
        public FauxLanceurDeClaude(Func<string, SortieDeClaude> reponse)
        {
            this.arguments = new List<IReadOnlyList<string>>();
            this.entrees = new List<string>();
            this.reponse = reponse;
        }

        /// <inheritdoc />
        public Task<SortieDeClaude> ExecuterAsync(
            IReadOnlyList<string> arguments, string entree, CancellationToken jetonAnnulation = default)
        {
            jetonAnnulation.ThrowIfCancellationRequested();

            this.arguments.Add(arguments);
            entrees.Add(entree);

            return Task.FromResult(reponse(entree));
        }

        /// <summary>
        /// Emballe une réponse structurée comme le fait <c>claude -p --output-format json</c>.
        /// </summary>
        /// <param name="reponse">Le contenu de <c>structured_output</c>.</param>
        /// <returns>Une sortie réussie.</returns>
        public static SortieDeClaude Reussite(JsonNode reponse)
        {
            JsonObject enveloppe = new JsonObject
            {
                ["type"] = "result",
                ["subtype"] = "success",
                ["is_error"] = false,
                ["result"] = string.Empty,
                ["structured_output"] = reponse
            };

            return new SortieDeClaude(0, enveloppe.ToJsonString(), string.Empty);
        }

        /// <summary>
        /// Construit l'enveloppe d'un échec, telle que <c>claude</c> la rend quand la
        /// session a expiré.
        /// </summary>
        /// <param name="message">Le message d'erreur.</param>
        /// <returns>Une sortie en échec, de code 1.</returns>
        public static SortieDeClaude Echec(string message)
        {
            JsonObject enveloppe = new JsonObject
            {
                ["type"] = "result",
                ["subtype"] = "success",
                ["is_error"] = true,
                ["result"] = message
            };

            return new SortieDeClaude(1, enveloppe.ToJsonString(), string.Empty);
        }

        private static SortieDeClaude Echo(string entree)
        {
            JsonArray traductions = new JsonArray();

            using JsonDocument document = JsonDocument.Parse(entree);

            foreach (JsonElement zone in document.RootElement.GetProperty("zones").EnumerateArray())
            {
                traductions.Add(new JsonObject
                {
                    ["id"] = zone.GetProperty("id").GetInt32(),
                    ["texte"] = "FR " + zone.GetProperty("texte").GetString()
                });
            }

            return Reussite(new JsonObject { ["traductions"] = traductions });
        }
    }
}
