// Portail public : affiche l'enquête (SurveyJS) et envoie la réponse. Aucune ressource externe.
(function () {
  var cfg = JSON.parse(document.getElementById('cfg').textContent);
  var T = {
    fr: { envoi: 'Envoi…', erreur: 'Votre réponse n\'a pas pu être envoyée. Vérifiez votre connexion et réessayez.', file: 'Fichier refusé : ' },
    ar: { envoi: 'جار الإرسال…', erreur: 'تعذّر إرسال إجابتك. تحقق من الاتصال وأعد المحاولة.', file: 'ملف مرفوض: ' },
    en: { envoi: 'Sending…', erreur: 'Your answer could not be sent. Check your connection and try again.', file: 'File rejected: ' },
  }[cfg.langue] || {};
  Survey.surveyLocalization.defaultLocale = 'fr';
  var survey = new Survey.Model(cfg.definition);
  survey.locale = cfg.langue === 'fr' ? '' : cfg.langue;
  survey.storeOthersAsComment = false;
  // Fichiers : 5 Mo, pdf / jpg / png ; envoyés avec la réponse.
  survey.getAllQuestions().forEach(function (q) {
    if (q.getType() === 'file') { q.maxSize = 5 * 1024 * 1024; q.acceptedTypes = '.pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png'; q.storeDataAsText = true; }
  });
  survey.onCompleting.add(function (s, opt) {
    if (s.__envoyee) return;
    opt.allow = false;
    var msg = document.getElementById('msg');
    msg.textContent = T.envoi; msg.className = 'info';
    var corps = JSON.stringify({ data: s.data, site: document.getElementById('site').value });
    fetch(location.pathname, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: corps, credentials: 'same-origin' })
      .then(function (r) { return r.json().catch(function () { return {}; }).then(function (j) { return { ok: r.ok, j: j }; }); })
      .then(function (x) {
        if (x.ok && x.j.ok) { msg.textContent = ''; msg.className = ''; s.__envoyee = true; s.doComplete(); return; }
        if (x.j.page) { location.href = x.j.page; return; }
        msg.textContent = (x.j.message ? T.file + x.j.message : T.erreur); msg.className = 'err';
      })
      .catch(function () { msg.textContent = T.erreur; msg.className = 'err'; });
  });
  SurveyUI.renderSurvey(survey, document.getElementById('enquete'));
})();
