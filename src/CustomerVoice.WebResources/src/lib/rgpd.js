// Droits des personnes : export (accès) et effacement (anonymisation) des réponses d'un contact.
// L'anonymisation garde les notes et les scores pour les statistiques (conception §5.6).

/** Données d'un contact pour une demande d'accès : invitations et réponses. */
export async function exporter(api, contactId) {
  const [invitations, reponses] = await Promise.all([
    api.list('inet_invitation', '$select=createdon,inet_canal,inet_statut,_inet_enquete_value&$filter=_inet_contact_value eq ' + contactId),
    api.list('inet_reponse', '$select=inet_reponseid,createdon,inet_canal,inet_donnees,inet_npsbrut,inet_csatnote,inet_ces&$filter=_inet_contact_value eq ' + contactId),
  ]);
  const propre = r => Object.fromEntries(Object.entries(r).filter(([k]) => !k.startsWith('@') && !k.includes('@odata')));
  return { contact: contactId, exportele: new Date().toISOString(), invitations: invitations.map(propre), reponses: reponses.map(propre) };
}

/**
 * Anonymise toutes les réponses du contact : détache le contact, vide les données brutes et les textes libres,
 * supprime les fichiers joints, vide les variables des invitations ; garde notes et scores. Puis désinscrit le contact.
 * Renvoie le nombre de réponses traitées.
 */
export async function effacer(api, contactId) {
  const reponses = await api.list('inet_reponse', '$select=inet_reponseid&$filter=_inet_contact_value eq ' + contactId);
  for (const r of reponses) {
    const id = r.inet_reponseid;
    const lignes = await api.list('inet_reponsequestion', '$select=inet_reponsequestionid,inet_valeurnombre&$filter=_inet_reponse_value eq ' + id);
    for (const l of lignes) if (l.inet_valeurnombre == null) await api.update('inet_reponsequestion', l.inet_reponsequestionid, { inet_valeurtexte: null });
    const notes = await api.list('annotation', '$select=annotationid&$filter=_objectid_value eq ' + id);
    for (const n of notes) await api.remove('annotation', n.annotationid);
    await api.update('inet_reponse', id, { inet_donnees: null, inet_name: 'Anonymisée', 'inet_contact@lookup': null });
  }
  const invitations = await api.list('inet_invitation', '$select=inet_invitationid&$filter=_inet_contact_value eq ' + contactId);
  for (const i of invitations) await api.update('inet_invitation', i.inet_invitationid, { inet_variables: null });
  await api.update('contact', contactId, { inet_desinscrit: true, inet_desinscritle: new Date().toISOString(), inet_consentementenquete: false });
  return reponses.length;
}

/** Service hors ligne si la dernière heure de passage date de plus de 5 minutes. */
export function etatService(servicevu, maintenant = new Date()) {
  if (!servicevu) return 'inconnu';
  return maintenant - new Date(servicevu) > 5 * 60e3 ? 'horsligne' : 'ok';
}
