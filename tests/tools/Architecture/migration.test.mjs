import { deepStrictEqual, equal, ok, throws } from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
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

function validateLedger(entries, actual, modules, projectRoot) {
  const declared = entries.map(({ id, kind, source, symbol, line }) => ({ id, kind, source, symbol, line }));
  deepStrictEqual(declared, actual, 'ledger must list every original declaration exactly once');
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
function report(entries, prototypes) {
  const group = keyOf => {
    const rows = new Map();
    for (const entry of entries) {
      const key = keyOf(entry);
      if (!rows.has(key)) rows.set(key, []);
      rows.get(key).push(entry);
    }
    return Object.fromEntries([...rows].map(([key, rows]) => [key, counts(rows)]));
  };
  return { totals: counts(entries), prototypes, prototypeFailures: prototypes.filter(x => x.status === 'failed').length,
    byKind: group(x => x.kind), byDomain: group(x => x.domain),
    byLegacyModule: group(x => x.source.split('/').slice(1, 3).join('/')) };
}

if (process.argv.includes('--inventory')) {
  console.log(JSON.stringify(inventory(root)));
} else if (process.argv.includes('--report')) {
  const ledger = JSON.parse(read(join(root, 'foundation', 'migration.json')));
  console.log(JSON.stringify(report(ledger.entries, ledger.prototypes ?? []), null, 2));
} else {
  const ledger = JSON.parse(read(join(root, 'foundation', 'migration.json')));
  test('inventory covers every old declaration and verifies migrated targets', () => {
    equal(ledger.baseline.commit, 'becbb39fabdc8233585a700fb410099280e20a34');
    equal(ledger.baseline.tree, '5f5f43bbb1a91692b5eecd1631fbee8013a66cdc');
    validateLedger(ledger.entries, inventory(root), registeredModules(root), root);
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
    t.diagnostic(blocker.length ? 'MIGRATION NOT READY: ' + blocker.length + ' entries need work or semantic acceptance' :
      'All entries have dispositions; excluded entries were not migrated. Runtime validation is separate.');
    if (prototypeFailures) t.diagnostic(prototypeFailures + ' separate prototype failure(s), not counted as failed legacy entries');
    if (process.env.MIGRATION_READY === '1') {
      equal(blocker.length, 0, 'unresolved entries remain');
      equal(prototypeFailures, 0, 'prototype acceptance remains blocked');
    }
  });
  test('omissions and fake migrated targets fail; grouped target counts are distinct', () => {
    const row = { id: 'feature:X.Sample', kind: 'feature', source: 'src/Features/Sample/Feature.cs',
      line: 1, symbol: 'X.Sample' };
    const pending = { ...row, domain: 'unclassified', status: 'pending', semantic: 'not-reviewed',
      reason: 'not reviewed', verification: { build: 'not-run', tests: 'not-run', runtime: 'not-run' } };
    throws(() => validateLedger([], [row], new Map(), root), /every original declaration/);
    throws(() => validateLedger([{ ...pending, status: 'migrated' }], [row], new Map(), root), /target must be compiled/);
    const one = { ...pending, status: 'migrated', target: { id: 'Sample', coverage: 'full-declaration' } };
    equal(counts([one, { ...one, id: 'command:X.Other' }]).total, 2);
    equal(counts([one, { ...one, id: 'command:X.Other' }]).foundationModules, 1);
    equal(counts([one, { ...one, id: 'command:X.Other', target: { ...one.target, coverage: 'local-subset' } }]).foundationSubset, 1);
  });
  test('minimal declaration extraction covers multiple entries and skips comments', () => {
    const source = 'namespace DT_Tools.Features.Sample { // [PatchFeature] class Fake {}\\n' +
      '[PatchFeature("sample")] class First {}\\n[PatchFeature] public class Second {} }';
    deepStrictEqual(declarations(source.replaceAll('\\n', '\n'), 'src/Features/Sample/Feature.cs', 'feature').map(x => x.symbol),
      ['DT_Tools.Features.Sample.First', 'DT_Tools.Features.Sample.Second']);
    equal(declarations('namespace X { abstract class A : ICommand {} sealed class B : ICommand {} }', 'src/Commands/Sample.cs', 'command').length, 1);
  });
}
