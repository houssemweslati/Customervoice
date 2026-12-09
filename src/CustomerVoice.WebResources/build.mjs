// Regroupe chaque page en un seul .js autonome (SurveyJS compris) + son .html, dans crm/webresources/inet_/enquetes/.
// Noms des web resources dans le CRM : inet_/enquetes/<page>.html et inet_/enquetes/<page>.js.
import { build } from 'esbuild';
import { readdirSync, mkdirSync, writeFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

const pages = readdirSync('src/pages').filter(f => f.endsWith('.js')).map(f => f.replace(/\.js$/, ''));
const sortie = '../../crm/webresources/inet_/enquetes';
mkdirSync(sortie, { recursive: true });

const LIMITE = 5 * 1024 * 1024; // limite par défaut d'une web resource

for (const p of pages) {
  await build({
    entryPoints: [join('src/pages', p + '.js')],
    bundle: true, minify: true, format: 'iife', target: ['es2018'], charset: 'utf8',
    loader: { '.css': 'text' }, legalComments: 'eof',
    outfile: join(sortie, p + '.js'),
    logLevel: 'warning',
  });
  writeFileSync(join(sortie, p + '.html'),
    '<!DOCTYPE html>\n<html>\n<head>\n<meta charset="utf-8">\n<meta name="viewport" content="width=device-width,initial-scale=1">\n'
    + '<script src="../../ClientGlobalContext.js.aspx" type="text/javascript"></script>\n</head>\n<body>\n'
    + '<script src="' + p + '.js" type="text/javascript"></script>\n</body>\n</html>\n');
  const taille = statSync(join(sortie, p + '.js')).size;
  if (taille > LIMITE) throw new Error(p + '.js dépasse 5 Mo (' + taille + ' octets)');
  console.log(p.padEnd(14), (taille / 1024).toFixed(0).padStart(6), 'Ko');
}
