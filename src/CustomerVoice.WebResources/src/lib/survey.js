// Affichage d'une enquête publiée avec SurveyJS Form Library (MIT), embarquée dans le fichier de la page.
import { Model, surveyLocalization } from 'survey-core';
import 'survey-core/i18n/french';
import 'survey-core/i18n/arabic';
import 'survey-core/i18n/english';
import { renderSurvey } from 'survey-js-ui';
import css from 'survey-core/survey-core.min.css';
import { appliquerVariables } from './variables.js';
import { variablesSurvey } from './theme.js';

let cssInjecte = false;

export const THEME = {
  '--sjs-font-family': '"Segoe UI", -apple-system, system-ui, Roboto, Tahoma, Arial, sans-serif',
  '--sjs-primary-backcolor': '#0b57d0', '--sjs-primary-backcolor-dark': '#0842a0', '--sjs-primary-backcolor-light': 'rgba(11, 87, 208, 0.1)', '--sjs-primary-forecolor': '#ffffff',
  '--sjs-general-backcolor-dim': '#f8fafd', '--sjs-general-backcolor': '#ffffff', '--sjs-general-forecolor': '#1f1f1f', '--sjs-general-forecolor-light': '#444746',
  '--sjs-border-default': '#e1e3e1', '--sjs-border-light': '#e9eef6', '--sjs-corner-radius': '8px', '--sjs-base-unit': '6px', '--sjs-font-size': '14px', '--sjs-shadow-small': '0 0 0 1px #e1e3e1',
};

/**
 * Affiche la définition (inet_enqueteversion.inet_definition) dans el.
 * options : {langue, variables, data, lectureSeule, couleur, onComplete(data, survey)}
 */
export function afficherEnquete(el, definitionJson, options = {}) {
  if (!cssInjecte) { const s = document.createElement('style'); s.textContent = css; document.head.append(s); cssInjecte = true; }
  surveyLocalization.defaultLocale = 'fr';
  const def = appliquerVariables(JSON.parse(definitionJson), options.variables || {});
  const survey = new Model(def);
  survey.locale = options.langue && options.langue !== 'fr' ? options.langue : '';
  // Les fichiers joints restent dans les données (base64), le service et le plugin les traitent.
  survey.storeOthersAsComment = false;
  // Thème Material 3 de la solution (mêmes couleurs que les pages et le portail).
  if (typeof survey.applyTheme === 'function') survey.applyTheme({ cssVariables: { ...THEME, ...variablesSurvey(options.couleur) } });
  if (options.data) survey.data = options.data;
  if (options.lectureSeule) survey.mode = 'display';
  if (options.onComplete) survey.onComplete.add(s => options.onComplete(s.data, s));
  el.dir = options.langue === 'ar' ? 'rtl' : 'ltr';
  // Toujours un cadre neuf : SurveyJS (Preact) garde la trace de ce qu'il a dessiné dans un élément ; redessiner dans un
  // élément vidé à la main (changement de langue de l'aperçu) n'affichait plus rien.
  const hote = document.createElement('div');
  el.replaceChildren(hote);
  renderSurvey(survey, hote);
  return survey;
}
