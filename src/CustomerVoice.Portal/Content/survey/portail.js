// Portail public : affiche l'enquête (SurveyJS) et envoie la réponse. Aucune ressource externe.
(function () {
  var cfg = JSON.parse(document.getElementById('cfg').textContent);
  // Dans un formulaire CRM (cadre) : présentation serrée. Sur ordinateur (souris, écran large) : tailles compactes ;
  // sur téléphone, cibles tactiles de 48 px.
  var integre = false;
  try { integre = window.self !== window.top; } catch (e) { integre = true; }
  if (integre) document.documentElement.classList.add('integre');
  var compact = integre || (window.matchMedia && window.matchMedia('(pointer: fine) and (min-width: 600px)').matches);
  var T = {
    fr: { envoi: 'Envoi…', erreur: 'Votre réponse n\'a pas pu être envoyée. Vérifiez votre connexion et réessayez.', file: 'Fichier refusé : ' },
    ar: { envoi: 'جار الإرسال…', erreur: 'تعذّر إرسال إجابتك. تحقق من الاتصال وأعد المحاولة.', file: 'ملف مرفوض: ' },
    en: { envoi: 'Sending…', erreur: 'Your answer could not be sent. Check your connection and try again.', file: 'File rejected: ' },
  }[cfg.langue] || {};
  Survey.surveyLocalization.defaultLocale = 'fr';
  var survey = new Survey.Model(cfg.definition);
  survey.locale = cfg.langue === 'fr' ? '' : cfg.langue;
  survey.storeOthersAsComment = false;
  // Thème Material 3 (couleur de l'enquête), comme les pages du CRM.
  if (typeof survey.applyTheme === 'function') survey.applyTheme({ cssVariables: {
    '--sjs-font-family': getComputedStyle(document.body).fontFamily,
    '--sjs-primary-backcolor': cfg.couleur || '#0b57d0', '--sjs-primary-backcolor-dark': cfg.couleur || '#0842a0',
    '--sjs-primary-backcolor-light': 'rgba(11, 87, 208, 0.1)', '--sjs-primary-forecolor': '#ffffff',
    '--sjs-general-backcolor-dim': '#f8fafd', '--sjs-general-backcolor': '#ffffff', '--sjs-general-forecolor': '#1f1f1f', '--sjs-general-forecolor-light': '#444746',
    '--sjs-border-default': '#e1e3e1', '--sjs-corner-radius': '12px', '--sjs-shadow-small': '0 0 0 1px #e1e3e1',
    '--sjs-base-unit': compact ? '6px' : '8px', '--sjs-font-size': compact ? '15px' : '16px' } });
  if (!survey.showProgressBar || survey.showProgressBar === 'off') { survey.showProgressBar = 'top'; survey.progressBarType = 'percentage'; }
  // Fichiers : 5 Mo, pdf / jpg / png ; envoyés avec la réponse.
  survey.getAllQuestions().forEach(function (q) {
    // Notes en boutons même sur téléphone (SurveyJS les replie sinon en liste déroulante).
    if (q.getType() === 'rating') q.displayMode = 'buttons';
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
