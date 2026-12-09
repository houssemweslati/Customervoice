using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>
    /// Réponse reçue mais pas encore écrite dans le CRM. Jeton renseigné seulement si le CRM était injoignable avant même
    /// la vérification du lien (il est alors vérifié au rejeu). Les fichiers restent en base64 dans les données.
    /// </summary>
    public sealed class ElementFile
    {
        public string Cle; public string Jeton; public Guid? InvitationId; public Guid? VersionId; public Guid? ContactId; public int Canal;
        public string Donnees; public DateTime RecuLe; public string NomEnquete;

        public ElementFile Copie() { return (ElementFile)MemberwiseClone(); }

        public string VersJson()
        {
            return Json.Ecrire(new Dictionary<string, object>
            {
                { "cle", Cle }, { "jeton", Jeton }, { "invitation", InvitationId }, { "version", VersionId }, { "contact", ContactId }, { "canal", Canal },
                { "donnees", Donnees }, { "recuLe", RecuLe }, { "enquete", NomEnquete },
            });
        }

        public static ElementFile DepuisJson(string json)
        {
            var o = Json.Objet(json);
            return new ElementFile
            {
                Cle = o.S("cle"), Jeton = o.S("jeton"), InvitationId = o.G("invitation"), VersionId = o.G("version"), ContactId = o.G("contact"), Canal = o.I("canal") ?? 1,
                Donnees = o.S("donnees"), RecuLe = DateTime.Parse(o.S("recuLe"), null, System.Globalization.DateTimeStyles.AdjustToUniversal), NomEnquete = o.S("enquete"),
            };
        }
    }

    /// <summary>
    /// File d'attente locale : un fichier JSON par réponse, dans un répertoire (pas de base locale). La clé est l'identifiant
    /// de l'invitation : une même invitation n'est en file qu'une fois. Répertoire à protéger : il contient des données personnelles.
    /// </summary>
    public sealed class FileAttente
    {
        readonly string _dossier;
        readonly object _verrou = new object();

        public FileAttente(string dossier) { _dossier = dossier; Directory.CreateDirectory(dossier); }

        string Chemin(string cle) { return Path.Combine(_dossier, new string((cle ?? "").Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray()) + ".json"); }

        public void Deposer(ElementFile e)
        {
            lock (_verrou)
            {
                var tmp = Chemin(e.Cle) + ".tmp";
                File.WriteAllText(tmp, e.VersJson(), new UTF8Encoding(false));
                if (File.Exists(Chemin(e.Cle))) File.Delete(Chemin(e.Cle));
                File.Move(tmp, Chemin(e.Cle));
            }
        }

        public IList<ElementFile> Lister()
        {
            lock (_verrou)
            {
                var r = new List<ElementFile>();
                foreach (var f in Directory.GetFiles(_dossier, "*.json").OrderBy(File.GetCreationTimeUtc))
                {
                    try { r.Add(ElementFile.DepuisJson(File.ReadAllText(f, Encoding.UTF8))); }
                    catch (Exception) { var x = f + ".illisible"; if (File.Exists(x)) File.Delete(x); File.Move(f, x); }
                }
                return r;
            }
        }

        public void Retirer(string cle) { lock (_verrou) File.Delete(Chemin(cle)); }

        public int Nombre { get { lock (_verrou) return Directory.GetFiles(_dossier, "*.json").Length; } }
    }

    /// <summary>Variables CRM dans la définition SurveyJS : texte tel quel, encodé en HTML dans les propriétés HTML.</summary>
    public static class VariablesSurvey
    {
        static readonly HashSet<string> Expressions = new HashSet<string> { "visibleIf", "expression", "enableIf", "requiredIf" };

        public static string Appliquer(string definition, IReadOnlyDictionary<string, string> valeurs)
        {
            return Json.Ecrire(Marcher(Json.Lire(definition), false, valeurs));
        }

        static object Marcher(object n, bool html, IReadOnlyDictionary<string, string> v)
        {
            var s = n as string;
            if (s != null) return html ? Domain.Variables.VariableTemplate.ApplyToHtml(s, v) : Domain.Variables.VariableTemplate.ApplyToText(s, v);
            var a = n as List<object>;
            if (a != null) return a.Select(x => Marcher(x, html, v)).ToList();
            var o = n as Dictionary<string, object>;
            if (o != null)
            {
                var r = new Dictionary<string, object>();
                foreach (var kv in o) r[kv.Key] = Expressions.Contains(kv.Key) ? kv.Value : Marcher(kv.Value, html || kv.Key.IndexOf("html", StringComparison.OrdinalIgnoreCase) >= 0, v);
                return r;
            }
            return n;
        }
    }

    /// <summary>Limitation de débit par adresse IP, fenêtre fixe d'une minute (en mémoire, par serveur).</summary>
    public sealed class LimiteDebit
    {
        readonly int _parMinute;
        readonly Func<DateTime> _maintenant;
        readonly Dictionary<string, KeyValuePair<DateTime, int>> _compteurs = new Dictionary<string, KeyValuePair<DateTime, int>>();
        readonly object _verrou = new object();

        public LimiteDebit(int parMinute, Func<DateTime> maintenant = null) { _parMinute = parMinute; _maintenant = maintenant ?? (() => DateTime.UtcNow); }

        public bool Autoriser(string ip)
        {
            var now = _maintenant();
            var fenetre = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
            lock (_verrou)
            {
                if (_compteurs.Count > 10000) _compteurs.Clear();
                KeyValuePair<DateTime, int> c;
                if (!_compteurs.TryGetValue(ip ?? "?", out c) || c.Key != fenetre) c = new KeyValuePair<DateTime, int>(fenetre, 0);
                if (c.Value >= _parMinute) return false;
                _compteurs[ip ?? "?"] = new KeyValuePair<DateTime, int>(fenetre, c.Value + 1);
                return true;
            }
        }
    }
}
