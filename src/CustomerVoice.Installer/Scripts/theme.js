// Thème (sombre par défaut, clair au choix), appliqué avant l'affichage.
(function () { var t = 'dark'; try { t = localStorage.getItem('cv.theme') === 'light' ? 'light' : 'dark'; } catch (e) { } document.documentElement.setAttribute('data-cv-theme', t); })();
