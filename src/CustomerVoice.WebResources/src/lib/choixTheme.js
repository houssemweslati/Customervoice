// Choix du thème (palettes, couleur libre avec contrôle du contraste, logo enregistré dans le CRM) et aperçu en direct du portail.
// Utilisé par l'éditeur (thème d'une enquête) et par l'administration (thème de l'organisation).
import { L, getLangue } from './i18n.js';
import { h, vider, erreur } from './ui.js';
import { svgIcone } from './icones.js';
import {
  PALETTES, COULEUR_DEFAUT, couleurValide, contraste, lisibleSurBlanc, couleurEffective,
  verifierLogo, base64, lireFichier, enregistrerLogo, supprimerLogo,
} from './theme.js';

const CSS = `
.theme-choix{display:grid;grid-template-columns:minmax(0,1fr) 300px;gap:24px;align-items:start}
@media (max-width:900px){.theme-choix{grid-template-columns:1fr}}
.nuancier{display:flex;flex-wrap:wrap;gap:8px}
.nuancier button{min-height:32px;border-radius:16px;padding:0 12px 0 6px;color:var(--txt);display:inline-flex;align-items:center;gap:8px;font-size:14px}
.nuancier button[aria-pressed=true]{background:var(--sec-cont);border-color:var(--sec-cont);color:var(--sur-sec-cont)}
.nuancier .pastille-c{width:20px;height:20px;border-radius:10px;border:1px solid rgba(0,0,0,.12);flex:0 0 auto}
.logo-zone{display:flex;gap:16px;align-items:center;flex-wrap:wrap}
.logo-vignette{width:160px;height:64px;border:1px dashed var(--contour);border-radius:12px;display:flex;align-items:center;justify-content:center;background:var(--surf);color:var(--gris);font-size:12px;overflow:hidden}
.logo-vignette img{max-width:150px;max-height:56px}
.avertissement{color:var(--att);font-size:13px;display:flex;gap:6px;align-items:center}
.apercu-tel{width:300px;border:8px solid #1f1f1f;border-radius:32px;overflow:hidden;background:#f8fafd;font-size:13px;color:#1f1f1f}
.apercu-haut{display:flex;align-items:center;gap:8px;padding:10px 12px;background:#fff;border-bottom:1px solid #e1e3e1;min-height:52px}
.apercu-haut img{max-height:28px;max-width:90px}.apercu-haut strong{flex:1;font-weight:500;font-size:14px;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.apercu-seg{display:flex;border:1px solid #747775;border-radius:12px;overflow:hidden;font-size:11px}.apercu-seg span{padding:2px 7px}.apercu-seg span+span{border-inline-start:1px solid #747775}
.apercu-corps{padding:14px;display:flex;flex-direction:column;gap:12px;min-height:300px}
.apercu-barre{height:4px;border-radius:2px;background:#e9eef6}.apercu-barre i{display:block;height:4px;width:40%;border-radius:2px;background:var(--ap)}
.apercu-carte{background:#fff;border:1px solid #e1e3e1;border-radius:12px;padding:12px;display:flex;flex-direction:column;gap:10px}
.apercu-notes{display:flex;gap:6px}.apercu-notes span{flex:1;height:34px;border-radius:17px;border:1px solid #747775;display:flex;align-items:center;justify-content:center}
.apercu-notes span.on{background:var(--ap);border-color:var(--ap);color:#fff}
.apercu-btn{align-self:flex-end;height:36px;padding:0 18px;border-radius:18px;background:var(--ap);color:#fff;display:flex;align-items:center;font-weight:500}
`;
let styleAjoute = false;
function style() { if (!styleAjoute && globalThis.document) { document.head.append(h('style', {}, CSS)); styleAjoute = true; } }

