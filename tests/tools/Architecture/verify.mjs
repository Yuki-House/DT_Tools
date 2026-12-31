import { readdirSync, readFileSync } from 'node:fs';
import { basename, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const featureTag = /\[\s*(?:global::)?(?:[\w.]+\.)?PatchFeature(?:Attribute)?\b/g;
const hookTag = /\[\s*(?:global::)?(?:[\w.]+\.)?HarmonyPatch(?:Attribute)?\b/;
const imports = /\busing\s+(?:static\s+)?(?:\w+\s*=\s*)?(?:global::)?([\w.]+)\s*;/g;
const names = code => [...code.matchAll(/\bnamespace\s+([\w.]+)\s*[;{]/g)].map(m => m[1]);

// Mask ordinary literals/comments before matching conventions; this isn't a C# parser.
function strip(source) {
  return source.replace(/\/\/[^\n]*|\/\*[\s\S]*?\*\/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, ' ');
}

export function check(files) {
  const errors = [];
  const feature = strip(files.get('Feature.cs') ?? '');
  const [owner, ...extra] = names(feature);
  if (!files.has('Feature.cs')) errors.push('Feature.cs: missing module entry');
  else {
    if ([...feature.matchAll(featureTag)].length !== 1) errors.push('Feature.cs: expected exactly one [PatchFeature]');
    if (!owner || extra.length) errors.push('Feature.cs: expected one declared namespace');
  }
  for (const [path, source] of files) {
    const file = basename(path);
    const code = strip(source);
    const fail = message => errors.push(path + ': ' + message);
    if (path !== 'Feature.cs' && (file === 'Feature.cs' || [...code.matchAll(featureTag)].length)) {
      fail('only the root Feature.cs may declare a feature');
    }
    if (!/^[A-Z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)*\.cs$/.test(file) ||
        /^(?:Logic|Misc|Helpers?|Utils?)\.cs$/.test(file)) fail('name the concrete responsibility');
    if (hookTag.test(code)) {
      const ns = names(code);
      if (ns.length !== 1 || ns[0] !== owner) fail('hook namespace must match Feature.cs (' + (owner ?? '?') + ')');
    }
    for (const [, target] of code.matchAll(imports)) {
      if (/^DT_Tools\.WebConsole(?:\.|$)/.test(target) ||
          (/^DT_Tools\.Features(?:\.|$)/.test(target) && target !== owner && !target.startsWith(owner + '.'))) {
        fail('disallowed using ' + target);
      }
    }
  }
  return errors;
}

function readFiles(dir, prefix = '', files = new Map()) {
  for (const item of readdirSync(join(dir, prefix), { withFileTypes: true })) {
    const path = prefix + item.name;
    if (item.isDirectory()) readFiles(dir, path + '/', files);
    else if (item.isFile() && path.endsWith('.cs')) files.set(path, readFileSync(join(dir, path), 'utf8'));
  }
  return files;
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  const module = process.argv[2] ?? 'ChatHistory';
  try {
    if (process.argv.length > 3 || !/^[A-Za-z_]\w*$/.test(module)) throw Error('Usage: node verify.mjs [FeatureDirectoryName]');
    const scope = 'src/Features/' + module;
    const dir = fileURLToPath(new URL('../../../' + scope, import.meta.url));
    const errors = check(readFiles(dir));
    for (const issue of errors) console.error(scope + '/' + issue);
    console.log(scope + ': ' + (errors.length ? 'FAIL' : 'PASS') + ' (source conventions only; not reflection or fully qualified call analysis)');
    if (errors.length) process.exitCode = 1;
  } catch (e) {
    console.error(e.message);
    process.exitCode = 1;
  }
}
