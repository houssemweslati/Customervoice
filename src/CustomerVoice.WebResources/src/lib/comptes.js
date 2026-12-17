// Enquêtes sur un compte (account) : choix de l'interlocuteur dans le questionnaire agent.

const TEXTES = {
  principal: { fr: ' (contact principal)', ar: ' (جهة الاتصال الرئيسية)', en: ' (primary contact)' },
  compte: { fr: 'Au nom du compte (sans contact)', ar: 'باسم الحساب (دون جهة اتصال)', en: 'On behalf of the account (no contact)' },
};

/**
 * Options de la liste « Interlocuteur » : le contact principal du compte en premier (choisi par défaut), les autres
 * contacts par ordre alphabétique, puis « au nom du compte » (valeur vide).
 */
export function interlocuteurs(compte, contacts, langue = 'fr') {
  const principal = (compte && compte._primarycontactid_value || '').toLowerCase();
  const tries = [...(contacts || [])].sort((a, b) => {
    const pa = a.contactid.toLowerCase() === principal, pb = b.contactid.toLowerCase() === principal;
    if (pa !== pb) return pa ? -1 : 1;
    return String(a.fullname || '').localeCompare(String(b.fullname || ''));
  });
  const options = tries.map(c => ({ value: c.contactid, label: (c.fullname || '—') + (c.contactid.toLowerCase() === principal ? TEXTES.principal[langue] || TEXTES.principal.fr : '') }));
  options.push({ value: '', label: TEXTES.compte[langue] || TEXTES.compte.fr });
  return { options, defaut: tries.length ? tries[0].contactid : '' };
}
