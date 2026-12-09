using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CustomerVoice.Installer.Logique
{
    public sealed class ContactDemo
    {
        public string Prenom; public string Nom; public string Email; public string Telephone; public string Description;
    }

    public sealed class QuestionDemo
    {
        public string Cle; public int Page; public int Ordre; public int Type; public int Indicateur; public bool Obligatoire;
        public string Fr; public string Ar; public string En; public string Condition;
        public List<string[]> Options = new List<string[]>(); // valeur, fr, ar, en
    }

    public sealed class RegleDemo { public string Nom; public string Conditions; public int Action; public string Titre; }

    public sealed class ReponseDemo
    {
        public int Contact; public DateTime Le; public int Canal; public int Note; public int Nps; public List<string> Motifs = new List<string>(); public string Commentaire; public bool IgnorerRegles;

        /// <summary>inet_donnees : format SurveyJS {cle: valeur}.</summary>
        public string Donnees()
        {
            var d = new Dictionary<string, object> { { "sat", Note }, { "nps", Nps } };
            if (Motifs.Count > 0) d["motifs"] = Motifs.Cast<object>().ToList();
            if (!string.IsNullOrEmpty(Commentaire)) d["commentaire"] = Commentaire;
            return Json.Ecrire(d);
        }
    }

    public sealed class JeuDemo
    {
        public string NomEnquete; public List<QuestionDemo> Questions; public List<RegleDemo> Regles; public List<ContactDemo> Contacts; public List<ReponseDemo> Reponses;
    }

    /// <summary>
    /// Jeu de démonstration, entièrement marqué : enquête de code DEMO, contacts dont la description commence par le marqueur exact.
    /// La suppression ne touche qu'aux enregistrements ainsi marqués.
    /// </summary>
    public static class Demo
    {
        public const string CodeEnquete = "DEMO";
        public const string Marqueur = "[ENQUETES-DEMO]";
        public const int NombreContacts = 40, NombreReponses = 300, ReponsesAvecRegles = 30;

        public static bool EstContactDemo(string description) { return description != null && description.StartsWith(Marqueur, StringComparison.Ordinal); }

        static readonly string[] Prenoms = { "Amira", "Mohamed", "Yasmine", "Karim", "Sarra", "Mehdi", "Ines", "Hamza", "Nour", "Aymen", "Salma", "Walid", "Rim", "Bilel", "Emna", "Skander", "Hiba", "Oussema", "Mariem", "Firas" };
        static readonly string[] Noms = { "Ben Salah", "Trabelsi", "Gharbi", "Jaziri", "Mansouri", "Bouazizi", "Hammami", "Chaabane", "Ayari", "Mejri", "Dridi", "Khelifi", "Sassi", "Ferchichi", "Jlassi", "Zouari", "Belhadj", "Riahi", "Kefi", "Hajji" };

        static readonly string[] Positifs = { "Technicien ponctuel et très professionnel.", "Problème réglé dès la première visite, merci.", "Très bon accueil au téléphone.", "التقني كان محترفا وفي الموعد.", "خدمة ممتازة، شكرا جزيلا." };
        static readonly string[] Neutres = { "Correct, mais un peu d'attente.", "Intervention correcte.", "الخدمة مقبولة لكن الانتظار طويل." };
        static readonly string[] Negatifs = { "Trois jours d'attente pour une fuite, inacceptable.", "Personne ne m'a rappelé.", "Le problème est revenu le lendemain.", "تأخر كبير في التدخل ولا أحد اتصل بي.", "الفاتورة أغلى مما قيل لي." };

        static string Sans(string s)
        {
            var n = s.Normalize(System.Text.NormalizationForm.FormD);
            return new string(n.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetter(c)).ToArray()).ToLowerInvariant();
        }

        public static JeuDemo Generer(DateTime aujourdhuiUtc, int graine = 2026)
        {
            var rnd = new Random(graine);
            var contacts = new List<ContactDemo>();
            for (int i = 0; i < NombreContacts; i++)
            {
                var p = Prenoms[i % Prenoms.Length]; var n = Noms[(i * 7 + i / Prenoms.Length) % Noms.Length];
                contacts.Add(new ContactDemo { Prenom = p, Nom = n, Email = Sans(p) + "." + Sans(n) + "@exemple.invalid", Telephone = "+216 2" + (1000000 + i * 7919 % 9000000).ToString(CultureInfo.InvariantCulture),
                    Description = Marqueur + " Contact de démonstration" });
            }

            var q = new List<QuestionDemo>
            {
                new QuestionDemo { Cle = "sat", Page = 1, Ordre = 1, Type = 3, Indicateur = 3, Obligatoire = true, Fr = "Êtes-vous satisfait de notre intervention, {contact.prenom} ?", Ar = "هل أنت راض عن تدخلنا يا {contact.prenom}؟", En = "Are you satisfied with our visit, {contact.prenom}?" },
                new QuestionDemo { Cle = "nps", Page = 1, Ordre = 2, Type = 4, Indicateur = 2, Obligatoire = true, Fr = "Recommanderiez-vous nos services à un proche ?", Ar = "هل توصي بخدماتنا لأحد معارفك؟", En = "Would you recommend us to a friend?" },
                new QuestionDemo { Cle = "motifs", Page = 2, Ordre = 1, Type = 2, Indicateur = 1, Obligatoire = false, Fr = "Qu'est-ce qui n'a pas été ?", Ar = "ما الذي لم يكن جيدا؟", En = "What went wrong?",
                    Condition = "{\"champ\":\"q:sat\",\"op\":\"inferieurOuEgal\",\"valeur\":\"2\"}",
                    Options = { new[] { "delai", "Délai d'intervention", "مدة التدخل", "Response time" }, new[] { "accueil", "Accueil", "الاستقبال", "Welcome" },
                                new[] { "prix", "Prix", "السعر", "Price" }, new[] { "qualite", "Qualité du travail", "جودة العمل", "Quality of work" } } },
                new QuestionDemo { Cle = "commentaire", Page = 2, Ordre = 2, Type = 7, Indicateur = 1, Obligatoire = false, Fr = "Un commentaire ?", Ar = "هل لديك تعليق؟", En = "Any comment?" },
            };
            var regles = new List<RegleDemo>
            {
                new RegleDemo { Nom = "Client insatisfait (démo)", Conditions = "{\"logique\":\"et\",\"conditions\":[{\"champ\":\"q:sat\",\"op\":\"inferieurOuEgal\",\"valeur\":\"2\"}]}", Action = 4, Titre = "Client insatisfait — {contact}" },
                new RegleDemo { Nom = "Détracteur à rappeler (démo)", Conditions = "{\"logique\":\"et\",\"conditions\":[{\"champ\":\"score:nps\",\"op\":\"inferieurOuEgal\",\"valeur\":\"6\"}]}", Action = 2, Titre = "Rappeler {contact}" },
                new RegleDemo { Nom = "Délai signalé (démo)", Conditions = "{\"logique\":\"et\",\"conditions\":[{\"champ\":\"q:motifs\",\"op\":\"contient\",\"valeur\":\"delai\"}]}", Action = 1, Titre = "Délai signalé — {contact}" },
            };

            var reponses = new List<ReponseDemo>();
            var debut = new DateTime(aujourdhuiUtc.Year, aujourdhuiUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
            for (int m = 0; m < 12; m++)
            {
                // NPS du mois visé : de +18 à +32 sur l'année (amélioration visible).
                var cible = 18 + 14.0 * m / 11;
                var promoteurs = (int)Math.Round(25 * (0.45 + cible / 200));
                var detracteurs = (int)Math.Round(25 * (0.45 - cible / 200));
                for (int k = 0; k < 25; k++)
                {
                    var moisDebut = debut.AddMonths(m);
                    var jours = (m == 11 ? Math.Max(1, (aujourdhuiUtc - moisDebut).Days) : DateTime.DaysInMonth(moisDebut.Year, moisDebut.Month));
                    var le = moisDebut.AddDays(rnd.Next(jours)).AddHours(8 + rnd.Next(10)).AddMinutes(rnd.Next(60));
                    if (le > aujourdhuiUtc) le = aujourdhuiUtc.AddMinutes(-rnd.Next(600));
                    var r = new ReponseDemo { Contact = rnd.Next(NombreContacts), Le = le, Canal = reponses.Count % 3 == 2 ? 2 : 1 };
                    if (k < promoteurs) { r.Nps = 9 + rnd.Next(2); r.Note = 4 + rnd.Next(2); r.Commentaire = rnd.Next(2) == 0 ? Positifs[rnd.Next(Positifs.Length)] : null; }
                    else if (k < promoteurs + detracteurs)
                    {
                        r.Nps = rnd.Next(7); r.Note = 1 + rnd.Next(2);
                        r.Motifs.Add(rnd.Next(2) == 0 ? "delai" : new[] { "accueil", "prix", "qualite" }[rnd.Next(3)]);
                        if (rnd.Next(3) == 0 && !r.Motifs.Contains("delai")) r.Motifs.Add("delai");
                        r.Commentaire = Negatifs[rnd.Next(Negatifs.Length)];
                    }
                    else { r.Nps = 7 + rnd.Next(2); r.Note = 3 + rnd.Next(2); r.Commentaire = rnd.Next(3) == 0 ? Neutres[rnd.Next(Neutres.Length)] : null; }
                    reponses.Add(r);
                }
            }
            reponses = reponses.OrderBy(x => x.Le).ToList();
            for (int i = 0; i < reponses.Count; i++) reponses[i].IgnorerRegles = i < reponses.Count - ReponsesAvecRegles;
            return new JeuDemo { NomEnquete = "Satisfaction après intervention (démo)", Questions = q, Regles = regles, Contacts = contacts, Reponses = reponses };
        }
    }
}
