using System.Text.Json;

namespace Enquetes.Service.Portail;

/// <summary>
/// Réponse reçue mais pas encore écrite dans le CRM. Jeton renseigné seulement si le CRM était injoignable avant même
/// la vérification du lien (il est alors vérifié au rejeu). Les fichiers restent en base64 dans les données.
/// </summary>
public sealed record ElementFile(string Cle, string? Jeton, Guid? InvitationId, Guid? VersionId, Guid? ContactId, int Canal,
    string Donnees, DateTime RecuLe, string? NomEnquete = null);

/// <summary>
/// File d'attente locale : un fichier JSON par réponse, dans un répertoire (pas de base locale).
/// La clé est l'identifiant de l'invitation : une même invitation ne peut être en file qu'une fois.
/// Le répertoire contient des données personnelles : le protéger (droits NTFS / chmod 700) et le sauvegarder.
/// </summary>
public sealed class FileAttente
{
    readonly string _dossier;
    readonly object _verrou = new();

    public FileAttente(string dossier)
    {
        _dossier = dossier;
        Directory.CreateDirectory(_dossier);
    }

    string Chemin(string cle) => Path.Combine(_dossier, string.Concat(cle.Where(char.IsAsciiLetterOrDigit)) + ".json");

    public void Deposer(ElementFile e)
    {
        lock (_verrou)
        {
            var tmp = Chemin(e.Cle) + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(e));
            File.Move(tmp, Chemin(e.Cle), overwrite: true);
        }
    }

    public IReadOnlyList<ElementFile> Lister()
    {
        lock (_verrou)
        {
            var r = new List<ElementFile>();
            foreach (var f in Directory.GetFiles(_dossier, "*.json").OrderBy(File.GetCreationTimeUtc))
            {
                try { r.Add(JsonSerializer.Deserialize<ElementFile>(File.ReadAllText(f))!); }
                catch (Exception) { File.Move(f, f + ".illisible", overwrite: true); }
            }
            return r;
        }
    }

    public void Retirer(string cle) { lock (_verrou) File.Delete(Chemin(cle)); }

    public int Nombre { get { lock (_verrou) return Directory.GetFiles(_dossier, "*.json").Length; } }
}
