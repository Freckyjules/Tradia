namespace Tradia.Infrastructure.Storage
{
    /// <summary>
    /// Réglages du stockage des images, lus dans la section « Storage » de la configuration.
    /// </summary>
    public class StorageOptions
    {
        /// <summary>
        /// Nom de la section de configuration.
        /// </summary>
        public const string SectionName = "Storage";

        /// <summary>
        /// Dossier racine des images. Un chemin relatif part du dossier de lancement de l'API.
        /// </summary>
        public string RootPath { get; set; }

        /// <summary>
        /// Initialise des réglages sans dossier : la configuration doit le fournir.
        /// </summary>
        public StorageOptions()
        {
            RootPath = string.Empty;
        }
    }
}
