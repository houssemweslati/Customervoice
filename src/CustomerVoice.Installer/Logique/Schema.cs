using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CustomerVoice.Installer.Logique
{
    public enum TypeColonne { Texte, Multiligne, Entier, Decimal, OuiNon, DateHeure, Choix, Recherche }

    public sealed class OptionDef
    {
        public OptionDef(int valeur, string libelle) { Valeur = valeur; Libelle = libelle; }
        public int Valeur { get; }
        public string Libelle { get; }
    }

    public sealed class ColonneDef
    {
        public ColonneDef(string table, string nom, TypeColonne type, int? longueur, string cible, string libelle, IReadOnlyList<OptionDef> options)
        { Table = table; Nom = nom; Type = type; Longueur = longueur; Cible = cible; Libelle = libelle; Options = options ?? new OptionDef[0]; }
        public string Table { get; }
        public string Nom { get; }
        public TypeColonne Type { get; }
        public int? Longueur { get; }
        /// <summary>Table visée par une recherche.</summary>
        public string Cible { get; }
        public string Libelle { get; }
        public IReadOnlyList<OptionDef> Options { get; }
        public string NomSchema { get { return Schema.NomSchema(Nom); } }
    }

    public sealed class CleDef
    {
        public CleDef(string table, string nom, IReadOnlyList<string> colonnes) { Table = table; Nom = nom; Colonnes = colonnes; }
        public string Table { get; }
        public string Nom { get; }
        public IReadOnlyList<string> Colonnes { get; }
    }

    public sealed class TableDef
    {
        public TableDef(string nom, string libelle, string libellePluriel, bool activites, bool standard, string description, IReadOnlyList<ColonneDef> colonnes, IReadOnlyList<CleDef> cles)
        { Nom = nom; Libelle = libelle; LibellePluriel = libellePluriel; Activites = activites; Standard = standard; Description = description; Colonnes = colonnes; Cles = cles; }
        public string Nom { get; }
        public string Libelle { get; }
        public string LibellePluriel { get; }
        public bool Activites { get; }
        /// <summary>Table standard (contact) : on n'y ajoute que des colonnes.</summary>
        public bool Standard { get; }
        public string Description { get; }
        public IReadOnlyList<ColonneDef> Colonnes { get; }
        public IReadOnlyList<CleDef> Cles { get; }
        public string NomSchema { get { return Schema.NomSchema(Nom); } }
    }

    /// <summary>Le schéma attendu : schema.txt (reflet de docs/schema.md), embarqué dans l'assembly.</summary>
    public sealed class Schema
    {
        public const string Prefixe = "inet_";
        public const string Editeur = "inet";
        public const string EditeurLibelle = "INET";
        public const int PrefixeOptions = 52710;
        public const string Solution = "EnquetesCRM";
        public const string SolutionLibelle = "Enquêtes CRM";
        public const string Version = "2.0.0.0";

        public IReadOnlyList<TableDef> Tables { get; }
        Schema(IReadOnlyList<TableDef> t) { Tables = t; }

        public TableDef Table(string nom) { return Tables.First(t => t.Nom == nom); }

        /// <summary>inet_enquetesuivi → inet_Enquetesuivi. La casse du nom de schéma n'a pas d'effet fonctionnel.</summary>
        public static string NomSchema(string nom)
        {
            return nom.StartsWith(Prefixe, StringComparison.Ordinal) && nom.Length > Prefixe.Length
                ? Prefixe + char.ToUpperInvariant(nom[Prefixe.Length]) + nom.Substring(Prefixe.Length + 1) : nom;
        }

        static readonly Dictionary<string, TypeColonne> Types = new Dictionary<string, TypeColonne>
        {
            { "T", TypeColonne.Texte }, { "M", TypeColonne.Multiligne }, { "I", TypeColonne.Entier }, { "D", TypeColonne.Decimal },
            { "B", TypeColonne.OuiNon }, { "DT", TypeColonne.DateHeure }, { "C", TypeColonne.Choix }, { "L", TypeColonne.Recherche },
        };

        public static Schema Charger()
        {
            using (var s = typeof(Schema).GetTypeInfo().Assembly.GetManifestResourceStream("CustomerVoice.Installer.Logique.schema.txt"))
            {
                if (s == null) throw new InvalidOperationException("schema.txt absent de l'assembly");
                using (var r = new StreamReader(s)) return Lire(r.ReadToEnd());
            }
        }

        public static Schema Lire(string texte)
        {
            var tables = new List<TableDef>();
            string nom = null, lib = "", plur = "", desc = "";
            bool act = false, std = false;
            var cols = new List<ColonneDef>();
            Action fermer = () =>
            {
                if (nom == null) return;
                if (!std) cols.Insert(0, new ColonneDef(nom, "inet_name", TypeColonne.Texte, 200, null, "Nom", null));
                var cles = new List<CleDef>();
                if (nom == "inet_invitation") cles.Add(new CleDef(nom, "inet_cle_jeton", new[] { "inet_jetonhash" }));
                if (nom == "inet_regleexecution") cles.Add(new CleDef(nom, "inet_cle_regle_reponse", new[] { "inet_regle", "inet_reponse" }));
                tables.Add(new TableDef(nom, lib, plur, act, std, desc, cols.ToList(), cles));
                cols.Clear();
            };
            foreach (var brut in texte.Split('\n'))
            {
                var l = brut.TrimEnd('\r');
                if (l.Length == 0 || l[0] == '#') continue;
                var p = l.Split('|');
                if (l[0] == '@')
                {
                    fermer();
                    nom = p[0].Substring(1); lib = p[1]; plur = p[2]; std = p[3] == "-"; act = p[3] == "1"; desc = p[4];
                    continue;
                }
                var type = Types[p[1]];
                int? longueur = type == TypeColonne.Texte || type == TypeColonne.Multiligne ? (int?)int.Parse(p[2], CultureInfo.InvariantCulture) : null;
                var cible = type == TypeColonne.Recherche ? p[2] : null;
                var options = p.Length > 4 && p[4].Length > 0
                    ? p[4].Split(',').Select(o => { var x = o.Split(new[] { ':' }, 2); return new OptionDef(int.Parse(x[0], CultureInfo.InvariantCulture), x[1]); }).ToList()
                    : new List<OptionDef>();
                cols.Add(new ColonneDef(nom, p[0], type, longueur, cible, p[3], options));
            }
            fermer();
            return new Schema(tables);
        }
    }

    // ---------- Existant et comparaison ----------

    public sealed class ColonneExistante
    {
        public ColonneExistante(TypeColonne type, int? longueur, string libelle, IReadOnlyList<int> options) { Type = type; Longueur = longueur; Libelle = libelle; Options = options ?? new int[0]; }
        public TypeColonne Type { get; }
        public int? Longueur { get; }
        public string Libelle { get; }
        public IReadOnlyList<int> Options { get; }
    }

    public sealed class TableExistante
    {
        public TableExistante(bool activites, IDictionary<string, ColonneExistante> colonnes, ICollection<string> cles, bool audit)
        { Activites = activites; Colonnes = colonnes; Cles = cles; Audit = audit; }
        public bool Activites { get; }
        public IDictionary<string, ColonneExistante> Colonnes { get; }
        public ICollection<string> Cles { get; }
        public bool Audit { get; }
    }

    /// <summary>Tables du schéma déjà présentes dans le CRM (une table absente n'est pas listée).</summary>
    public sealed class EtatSchema
    {
        public EtatSchema(IDictionary<string, TableExistante> tables) { Tables = tables; }
        public IDictionary<string, TableExistante> Tables { get; }
    }

    public enum ActionPlan { Creer, MettreAJour, AJour, Conflit, Supprimer }

    public enum Categorie { Solution, Table, Colonne, Cle, Publication, Assembly, Etape, Obsolete, Role, WebResource, Application, Formulaire, Audit, Reference, Configuration, CompteService, Verification, Demo, Editeur }

    /// <summary>Élément du plan d'installation ; Definition porte l'objet à créer ou à mettre à jour.</summary>
    public sealed class ElementPlan
    {
        public ElementPlan(Categorie categorie, string cible, ActionPlan action, string detail, object definition = null)
        { Categorie = categorie; Cible = cible; Action = action; Detail = detail ?? ""; Definition = definition; }
        public Categorie Categorie { get; }
        public string Cible { get; }
        public ActionPlan Action { get; }
        public string Detail { get; }
        public object Definition { get; }
        public override string ToString() { return Categorie + " " + Cible + " : " + Action + (Detail.Length > 0 ? " (" + Detail + ")" : ""); }
    }

    public static class ComparaisonSchema
    {
        /// <summary>
        /// Tables, puis colonnes simples, puis recherches, puis clés. Jamais de suppression ni de rétrécissement ;
        /// un type différent est un conflit, laissé tel quel.
        /// </summary>
        public static IReadOnlyList<ElementPlan> Calculer(Schema s, EtatSchema e)
        {
            var tables = new List<ElementPlan>(); var simples = new List<ElementPlan>(); var recherches = new List<ElementPlan>(); var cles = new List<ElementPlan>();
            foreach (var t in s.Tables)
            {
                TableExistante et;
                e.Tables.TryGetValue(t.Nom, out et);
                if (!t.Standard)
                {
                    if (et == null) tables.Add(new ElementPlan(Categorie.Table, t.Nom, ActionPlan.Creer, "nouvelle table", t));
                    else if (t.Activites && !et.Activites) tables.Add(new ElementPlan(Categorie.Table, t.Nom, ActionPlan.MettreAJour, "activer les activités", t));
                    else tables.Add(new ElementPlan(Categorie.Table, t.Nom, ActionPlan.AJour, "", t));
                }
                foreach (var c in t.Colonnes)
                {
                    if (c.Nom == "inet_name" && !t.Standard && et == null) continue; // créée avec la table
                    var liste = c.Type == TypeColonne.Recherche ? recherches : simples;
                    var cible = t.Nom + "." + c.Nom;
                    ColonneExistante ec = null;
                    if (et == null || !et.Colonnes.TryGetValue(c.Nom, out ec)) { liste.Add(new ElementPlan(Categorie.Colonne, cible, ActionPlan.Creer, "nouvelle colonne", c)); continue; }
                    if (ec.Type != c.Type)
                    {
                        liste.Add(new ElementPlan(Categorie.Colonne, cible, ActionPlan.Conflit, "type existant " + ec.Type + ", attendu " + c.Type + " — laissé tel quel", c));
                        continue;
                    }
                    var raisons = new List<string>();
                    if (c.Longueur.HasValue && ec.Longueur.HasValue && ec.Longueur.Value < c.Longueur.Value) raisons.Add("longueur " + ec.Longueur + " → " + c.Longueur);
                    if (c.Nom != "inet_name" && !string.Equals(ec.Libelle, c.Libelle, StringComparison.Ordinal)) raisons.Add("libellé");
                    var manquantes = c.Options.Select(o => o.Valeur).Except(ec.Options).ToList();
                    if (manquantes.Count > 0) raisons.Add("options " + string.Join(", ", manquantes));
                    liste.Add(new ElementPlan(Categorie.Colonne, cible, raisons.Count > 0 ? ActionPlan.MettreAJour : ActionPlan.AJour, string.Join(" ; ", raisons), c));
                }
                foreach (var k in t.Cles)
                    cles.Add(new ElementPlan(Categorie.Cle, t.Nom + "." + k.Nom, et != null && et.Cles.Contains(k.Nom) ? ActionPlan.AJour : ActionPlan.Creer, string.Join(", ", k.Colonnes), k));
            }
            return tables.Concat(simples).Concat(recherches).Concat(cles).ToList();
        }

        /// <summary>Tables sans audit activé (audit demandé sur toutes les tables inet_).</summary>
        public static IReadOnlyList<ElementPlan> Audit(Schema s, EtatSchema e, bool auditOrganisation)
        {
            var r = new List<ElementPlan>();
            r.Add(new ElementPlan(Categorie.Audit, "organisation", auditOrganisation ? ActionPlan.AJour : ActionPlan.MettreAJour, auditOrganisation ? "" : "activer l'audit de l'organisation"));
            foreach (var t in s.Tables.Where(x => !x.Standard))
            {
                TableExistante et;
                var actif = e.Tables.TryGetValue(t.Nom, out et) && et.Audit;
                r.Add(new ElementPlan(Categorie.Audit, t.Nom, actif ? ActionPlan.AJour : ActionPlan.MettreAJour, actif ? "" : "activer l'audit", t));
            }
            return r;
        }
    }
}
