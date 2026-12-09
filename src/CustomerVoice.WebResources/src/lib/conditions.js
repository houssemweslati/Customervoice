// Saisie d'une condition {champ, op, valeur}, partagée par l'éditeur d'enquête et l'éditeur de règles.
import { h, liste } from './ui.js';
import { L, lib } from './i18n.js';
import { OPERATEURS } from './model.js';

/**
 * champsDispo : [{champ, label}] ; cond : condition existante ou null.
 * vide : autorise « aucune condition » (champ vide → null).
 */
export function saisieCondition(champsDispo, cond, { vide = true } = {}) {
  const opts = (vide ? [{ value: '', label: L('— aucune —', '— بدون —', '— none —') }] : []).concat(champsDispo.map(c => ({ value: c.champ, label: c.label })));
  // Une condition qui vise une question supprimée ou placée après reste visible, pour que l'erreur se voie.
  if (cond && cond.champ && !champsDispo.some(c => c.champ === cond.champ)) opts.push({ value: cond.champ, label: cond.champ + ' ⚠' });
  const champ = liste(opts, cond ? cond.champ : '');
  const op = liste(OPERATEURS.map(o => ({ value: o.op, label: lib(o) })), cond ? cond.op : 'egal', { style: { width: '110px' } });
  const valeur = h('input', { type: 'text', value: cond ? cond.valeur : '', style: { width: '140px' }, placeholder: L('valeur', 'القيمة', 'value') });
  const el = h('div', { class: 'ligne', style: { flexWrap: 'nowrap' } }, h('div', { style: { flex: '1', minWidth: '180px' } }, champ), op, valeur);
  const maj = () => { const actif = !!champ.value; op.disabled = !actif; valeur.disabled = !actif; };
  champ.addEventListener('change', maj); maj();
  return {
    el,
    valeur: () => champ.value ? { champ: champ.value, op: op.value, valeur: valeur.value.trim() } : null,
  };
}

/** Texte lisible d'une condition : « sat ≤ 2 ». */
export function decrireCondition(c) {
  if (!c || !c.champ) return '';
  const o = OPERATEURS.find(x => x.op === c.op);
  return c.champ.replace(/^q:/, '') + ' ' + (o ? lib(o) : c.op) + ' ' + c.valeur;
}
