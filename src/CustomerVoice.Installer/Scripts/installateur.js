// Assistant d'installation : 5 étapes, appels JSON à /installation/* avec le jeton anti-falsification.
(function () {
    'use strict';
    var base = document.querySelector('link[rel=stylesheet]').getAttribute('href').replace(/Content\/installateur\.css.*$/, '');
    var jeton = document.querySelector('input[name=__RequestVerificationToken]').value;
    var $ = function (s) { return document.querySelector(s); };
    var etape = 0, infos = null, occupe = false, lu = 0, suivi = null, certificatEnAttente = null;

    function statut(t) { $('#statut').textContent = t || ''; }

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
        document.querySelectorAll('#etapes span').forEach(function (s) {
            var n = +s.dataset.etape; s.className = n === i ? 'active' : n < i ? 'faite' : '';
        });
        boutons();
    }

    function boutons() {
        $('#retour').disabled = occupe || etape === 0 || etape >= 3;
        $('#suivant').disabled = occupe || etape >= 3;
        $('#suivant').textContent = etape === 2 ? 'Installer' : 'Suivant ›';
    }

    // ---------- 1. Connexion ----------

    function modes() {
        var m = $('#mode').value;
        document.querySelectorAll('[data-modes]').forEach(function (d) { d.hidden = d.dataset.modes.split(' ').indexOf(m) < 0; });
    }
    $('#mode').addEventListener('change', modes);
    modes();

    function connecter() {
        var r = formulaire($('#formConnexion'));
        r.Mode = +r.Mode;
        if (certificatEnAttente) r.CertificatApprouve = certificatEnAttente;
        $('#infosConnexion').textContent = ''; $('#blocCertificat').hidden = true; infos = null;
        return occuper('Connexion au CRM…', appel('POST', 'connexion', r)).then(function (j) {
            if (j.certificat) {
                $('#detailCertificat').textContent = 'Sujet : ' + j.certificat.sujet + '\nÉmetteur : ' + j.certificat.emetteur
                    + '\nValide du ' + j.certificat.debut + ' au ' + j.certificat.fin + '\nEmpreinte : ' + j.certificat.empreinte;
                $('#blocCertificat').hidden = false;
                $('#approuverCertificat').onclick = function () { certificatEnAttente = j.certificat.empreinte; connecter(); };
                return false;
            }
            infos = j;
            $('#infosConnexion').textContent = '✓ Connecté à « ' + j.organisation + ' » (version ' + j.version + (j.enLigne ? ', online' : ', on-prem') + ')\n'
                + 'Adresse : ' + j.url + '\nUtilisateur : ' + j.utilisateur + '\n'
                + (j.administrateur ? '✓ Rôle Administrateur système' : '⚠ Rôle Administrateur système non détecté : l\'installation risque d\'échouer.') + '\n'
                + (j.versionSupportee ? '✓ Version 9.x prise en charge' : '⚠ Version non prise en charge (9.0 minimum).') + '\n'
                + (j.versionInstallee ? 'Solution EnquetesCRM : version ' + j.versionInstallee + ' (mise à jour)' : 'Solution EnquetesCRM : non installée');
            $('#blocProduction').hidden = !j.production;
            $('[name=MotDePasse]').value = ''; $('[name=SecretClient]').value = '';
            return true;
        }).catch(function (e) { $('#infosConnexion').textContent = '✗ ' + e.message; return false; });
    }
    $('#formConnexion').addEventListener('submit', function (ev) { ev.preventDefault(); if (!occupe) connecter(); });

    // ---------- 2. Options ----------

    function chargerOptions() {
        return occuper('Lecture des options…', appel('POST', 'options')).then(function (j) {
            var s = $('#files'); s.innerHTML = '';
            var o = document.createElement('option'); o.value = ''; o.textContent = '— utilisateur qui déclenche l\'envoi —'; s.appendChild(o);
            j.files.forEach(function (f) { var x = document.createElement('option'); x.value = f.id; x.textContent = f.nom; s.appendChild(x); });
            $('#paquet').textContent = j.paquet;
        });
    }

    // ---------- 3. Plan ----------

    function calculerPlan() {
        return occuper('Lecture de l\'existant…', appel('POST', 'plan', formulaire($('#formOptions')))).then(function (j) {
            var c = function (a) { return j.resume[a] || 0; };
            $('#resumePlan').textContent = c('Creer') + ' à créer, ' + c('MettreAJour') + ' à mettre à jour, ' + c('AJour') + ' déjà à jour'
                + (c('Conflit') ? ', ' + c('Conflit') + ' conflit(s) laissé(s) tel(s) quel(s)' : '') + '. Rien n\'est supprimé ni rétréci dans le CRM.';
            var tb = $('#plan tbody'); tb.innerHTML = '';
            j.elements.forEach(function (e) {
                var tr = document.createElement('tr');
                [e.categorie, e.cible, e.action, e.detail || ''].forEach(function (v, i) {
                    var td = document.createElement('td'); td.textContent = v; if (i === 2) td.className = e.action; tr.appendChild(td);
                });
                tb.appendChild(tr);
            });
            return true;
        });
    }

    // ---------- 4. Installation et suivi du journal ----------

    function suivre(fin) {
        lu = 0; $('#journal').textContent = ''; $('#progression').value = 0;
        occupe = true; boutons();
        var total = document.querySelectorAll('#plan td.Creer, #plan td.MettreAJour').length || 1, faits = 0;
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
                $('#progression').value = Math.min(100, 100 * faits / total);
                if (j.termine) { clearInterval(suivi); occupe = false; boutons(); fin(j); }
            }).catch(function (e) { statut(e.message); });
        }, 1000);
    }

    function installer() {
        afficher(3);
        return appel('POST', 'demarrer').then(function () {
            suivre(function (j) {
                $('#progression').value = 100;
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
        appel('GET', 'modelechaine?compte=' + encodeURIComponent($('[name=CompteService]').value)).then(function (j) { $('#chainePortail').value = j.chaine; }).catch(function () { });
    }

    $('#scriptPortail').addEventListener('click', function () {
        var q = 'scriptportail?hote=' + encodeURIComponent($('#hotePortail').value) + '&certificat=' + encodeURIComponent($('#certificatPortail').value)
            + '&dossier=' + encodeURIComponent($('#dossierPortail').value) + '&chaine=' + encodeURIComponent($('#chainePortail').value);
        appel('GET', q, null, true).then(function (r) {
            if (!r.ok) return r.json().then(function (j) { throw new Error(j.erreur); });
            return r.blob().then(function (b) { telecharger(b, 'installer-portail.ps1'); });
        }).catch(function (e) { alert(e.message); });
    });

    $('#exporter').addEventListener('click', function (ev) {
        ev.preventDefault();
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

    $('#retour').addEventListener('click', function () { if (!occupe && etape > 0 && etape < 3) afficher(etape - 1); });
    $('#suivant').addEventListener('click', function () {
        if (occupe) return;
        if (etape === 0) {
            (infos ? Promise.resolve(true) : connecter()).then(function (ok) { if (ok) return chargerOptions().then(function () { afficher(1); }); })
                .catch(function (e) { $('#infosConnexion').textContent = '✗ ' + e.message; });
        } else if (etape === 1) {
            calculerPlan().then(function () { afficher(2); }).catch(function (e) { alert(e.message); });
        } else if (etape === 2) {
            installer();
        }
    });
    document.querySelectorAll('#formConnexion input, #formConnexion select').forEach(function (el) { el.addEventListener('change', function () { infos = null; }); });

    afficher(0);
})();