/** Aperçu du portail (téléphone) : renvoie { el, maj({ titre, couleur, logo }) }. */
export function apercuPortail({ titre, couleur, logo }) {
  style();
  const img = h('img', { alt: '' });
  const nom = h('strong');
  const tel = h('div', { class: 'apercu-tel', 'aria-label': L('Aperçu du portail', 'معاينة البوابة', 'Portal preview'), role: 'img' },
    h('div', { class: 'apercu-haut' }, img, nom, h('span', { class: 'apercu-seg', 'aria-hidden': 'true' }, h('span', {}, 'FR'), h('span', {}, 'ع'), h('span', {}, 'EN'))),
    h('div', { class: 'apercu-corps', dir: getLangue() === 'ar' ? 'rtl' : 'ltr' },
      h('div', { class: 'apercu-barre' }, h('i')),
      h('div', { class: 'apercu-carte' },
        h('div', { style: { fontWeight: '500' } }, L('Quelle note donneriez-vous à notre service ?', 'ما تقييمك لخدمتنا؟', 'How would you rate our service?')),
        h('div', { class: 'apercu-notes' }, [1, 2, 3, 4, 5].map(n => h('span', { class: n === 4 ? 'on' : null }, String(n))))),
      h('div', { class: 'apercu-btn' }, L('Suivant', 'التالي', 'Next'))));
  const el = h('div', { class: 'pile' }, tel, h('div', { class: 'petit' }, L('Aperçu du portail, mis à jour pendant le réglage.', 'معاينة البوابة.', 'Portal preview, updated as you change settings.')));
  function maj(o) {
    tel.style.setProperty('--ap', couleurValide(o.couleur) ? o.couleur : COULEUR_DEFAUT);
    nom.textContent = o.titre || '';
    img.style.display = o.logo ? '' : 'none';
    if (o.logo) img.src = o.logo;
  }
  maj({ titre, couleur, logo });
  return { el, maj };
}

/**
 * Choix du thème.
 * organisation = true : thème de l'organisation (pas d'option « couleur de l'organisation »).
 * Sinon : couleur vide = couleur de l'organisation ; sans logo propre, celui de l'organisation est utilisé.
 * Renvoie { el, couleur() (null = organisation ; lève une erreur si illisible), enregistrerLogo(api, entite, id), titre(t) }.
 */
