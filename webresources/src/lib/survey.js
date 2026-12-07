// Affichage d'une enquête publiée avec SurveyJS Form Library (MIT), embarquée dans le fichier de la page.
import { Model, surveyLocalization } from 'survey-core';
import 'survey-core/i18n/french';
import 'survey-core/i18n/arabic';
import 'survey-core/i18n/english';
import { renderSurvey } from 'survey-js-ui';
import css from 'survey-core/survey-core.min.css';
import { appliquerVariables } from './variables.js';

let cssInjecte = false;

/**
 * Affiche la définition (inet_enqueteversion.inet_definition) dans el.
 * options : {langue, variables, data, lectureSeule, onComplete(data, survey)}
 */
export function afficherEnquete(el, definitionJson, options = {}) {
  if (!cssInjecte) { const s = document.createElement('style'); s.textContent = css; document.head.append(s); cssInjecte = true; }
  surveyLocalization.defaultLocale = 'fr';
  const def = appliquerVariables(JSON.parse(definitionJson), options.variables || {});
  const survey = new Model(def);
  survey.locale = options.langue && options.langue !== 'fr' ? options.langue : '';
  // Les fichiers joints restent dans les données (base64), le service et le plugin les traitent.
  survey.storeOthersAsComment = false;
  if (options.data) survey.data = options.data;
  if (options.lectureSeule) survey.mode = 'display';
  if (options.onComplete) survey.onComplete.add(s => options.onComplete(s.data, s));
  el.dir = options.langue === 'ar' ? 'rtl' : 'ltr';
  renderSurvey(survey, el);
  return survey;
}
