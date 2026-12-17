// Assistant d'installation : 5 étapes, appels JSON à /installation/* avec le jeton anti-falsification.
(function () {
    'use strict';
    var base = document.querySelector('link[rel=stylesheet]').getAttribute('href').replace(/Content\/installateur\.css.*$/, '');
    var atteinte = 0;
    var jeton = document.querySelector('input[name=__RequestVerificationToken]').value;
    var $ = function (s) { return document.querySelector(s); };
    var etape = 0, infos = null, occupe = false, lu = 0, suivi = null, certificatEnAttente = null;

    function statut(t) { $('#statut').textContent = t || ''; $('#cvProgress').classList.toggle('active', !!t || occupe); }

    function appel(methode, chemin, corps, brut) {
        var o = { method: methode, credentials: 'same-origin', headers: { 'RequestVerificationToken': jeton } };
        if (corps instanceof FormData) o.body = corps;
        else if (corps) { o.headers['Content-Type'] = 'application/json'; o.body = JSON.stringify(corps); }
        return fetch(base + 'installation/' + chemin, o).then(function (r) {
            if (brut) return r;
            return r.json().catch(function () { return { erreur: 'Réponse inattendue du serveur (' + r.status + ').' }; }).then(function (j) {
                if (!r.ok || j.erreur) throw new Error(j.erreur || ('Erreur ' + r.status));
                return j;
            });
        });
    }

    function occuper(texte, promesse) {
        occupe = true; statut(texte); boutons();
        return promesse.then(function (x) { occupe = false; statut(''); boutons(); return x; },
            function (e) { occupe = false; statut(''); boutons(); throw e; });
    }

    function formulaire(f) {
        var o = {};
        Array.prototype.forEach.call(f.elements, function (el) {
            if (!el.name) return;
            o[el.name] = el.type === 'checkbox' ? el.checked : el.value;
        });
        return o;
    }

    function afficher(i) {
        etape = i;
        document.querySelectorAll('section.etape').forEach(function (s) { s.hidden = +s.dataset.etape !== i; });
        atteinte = Math.max(atteinte, i);
        document.querySelectorAll('#etapes .app-nav-link').forEach(function (b) {
            var n = +b.dataset.etape;
            b.classList.toggle('active', n === i); b.classList.toggle('faite', n < atteinte && n !== i);
            b.setAttribute('aria-current', n === i ? 'step' : 'false');
        });
        window.scrollTo(0, 0);
        boutons();
    }

    function boutons() {
        $('#retour').disabled = occupe || etape === 0 || etape >= 3;
        $('#suivant').disabled = occupe || etape >= 3;
        $('#suivant').textContent = etape === 2 ? 'Installer' : 'Suivant ›';
        // Barre latérale : retour possible vers une étape déjà vue (pas pendant ni après l'installation).
        document.querySelectorAll('#etapes .app-nav-link').forEach(function (b) {
            var n = +b.dataset.etape;
            b.disabled = n !== etape && (occupe || (etape >= 3 ? n !== 4 || atteinte < 4 : n > Math.min(atteinte, 2) || n >= 3));
        });
        $('#cvProgress').classList.toggle('active', occupe);
    }

    // ---------- 1. Connexion ----------

    function modes() {
        var m = $('#mode').value;
        document.querySelectorAll('[data-modes]').forEach(function (d) { d.hidden = d.dataset.modes.split(' ').indexOf(m) < 0; });
    }
    $('#mode').addEventListener('change', modes);
    modes();

    // ---------- Connexions enregistrées (navigateur : adresse, type, domaine, compte ; jamais de mot de passe ni de secret) ----------

    var CLE_CONNEXIONS = 'cv.installateur.connexions';
    var CHAMPS_CONNEXION = ['Url', 'Mode', 'Domaine', 'Utilisateur', 'ClientId', 'Empreinte'];

    function lireConnexions() {
        try { var l = JSON.parse(localStorage.getItem(CLE_CONNEXIONS) || '[]'); return Array.isArray(l) ? l : []; } catch (e) { return []; }
    }

    function ecrireConnexions(l) {
        try { localStorage.setItem(CLE_CONNEXIONS, JSON.stringify(l.slice(0, 10))); } catch (e) { /* stockage indisponible */ }
    }

    function cleConnexion(c) { return [c.Url, c.Mode, c.Utilisateur || '', c.ClientId || ''].join('|').toLowerCase(); }

    function memoriserConnexion(r, organisation) {
        var c = { organisation: organisation || '' };
        CHAMPS_CONNEXION.forEach(function (k) { c[k] = r[k] == null ? '' : String(r[k]); });
        var l = lireConnexions().filter(function (x) { return cleConnexion(x) !== cleConnexion(c); });
        l.unshift(c);
        ecrireConnexions(l);
        dessinerConnexions();
    }

    function dessinerConnexions() {
        var l = lireConnexions(), s = $('#connexions');
        $('#blocConnexions').hidden = !l.length;
        s.innerHTML = '';
        var vide = document.createElement('option'); vide.value = ''; vide.textContent = '— nouvelle connexion —'; s.appendChild(vide);
        var modesNoms = { '0': 'AD (pool IIS)', '1': 'AD', '2': 'OAuth', '3': 'ClientSecret', '4': 'Certificat' };
        l.forEach(function (c, i) {
            var o = document.createElement('option'); o.value = String(i);
            o.textContent = (c.organisation ? c.organisation + ' — ' : '') + c.Url + ' · ' + (modesNoms[c.Mode] || c.Mode) + (c.Utilisateur ? ' · ' + c.Utilisateur : '');
            s.appendChild(o);
        });
    }

    $('#connexions').addEventListener('change', function () {
        var c = lireConnexions()[+this.value];
        if (!c) return;
        var f = $('#formConnexion');
        CHAMPS_CONNEXION.forEach(function (k) { if (f.elements[k]) f.elements[k].value = c[k] || ''; });
        $('[name=MotDePasse]').value = ''; $('[name=SecretClient]').value = '';
        certificatEnAttente = null;
        modes();
        var mdp = c.Mode === '1' || c.Mode === '2' ? $('[name=MotDePasse]') : c.Mode === '3' ? $('[name=SecretClient]') : null;
        if (mdp) mdp.focus();
    });

    $('#oublierConnexion').addEventListener('click', function () {
        var i = $('#connexions').value;
        if (i === '') return;
        var l = lireConnexions(); l.splice(+i, 1); ecrireConnexions(l); dessinerConnexions();
    });

    dessinerConnexions();

    function connecter() {
        var r = formulaire($('#formConnexion'));
        r.Mode = +r.Mode;
        if (certificatEnAttente) r.CertificatApprouve = certificatEnAttente;
        verifs([]); $('#blocCertificat').hidden = true; infos = null;
        $('#orgNom').textContent = 'Non connecté'; $('#orgDetail').textContent = 'Étape 1 : connexion au CRM';
        return occuper('Connexion au CRM…', appel('POST', 'connexion', r)).then(function (j) {
            if (j.certificat) {
                $('#detailCertificat').textContent = 'Sujet : ' + j.certificat.sujet + '\nÉmetteur : ' + j.certificat.emetteur
                    + '\nValide du ' + j.certificat.debut + ' au ' + j.certificat.fin + '\nEmpreinte : ' + j.certificat.empreinte;
                $('#blocCertificat').hidden = false;
                $('#approuverCertificat').onclick = function () { certificatEnAttente = j.certificat.empreinte; connecter(); };
                return false;
            }
            infos = j;
            memoriserConnexion(r, j.organisation);
            verifs([
                ['ok', 'Connecté à « ' + j.organisation + ' » — version ' + j.version + (j.enLigne ? ' (online)' : ' (on-prem)')],
                ['info', 'Adresse : ' + j.url],
                ['info', 'Utilisateur : ' + j.utilisateur],
                [j.administrateur ? 'ok' : 'attention', j.administrateur ? 'Rôle Administrateur système' : 'Rôle Administrateur système non détecté : l\'installation risque d\'échouer.'],
                [j.versionSupportee ? 'ok' : 'attention', j.versionSupportee ? 'Version 9.x prise en charge' : 'Version non prise en charge (9.0 minimum).'],
                ['info', j.versionInstallee ? 'Solution EnquetesCRM : version ' + j.versionInstallee + ' (mise à jour)' : 'Solution EnquetesCRM : non installée'],
            ]);
            $('#orgNom').textContent = j.organisation;
            $('#orgDetail').textContent = j.version + (j.enLigne ? ' · online' : ' · on-prem') + (j.production ? ' · production' : '');
            $('#blocProduction').hidden = !j.production;
            $('[name=MotDePasse]').value = ''; $('[name=SecretClient]').value = '';
            return true;
        }).catch(function (e) { verifs([['erreur', e.message]]); return false; });
    }

    function verifs(lignes) {
        var d = $('#infosConnexion'); d.innerHTML = ''; d.classList.toggle('vide', !lignes.length);
        if (!lignes.length) { d.textContent = 'Connexion en cours…'; return; }
        lignes.forEach(function (l) {
            var v = document.createElement('div'); v.className = 'verif ' + l[0];
            var p = document.createElement('span'); p.className = 'pt'; v.appendChild(p);
            var t = document.createElement('span'); t.textContent = l[1]; v.appendChild(t);
            d.appendChild(v);
        });
    }
    $('#formConnexion').addEventListener('submit', function (ev) { ev.preventDefault(); if (!occupe) connecter(); });

    // ---------- 2. Options ----------

    function chargerOptions() {
        return occuper('Lecture des options…', appel('POST', 'options')).then(function (j) {
            var s = $('#files'); s.innerHTML = '';
            var o = document.createElement('option'); o.value = ''; o.textContent = '— utilisateur qui déclenche l\'envoi —'; s.appendChild(o);
            j.files.forEach(function (f) { var x = document.createElement('option'); x.value = f.id; x.textContent = f.nom; s.appendChild(x); });
            var e = $('#editeurs'); e.innerHTML = '';
            var parDefaut = document.createElement('option'); parDefaut.value = 'inet'; parDefaut.textContent = 'INET (inet) — créé par l\'installateur'; e.appendChild(parDefaut);
            (j.editeurs || []).forEach(function (p) {
                if (p.nom === 'inet') return;
                var x = document.createElement('option'); x.value = p.nom; x.textContent = (p.libelle || p.nom) + ' (' + p.prefixe + ')'; e.appendChild(x);
            });
            e.value = j.editeurActuel || 'inet';
            if (!e.value) e.value = 'inet';
            dessinerFormulaires(j.formulaires || []);
            $('#paquet').textContent = j.paquet;
        });
    }

    // Formulaires principaux, groupés par table ; cochés : ceux qui ont déjà l'onglet et le formulaire par défaut.
    function dessinerFormulaires(liste) {
        var zone = $('#formulaires'); zone.innerHTML = '';
        var noms = { contact: 'Contact', account: 'Compte', incident: 'Incident' };
        var majChoix = function () {
            $('#formulairesChoisis').value = Array.prototype.map.call(zone.querySelectorAll('input:checked'), function (c) { return c.value; }).join(',');
        };
        ['contact', 'account', 'incident'].forEach(function (t) {
            var forms = liste.filter(function (f) { return f.table === t; });
            var bloc = document.createElement('div'); bloc.className = 'groupe-formulaires';
            var titre = document.createElement('strong'); titre.textContent = noms[t]; bloc.appendChild(titre);
            if (!forms.length) { var v = document.createElement('span'); v.className = 'form-text'; v.textContent = ' — aucun formulaire principal actif'; bloc.appendChild(v); }
            forms.forEach(function (f) {
                var l = document.createElement('label'); l.className = 'form-check';
                var c = document.createElement('input'); c.type = 'checkbox'; c.className = 'form-check-input'; c.value = f.id; c.checked = f.aOnglet || f.parDefaut;
                c.addEventListener('change', majChoix);
                l.appendChild(c); l.appendChild(document.createTextNode(' ' + f.nom + (f.parDefaut ? ' (par défaut)' : '') + (f.aOnglet ? ' — onglet déjà présent' : '')));
                bloc.appendChild(l);
            });
            zone.appendChild(bloc);
        });
        majChoix();
    }

    // ---------- 3. Plan ----------

    function calculerPlan() {
        return occuper('Lecture de l\'existant…', appel('POST', 'plan', formulaire($('#formOptions')))).then(function (j) {
            var c = function (a) { return j.resume[a] || 0; };
            var libelles = { Creer: 'à créer', MettreAJour: 'à mettre à jour', Supprimer: 'ancien(s) composant(s) à retirer', AJour: 'déjà à jour', Conflit: 'conflit(s) laissé(s) tel(s) quel(s)' };
            var pa = $('#pastilles'); pa.innerHTML = '';
            Object.keys(libelles).forEach(function (k) {
                if (!c(k)) return;
                var b = document.createElement('span'); b.className = 'badge ' + k; b.textContent = c(k) + ' ' + libelles[k]; pa.appendChild(b);
            });
            var tb = $('#plan tbody'); tb.innerHTML = '';
            j.elements.forEach(function (e) {
                var tr = document.createElement('tr');
                var noms = { Creer: 'Créer', MettreAJour: 'Mettre à jour', Supprimer: 'Retirer', AJour: 'À jour', Conflit: 'Conflit' };
                [e.categorie, e.cible, e.action, e.detail || ''].forEach(function (v, i) {
                    var td = document.createElement('td');
                    if (i === 2) { var b = document.createElement('span'); b.className = 'badge ' + v; b.textContent = noms[v] || v; td.appendChild(b); td.dataset.action = v; }
                    else td.textContent = v;
                    tr.appendChild(td);
                });
                tb.appendChild(tr);
            });
            return true;
        });
    }

    // ---------- 4. Installation et suivi du journal ----------

    function suivre(fin) {
        lu = 0; $('#journal').textContent = ''; $('#progression').style.width = '0';
        occupe = true; boutons();
        var total = document.querySelectorAll('#plan td[data-action=Creer], #plan td[data-action=MettreAJour], #plan td[data-action=Supprimer]').length || 1, faits = 0;
        suivi = setInterval(function () {
            appel('GET', 'etat?depuis=' + lu).then(function (j) {
                j.lignes.forEach(function (l) {
                    var s = document.createElement('span'); s.className = 'l-' + l.niveau;
                    s.textContent = l.heure + ' ' + l.niveau.toUpperCase() + '  ' + l.texte + '\n';
                    $('#journal').appendChild(s);
                    if (/^(Création|Mise à jour)/.test(l.texte)) faits++;
                });
                lu += j.lignes.length;
                $('#journal').scrollTop = $('#journal').scrollHeight;
                $('#progression').style.width = Math.min(100, 100 * faits / total) + '%';
                if (j.termine) { clearInterval(suivi); occupe = false; boutons(); fin(j); }
            }).catch(function (e) { statut(e.message); });
        }, 1000);
    }

    function installer() {
        afficher(3);
        return appel('POST', 'demarrer').then(function () {
            suivre(function (j) {
                $('#progression').style.width = '100%';
                $('#titreFin').textContent = j.reussi ? 'Installation terminée' : 'Installation interrompue';
                $('#texteFin').textContent = j.reussi
                    ? 'La solution est installée. Étape suivante : installer le portail dans IIS (script ci-dessous), puis ouvrir l\'application « Enquêtes CRM ».'
                    : 'Erreur : ' + j.erreur + '\nCorrigez la cause puis relancez : l\'installation reprend là où elle s\'est arrêtée, sans rien refaire.';
                preparerPortail();
                afficher(4);
            });
        }).catch(function (e) { $('#journal').textContent = '✗ ' + e.message; occupe = false; boutons(); });
    }

    // ---------- 5. Terminé ----------

    function preparerPortail() {
        var url = $('[name=UrlPortail]').value;
        try { if (url) $('#hotePortail').value = new URL(url).host; } catch (e) { /* URL incomplète */ }
        appel('GET', 'modelechaine').then(function (j) { $('#chainePortail').value = j.chaine; }).catch(function () { });
    }

    $('#scriptPortail').addEventListener('click', function () {
        var q = 'scriptportail?hote=' + encodeURIComponent($('#hotePortail').value) + '&certificat=' + encodeURIComponent($('#certificatPortail').value)
            + '&dossier=' + encodeURIComponent($('#dossierPortail').value) + '&chaine=' + encodeURIComponent($('#chainePortail').value);
        appel('GET', q, null, true).then(function (r) {
            if (!r.ok) return r.json().then(function (j) { throw new Error(j.erreur); });
            return r.blob().then(function (b) { telecharger(b, 'installer-portail.ps1'); });
        }).catch(function (e) { alert(e.message); });
    });

    $('#exporter').addEventListener('click', function () {
        occuper('Export de la solution gérée…', appel('GET', 'exporter?geree=true', null, true)).then(function (r) {
            if (!r.ok) return r.json().then(function (j) { throw new Error(j.erreur); });
            return r.blob().then(function (b) { telecharger(b, 'EnquetesCRM_managed.zip'); });
        }).catch(function (e) { alert(e.message); });
    });

    $('#formImport').addEventListener('submit', function (ev) {
        ev.preventDefault();
        var f = $('#formImport [name=fichier]').files[0];
        if (!f) return;
        if (!confirm('Importer « ' + f.name + ' » dans ' + (infos ? infos.url : 'le CRM') + ' ?\nLes personnalisations non gérées existantes ne sont pas écrasées.')) return;
        var d = new FormData(); d.append('fichier', f);
        afficher(3);
        appel('POST', 'importer', d).then(function () { suivre(function (j) { afficher(4); $('#texteFin').textContent = j.reussi ? 'Solution importée et publiée.' : 'Import interrompu : ' + j.erreur; }); })
            .catch(function (e) { afficher(4); alert(e.message); });
    });

    $('#supprimerDemo').addEventListener('click', function () {
        if (!confirm('Supprimer l\'enquête de démonstration (code DEMO), ses réponses, ses règles et les contacts marqués [ENQUETES-DEMO] ?\nAucune autre donnée n\'est touchée.')) return;
        afficher(3);
        appel('POST', 'supprimerdemo').then(function () { suivre(function (j) { afficher(4); $('#texteFin').textContent = j.reussi ? 'Démo supprimée.' : 'Suppression interrompue : ' + j.erreur; }); })
            .catch(function (e) { afficher(4); alert(e.message); });
    });

    function telecharger(blob, nom) {
        var a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = nom;
        document.body.appendChild(a); a.click(); setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 1000);
    }

    // ---------- Navigation ----------

    document.querySelectorAll('#etapes .app-nav-link').forEach(function (b) {
        b.addEventListener('click', function () { if (!b.disabled && +b.dataset.etape !== etape) afficher(+b.dataset.etape); });
    });

    // Thème clair / sombre (mémorisé dans ce navigateur)
    function libelleTheme() {
        var sombre = document.documentElement.getAttribute('data-cv-theme') !== 'light';
        $('#theme span').textContent = sombre ? 'Thème clair' : 'Thème sombre';
    }
    $('#theme').addEventListener('click', function () {
        var t = document.documentElement.getAttribute('data-cv-theme') === 'light' ? 'dark' : 'light';
        document.documentElement.setAttribute('data-cv-theme', t);
        try { localStorage.setItem('cv.theme', t); } catch (e) { /* stockage indisponible */ }
        libelleTheme();
    });
    libelleTheme();

    $('#retour').addEventListener('click', function () { if (!occupe && etape > 0 && etape < 3) afficher(etape - 1); });
    $('#suivant').addEventListener('click', function () {
        if (occupe) return;
        if (etape === 0) {
            (infos ? Promise.resolve(true) : connecter()).then(function (ok) { if (ok) return chargerOptions().then(function () { afficher(1); }); })
                .catch(function (e) { verifs([['erreur', e.message]]); });
        } else if (etape === 1) {
            calculerPlan().then(function () { afficher(2); }).catch(function (e) { alert(e.message); });
        } else if (etape === 2) {
            installer();
        }
    });
    // Une approbation de certificat ne vaut que pour la connexion testée : tout changement (URL, compte…) l'oublie.
    document.querySelectorAll('#formConnexion input, #formConnexion select').forEach(function (el) { el.addEventListener('change', function () { infos = null; certificatEnAttente = null; }); });

    afficher(0);
})();