export function choixTheme({ couleur, logo, titre, organisation = false, couleurOrganisation = null, logoOrganisation = null }) {
  style();
  const enPalette = PALETTES.find(p => p.couleur.toLowerCase() === String(couleur || '').toLowerCase());
  let mode = couleurValide(couleur) ? (enPalette ? enPalette.id : 'perso') : (organisation ? 'bleu' : 'org');
  const libre = h('input', { type: 'color', value: couleurValide(couleur) ? couleur : couleurEffective(null, couleurOrganisation), 'aria-label': L('Couleur personnalisée', 'لون مخصص', 'Custom colour') });
  const avert = h('div', { class: 'avertissement', role: 'status' });
  let logoAttente = null; // { type: 'remplacer', nom, octets, url } | { type: 'retirer' }
  let titreActuel = titre;

  const couleurChoisie = () => mode === 'org' ? couleurEffective(null, couleurOrganisation)
    : mode === 'perso' ? libre.value : PALETTES.find(p => p.id === mode).couleur;
  const logoAffiche = () => logoAttente ? (logoAttente.type === 'retirer' ? (organisation ? null : logoOrganisation) : logoAttente.url) : (logo || (organisation ? null : logoOrganisation));

  const apercu = apercuPortail({ titre, couleur: couleurChoisie(), logo: logoAffiche() });
  const nuancier = h('div', { class: 'nuancier', role: 'group', 'aria-label': L('Couleur', 'اللون', 'Colour') });
  const vignette = h('div', { class: 'logo-vignette' });
  const legendeLogo = h('div', { class: 'petit' });
  const fichier = h('input', { type: 'file', accept: 'image/png,image/jpeg,image/gif', style: { display: 'none' } });

  const options = () => [
    ...(organisation ? [] : [{ id: 'org', couleur: couleurEffective(null, couleurOrganisation), nom: L('De l\'organisation', 'لون المؤسسة', 'Organisation') }]),
    ...PALETTES.map(p => ({ id: p.id, couleur: p.couleur, nom: p.nom[getLangue()] || p.nom.fr })),
    { id: 'perso', couleur: libre.value, nom: L('Personnalisée', 'مخصص', 'Custom') },
  ];

  function rafraichir() {
    vider(nuancier).append(...options().map(o => h('button', { type: 'button', 'aria-pressed': o.id === mode ? 'true' : 'false', onclick: () => { mode = o.id; rafraichir(); } },
      h('span', { class: 'pastille-c', style: { background: o.couleur } }), o.nom)));
    libre.style.display = mode === 'perso' ? '' : 'none';
    const c = couleurChoisie();
    const r = contraste(c, '#ffffff');
    vider(avert);
    if (r < 4.5) avert.append(h('span', { html: svgIcone('alerte', 18), style: { display: 'flex' } }),
      L('Contraste insuffisant avec le texte blanc des boutons (', 'التباين غير كاف (', 'Not enough contrast with white button text (') + r.toFixed(1).replace('.', ',') + ' : 1 ; 4,5 minimum).');
    const l = logoAffiche();
    vider(vignette).append(l ? h('img', { src: l, alt: L('Logo', 'الشعار', 'Logo') }) : L('Aucun logo', 'بدون شعار', 'No logo'));
    legendeLogo.textContent = logoAttente && logoAttente.type === 'remplacer' ? L('Nouveau logo, enregistré dans le CRM à l\'enregistrement.', 'شعار جديد يحفظ في CRM.', 'New logo, saved in the CRM when you save.')
      : !organisation && !logo && logoOrganisation && !(logoAttente && logoAttente.type === 'remplacer') ? L('Logo de l\'organisation (aucun logo propre à l\'enquête).', 'شعار المؤسسة.', 'Organisation logo (no survey-specific logo).')
      : L('PNG, JPEG ou GIF, 512 Ko au plus. Le fichier est enregistré dans le CRM.', 'PNG أو JPEG أو GIF، 512 ك.ب كحد أقصى.', 'PNG, JPEG or GIF, 512 KB max. The file is stored in the CRM.');
    retirer.disabled = !(logoAttente ? logoAttente.type === 'remplacer' : !!logo);
    apercu.maj({ titre: titreActuel, couleur: c, logo: l });
  }

  libre.addEventListener('input', () => { mode = 'perso'; rafraichir(); });
  fichier.addEventListener('change', async () => {
    const f = fichier.files && fichier.files[0];
    fichier.value = '';
    if (!f) return;
    try {
      const octets = await lireFichier(f);
      const mime = verifierLogo(octets);
      logoAttente = { type: 'remplacer', nom: f.name, octets, url: 'data:' + mime + ';base64,' + base64(octets) };
      rafraichir();
    } catch (e) { erreur(e); }
  });
  const choisir = h('button', { type: 'button', class: 'ic', onclick: () => fichier.click() }, h('span', { html: svgIcone('televerser', 18), style: { display: 'flex' } }), L('Choisir un fichier…', 'اختيار ملف…', 'Choose a file…'));
  const retirer = h('button', { type: 'button', class: 'ic', onclick: () => { logoAttente = logo ? { type: 'retirer' } : null; rafraichir(); } },
    h('span', { html: svgIcone('supprimer', 18), style: { display: 'flex' } }), L('Retirer', 'إزالة', 'Remove'));

  const el = h('div', { class: 'theme-choix' },
    h('div', { class: 'pile' },
      h('div', {}, h('label', {}, L('Couleur principale', 'اللون الرئيسي', 'Main colour')), nuancier),
      libre, avert,
      h('div', {}, h('label', {}, L('Logo', 'الشعار', 'Logo')), h('div', { class: 'logo-zone' }, vignette, choisir, retirer, fichier), legendeLogo)),
    apercu.el);
  rafraichir();

  return {
    el,
    /** Couleur à enregistrer : null = couleur de l'organisation. */
    couleur() {
      const c = couleurChoisie();
      if (!lisibleSurBlanc(c)) throw new Error(L('Choisissez une couleur plus foncée : le texte blanc des boutons doit rester lisible.', 'اختر لونا أغمق.', 'Choose a darker colour: white button text must stay readable.'));
      return mode === 'org' ? null : c.toLowerCase();
    },
    /** Applique le changement de logo en attente (note « inet_logo » de l'enregistrement). */
    async enregistrerLogo(api, entite, id) {
      if (!logoAttente) return;
      if (logoAttente.type === 'remplacer') { await enregistrerLogo(api, entite, id, logoAttente); logo = logoAttente.url; }
      else { await supprimerLogo(api, entite, id); logo = null; }
      logoAttente = null;
      rafraichir();
    },
    titre(t) { titreActuel = t; rafraichir(); },
  };
}
