// Thème (clair Material par défaut, sombre au choix), appliqué avant l'affichage.
(function () { var t = 'light'; try { t = localStorage.getItem('cv.theme') === 'dark' ? 'dark' : 'light'; } catch (e) { } document.documentElement.setAttribute('data-cv-theme', t); })();
