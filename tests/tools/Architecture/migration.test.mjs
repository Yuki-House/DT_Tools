import { deepStrictEqual, equal, ok, throws } from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { join, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import test from 'node:test';

const root = fileURLToPath(new URL('../../../', import.meta.url));
const read = path => readFileSync(path, 'utf8');
const walk = (dir, prefix = '', result = new Map()) => {
  for (const entry of readdirSync(join(dir, prefix), { withFileTypes: true })) {
    const path = prefix + entry.name;
    if (entry.isDirectory() && !['bin', 'obj'].includes(entry.name)) walk(dir, path + '/', result);
    else if (entry.isFile() && path.endsWith('.cs')) result.set(path, read(join(dir, path)));
  }
  return result;
};

// Source-convention check, not reflection, a C# analyzer, or game-runtime validation.
const mask = source => source.replace(/\/\/[^\n]*|\/\*[\s\S]*?\*\/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g,
  text => text.replace(/[^\r\n]/g, ' '));

export function declarations(source, path, kind) {
  const code = mask(source);
  const spaces = [...code.matchAll(/\bnamespace\s+([\w.]+)\s*[;{]/g)];
  const marker = kind === 'feature' ? 'PatchFeature' : 'AutomationModule';
  const found = [];
  if (kind === 'command') {
    for (const m of code.matchAll(/((?:(?:public|internal|private|protected|sealed|abstract|partial|static)\s+)*)\bclass\s+(\w+)\s*:\s*([^{};]+)\{/g)) {
      if (!/\babstract\b/.test(m[1]) && m[3].split(',').some(type => /^(?:global::)?(?:[\w.]+\.)?ICommand$/.test(type.trim())))
        found.push({ name: m[2], offset: m.index });
    }
  } else {
    for (const m of code.matchAll(new RegExp('\\[\\s*(?:global::)?(?:[\\w.]+\\.)?' + marker + '(?:Attribute)?\\b', 'g'))) {
      const type = /\bclass\s+(\w+)/.exec(code.slice(m.index + m[0].length));
      ok(type, path + ': marker has no declaring class');
      found.push({ name: type[1], offset: m.index });
    }
  }
  if (found.length) equal(spaces.length, 1, path + ': expected one namespace for entry declarations');
  return found.map(({ name, offset }) => {
    const symbol = spaces[0][1] + '.' + name;
    return { id: kind + ':' + symbol, kind, source: path, symbol, line: code.slice(0, offset).split('\n').length };
  });
}

export function inventory(projectRoot) {
  const entries = [];
  for (const [kind, dir] of [['feature', 'Features'], ['command', 'Commands'], ['automation', 'Automation']]) {
    for (const [path, code] of walk(join(projectRoot, 'src', dir)))
      entries.push(...declarations(code, 'src/' + dir + '/' + path, kind));
  }
  return entries.sort((a, b) => a.id.localeCompare(b.id, 'en'));
}

function registeredModules(projectRoot) {
  const dir = join(projectRoot, 'foundation');
  const csproj = read(join(dir, 'DT_Tools.Foundation.csproj'));
  const plugin = read(join(dir, 'Plugin.cs'));
  const code = mask(plugin);
  const modules = new Map();
  const includes = new Set([...csproj.matchAll(/<Compile\s+Include="([^"]+)"\s*\/>/g)].map(m => m[1]));
  const modulePaths = [...csproj.matchAll(/<Compile\s+Include="(Features\/(\w+)\/Feature.cs)"\s*\/>/g)];
  ok(includes.has('FeatureManifest.cs'), 'foundation requires an explicitly compiled feature manifest');
  const manifest = mask(read(join(dir, 'FeatureManifest.cs')));
  const bindings = [...manifest.matchAll(/\bhost\.Add\s*\(\s*(?:global::)?(?:DT_Tools\.Foundation\.)?Features\.(\w+)\.Binding\.Create\s*\(/g)].map(m => m[1]);
  ok(/\bFeatureManifest\.\w+\s*\(/.test(code), 'Plugin must call the feature manifest');
  for (const [, path, folder] of modulePaths) {
    const source = read(join(dir, path));
    const id = source.match(/\bstring\s+Id\s*=>\s*"(\w+)"/)?.[1];
    ok(id, path + ': expected explicit Id');
    ok(!modules.has(id), path + ': duplicate foundation module Id ' + id);
    const binding = 'Features/' + folder + '/Binding.cs';
    ok(includes.has(binding), binding + ': missing explicit compile entry');
    const b = mask(read(join(dir, binding)));
    ok(/\bclass\s+Binding\b/.test(b) && /\bCreate\s*\(/.test(b) && /\bnew\s+Feature\s*\(/.test(b) && /\bFeatureBinding\b/.test(b),
      binding + ': expected typed binding factory constructing the module feature');
    equal(bindings.filter(name => name === folder).length, 1, path + ': expected one manifest binding');
    modules.set(id, 'foundation/' + path);
  }
  equal(bindings.length, modules.size, 'every explicit composition registration must match one compiled module');
  return modules;
}

const domains = ['local-display', 'local-input', 'local-config', 'read-only-data',
  'game-control-or-security-interference', 'unclassified', 'mixed'];
const statuses = ['pending', 'migrated', 'excluded', 'needs-review'];
const semantics = ['conforming', 'partial', 'not-conforming', 'not-reviewed', 'not-applicable'];

// "source" is the original registered entry, not an assertion that its behavior works.
// An override atomically replaces that registration; helpers and test plugins never own an entry.
function checkOwners(entries, actual, overrides = {}) {
  const key = ({ kind, source, symbol }) => [kind, source, symbol].join('|');
  const expected = entries.map(x => key({ ...x, ...overrides[x.id], kind: x.kind })).sort();
  const ids = new Set(entries.map(x => x.id));
  for (const [id, value] of Object.entries(overrides)) {
    ok(ids.has(id) && value && Object.keys(value).sort().join(',') === 'source,symbol', 'invalid production override: ' + id);
    ok(typeof value.symbol === 'string' && /^src\/[\w./-]+\.cs$/.test(value.source) && !value.source.split('/').includes('..'),
      'invalid production owner: ' + id);
  }
  equal(new Set(expected).size, expected.length, 'two entries share the same production registration');
  deepStrictEqual(actual.map(key).sort(), expected, 'all original declarations need exactly one production owner');
}

// MSBuild 17.7 / SDK 7 supports this read-only target without restore, project edits, or evaluation guesses.
function evaluatedProduction(ledger) {
  const { project, entry, defaultOwner, overrides } = ledger.production;
  equal(project, 'src/DT_Tools.csproj'); equal(entry, 'src/Plugin.cs'); equal(defaultOwner, 'source');
  const output = execFileSync(process.env.DOTNET_HOST_PATH || 'dotnet', ['msbuild', project, '-nologo', '-v:minimal',
    '-p:Configuration=Release', '-p:CustomAfterMicrosoftCommonTargets=' + join(root, 'tests/tools/Architecture/ProductionClosure.targets'),
    '-t:DT_ReportProductionClosure'], { cwd: root, encoding: 'utf8', maxBuffer: 16 * 1024 * 1024 });
  const items = name => output.split(/\r?\n/).map(x => x.trimStart())
    .filter(x => x.startsWith('DT:' + name + '|')).map(x => x.slice(('DT:' + name + '|').length));
  deepStrictEqual(items('assembly'), ['DT_Tools']);
  deepStrictEqual(items('child').filter(Boolean), [], 'new project references require review of their complete source closure');
  ok(!items('reference').some(x => /DT_Tools\.Foundation/i.test(x)), 'candidate plugin became a release dependency');
  const actual = [], pluginEntries = [];
  for (const file of items('compile')) {
    const path = relative(root, file).split(sep).join('/');
    ok(!path.startsWith('../') && !path.startsWith('foundation/'), 'unexpected production source: ' + path);
    const source = read(file);
    for (const _ of mask(source).matchAll(/\[\s*(?:[\w.]+\.)?BepInPlugin(?:Attribute)?\b/g)) pluginEntries.push(path);
    for (const kind of ['command', 'feature', 'automation']) actual.push(...declarations(source, path, kind));
  }
  deepStrictEqual(pluginEntries, [entry], 'release must compile exactly one plugin entry');
  checkOwners(ledger.entries, actual, overrides);
  return { releaseAssembly: 'DT_Tools', pluginEntry: entry, registeredEntries: actual.length, overrides: Object.keys(overrides).length };
}

function validateLedger(entries, actual, modules, projectRoot, overrides = {}) {
  checkOwners(entries, actual, overrides);
  const matched = new Set();
  for (const item of entries) {
    ok(domains.includes(item.domain), item.id + ': invalid domain');
    ok(statuses.includes(item.status), item.id + ': invalid status');
    ok(semantics.includes(item.semantic), item.id + ': invalid semantic assessment');
    if (item.blocked) equal(item.status, 'needs-review', item.id + ': blocked status must remain open');
    for (const ref of item.reviewEvidence ?? []) {
      if (ref.startsWith('https://')) continue;
      const path = ref.split('#')[0];
      ok(/^src\/[\w./-]+$/.test(path) && !path.split('/').includes('..'), item.id + ': invalid review evidence');
      read(join(projectRoot, path));
    }
    if (item.status !== 'migrated' || item.semantic !== 'conforming' || item.verification.runtime !== 'passed')
      ok(item.reason, item.id + ': incomplete or excluded entry needs a reason');
    for (const key of ['build', 'tests', 'runtime'])
      ok(['not-run', 'passed', 'failed', 'not-applicable'].includes(item.verification[key]), item.id + ': invalid ' + key);
    if (item.status === 'migrated') {
      ok(item.domain !== 'game-control-or-security-interference', item.id + ': excluded domain cannot claim migration');
      ok(item.semantic !== 'not-applicable', item.id + ': migration needs semantic assessment');
      ok(item.target && modules.get(item.target.id) === item.target.source, item.id + ': migration target must be compiled and registered');
      ok(['full-declaration', 'local-subset'].includes(item.target.coverage), item.id + ': missing target coverage boundary');
      matched.add(item.target.id);
      equal(item.verification.build, 'passed', item.id + ': build not accepted');
      equal(item.verification.tests, 'passed', item.id + ': tests not accepted');
      ok(item.verification.evidence?.length, item.id + ': missing evidence');
      for (const file of item.verification.evidence) {
        ok(/^tests\/[\w./-]+$/.test(file) && !file.split('/').includes('..'), item.id + ': invalid evidence path');
        read(join(projectRoot, file));
      }
    } else {
      ok(!item.target, item.id + ': nonmigrated entry cannot claim a target');
      if (item.status === 'excluded') {
        equal(item.semantic, 'not-applicable', item.id + ': exclusion is not semantic acceptance');
        for (const key of ['build', 'tests', 'runtime'])
          equal(item.verification[key], 'not-applicable', item.id + ': exclusion is not verification');
      } else {
        ok(item.semantic !== 'conforming', item.id + ': unported entry cannot claim semantic acceptance');
        ok(item.verification.runtime !== 'passed', item.id + ': runtime cannot be accepted before migration');
      }
    }
  }
  deepStrictEqual([...matched].sort(), [...modules.keys()].sort(), 'every compiled foundation module must map to at least one migrated entry');
}

function counts(entries) {
  const targets = new Map();
  for (const x of entries.filter(x => x.status === 'migrated')) {
    const subset = x.target.coverage === 'local-subset' || targets.get(x.target.id) === 'local-subset';
    targets.set(x.target.id, subset ? 'local-subset' : 'full-declaration');
  }
  const result = { total: entries.length, foundationModules: targets.size,
    foundationFullScope: [...targets.values()].filter(x => x === 'full-declaration').length,
    foundationSubset: [...targets.values()].filter(x => x === 'local-subset').length,
    migrated: 0, pending: 0, excluded: 0, 'needs-review': 0, verified: 0,
    semanticConforming: 0, semanticPartial: 0, semanticNotReviewed: 0, failed: 0, blocked: 0, runtimeVerified: 0, untested: 0 };
  const reasons = Object.create(null);
  for (const entry of entries) {
    result[entry.status]++;
    if (entry.blocked) result.blocked++;
    const v = entry.verification;
    if (entry.status === 'migrated' && v.build === 'passed' && v.tests === 'passed') result.verified++;
    if (v.runtime === 'passed') result.runtimeVerified++;
    if (entry.semantic === 'conforming') result.semanticConforming++;
    if (entry.semantic === 'partial') result.semanticPartial++;
    if (entry.semantic === 'not-reviewed') result.semanticNotReviewed++;
    if ([v.build, v.tests, v.runtime].includes('failed') || entry.semantic === 'not-conforming') result.failed++;
    if ([v.build, v.tests, v.runtime].every(x => x === 'not-run')) result.untested++;
    if (entry.reason) reasons[entry.reason] = (reasons[entry.reason] ?? 0) + 1;
  }
  return { ...result, reasons };
}
function releaseReadiness(entries, overrides) {
  const switched = entries.filter(x => Object.hasOwn(overrides, x.id));
  const parity = entries.filter(x => x.status === 'migrated' && x.semantic === 'conforming' &&
    x.target?.coverage === 'full-declaration' && ['build', 'tests', 'runtime'].every(k => x.verification[k] === 'passed'));
  const acceptedSwitches = parity.filter(x => Object.hasOwn(overrides, x.id)).length;
  return { total: entries.length, sourceOwners: entries.length - switched.length, replacedOwners: switched.length,
    cutoverRemaining: entries.length - switched.length, fullParityPassed: parity.length,
    fullParityRemaining: entries.length - parity.length, acceptedProductionReplacements: acceptedSwitches,
    productionRemaining: entries.length - acceptedSwitches };
}
function report(entries, prototypes, overrides) {
  const group = keyOf => {
    const rows = new Map();
    for (const entry of entries) {
      const key = keyOf(entry);
      if (!rows.has(key)) rows.set(key, []);
      rows.get(key).push(entry);
    }
    return Object.fromEntries([...rows].map(([key, rows]) => [key, counts(rows)]));
  };
  return { totals: counts(entries), production: releaseReadiness(entries, overrides), prototypes, prototypeFailures: prototypes.filter(x => x.status === 'failed').length,
    byKind: group(x => x.kind), byDomain: group(x => x.domain),
    byLegacyModule: group(x => x.source.split('/').slice(1, 3).join('/')) };
}

if (process.argv.includes('--inventory')) {
  console.log(JSON.stringify(inventory(root)));
} else if (process.argv.includes('--release-owners')) {
  console.log(JSON.stringify(evaluatedProduction(JSON.parse(read(join(root, 'foundation/migration.json'))))));
} else if (process.argv.includes('--report')) {
  const ledger = JSON.parse(read(join(root, 'foundation', 'migration.json')));
  console.log(JSON.stringify(report(ledger.entries, ledger.prototypes ?? [], ledger.production.overrides), null, 2));
} else {
  const ledger = JSON.parse(read(join(root, 'foundation', 'migration.json')));
  test('inventory covers every old declaration and verifies migrated targets', () => {
    equal(ledger.baseline.commit, 'becbb39fabdc8233585a700fb410099280e20a34');
    equal(ledger.baseline.tree, '5f5f43bbb1a91692b5eecd1631fbee8013a66cdc');
    const legacy = ledger.entries.map(({id, kind, source, symbol, line}) => ({id, kind, source, symbol, line}));
    equal(createHash('sha256').update(JSON.stringify(legacy)).digest('hex'),
      'cd3caf9ac96b2d8fffb4900b82468f78053074e736baabb1addb663eb859a079', 'baseline inventory changed');
    validateLedger(ledger.entries, inventory(root), registeredModules(root), root, ledger.production.overrides);
    for (const prototype of ledger.prototypes ?? []) {
      ok(['passed', 'failed', 'not-run'].includes(prototype.status) && prototype.reason, 'prototype needs explicit result/reason');
      for (const id of prototype.affectedEntries) ok(ledger.entries.some(x => x.id === id), 'unmapped prototype entry ' + id);
    }
  });
  test('report migration readiness separately from inventory coverage', t => {
    const totals = counts(ledger.entries);
    const blocker = ledger.entries.filter(x => ['pending', 'needs-review'].includes(x.status) ||
      (x.status === 'migrated' && x.semantic !== 'conforming'));
    const prototypeFailures = (ledger.prototypes ?? []).filter(x => x.status === 'failed').length;
    t.diagnostic(JSON.stringify({ ...totals, prototypeFailures }));
    const readiness = releaseReadiness(ledger.entries, ledger.production.overrides);
    t.diagnostic('ALL DECLARATIONS (exclusions never pass): ' + JSON.stringify(readiness));
    t.diagnostic(blocker.length ? 'FOUNDATION SCOPE NOT READY: ' + blocker.length + ' entries need work or semantic acceptance' :
      'All entries have dispositions; excluded entries were not migrated. Runtime validation is separate.');
    if (prototypeFailures) t.diagnostic(prototypeFailures + ' separate prototype failure(s), not counted as failed legacy entries');
    if (process.env.MIGRATION_READY === '1') {
      equal(readiness.productionRemaining, 0, 'full release parity requires an accepted production owner for every baseline declaration');
      evaluatedProduction(ledger);
    }
  });
  test('omissions and fake migrated targets fail; grouped target counts are distinct', () => {
    const row = { id: 'feature:X.Sample', kind: 'feature', source: 'src/Features/Sample/Feature.cs',
      line: 1, symbol: 'X.Sample' };
    const pending = { ...row, domain: 'unclassified', status: 'pending', semantic: 'not-reviewed',
      reason: 'not reviewed', verification: { build: 'not-run', tests: 'not-run', runtime: 'not-run' } };
    throws(() => validateLedger([], [row], new Map(), root), /all original declarations/);
    throws(() => validateLedger([{ ...pending, status: 'migrated' }], [row], new Map(), root), /target must be compiled/);
    const one = { ...pending, status: 'migrated', target: { id: 'Sample', coverage: 'full-declaration' } };
    equal(counts([one, { ...one, id: 'command:X.Other' }]).total, 2);
    equal(counts([one, { ...one, id: 'command:X.Other' }]).foundationModules, 1);
    equal(counts([one, { ...one, id: 'command:X.Other', target: { ...one.target, coverage: 'local-subset' } }]).foundationSubset, 1);
  });
  test('scope decisions, partial ports, and unchanged owners do not satisfy full release parity', () => {
    const verified = { id: 'one', status: 'migrated', semantic: 'conforming', target: { coverage: 'full-declaration' },
      verification: { build: 'passed', tests: 'passed', runtime: 'passed' } };
    const entries = [verified, { ...verified, id: 'two', status: 'excluded' }, { ...verified, id: 'three', semantic: 'partial' },
      { ...verified, id: 'four', verification: { ...verified.verification, runtime: 'not-run' } }];
    const unmoved = releaseReadiness(entries, {});
    equal(unmoved.fullParityPassed, 1); equal(unmoved.acceptedProductionReplacements, 0);
    const mixed = releaseReadiness(entries, { one: {}, two: {}, three: {} });
    equal(mixed.replacedOwners, 3); equal(mixed.acceptedProductionReplacements, 1);
    equal(mixed.cutoverRemaining, 1); equal(mixed.productionRemaining, 3);
  });
  test('an owner moves once; missing, duplicate, and extra registrations fail', () => {
    const old = { id: 'command:X.Old', kind: 'command', source: 'src/Commands/Old.cs', symbol: 'X.Old' };
    const next = { source: 'src/Commands/New.cs', symbol: 'X.New' };
    const moved = { ...old, ...next }, overrides = { [old.id]: next };
    checkOwners([old], [old]); checkOwners([old], [moved], overrides);
    // A stable public entry can keep its identity when its only implementation is replaced.
    checkOwners([old], [old], { [old.id]: { source: old.source, symbol: old.symbol } });
    for (const actual of [[], [old, moved], [moved, moved], [old]]) throws(() => checkOwners([old], actual, overrides));
    throws(() => checkOwners([old], [old], { 'unknown': next }));
  });
  test('minimal declaration extraction covers multiple entries and skips comments', () => {
    const source = 'namespace DT_Tools.Features.Sample { // [PatchFeature] class Fake {}\\n' +
      '[PatchFeature("sample")] class First {}\\n[PatchFeature] public class Second {} }';
    deepStrictEqual(declarations(source.replaceAll('\\n', '\n'), 'src/Features/Sample/Feature.cs', 'feature').map(x => x.symbol),
      ['DT_Tools.Features.Sample.First', 'DT_Tools.Features.Sample.Second']);
    equal(declarations('namespace X { abstract class A : ICommand {} sealed class B : ICommand {} }', 'src/Commands/Sample.cs', 'command').length, 1);
  });
}
