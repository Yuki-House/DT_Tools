import { deepStrictEqual, match } from 'node:assert/strict';
import test from 'node:test';
import { check } from './verify.mjs';

const ns = 'DT_Tools.Features.ChatHistory';
const feature = 'namespace ' + ns + '; [PatchFeature("demo")] class Demo {}';
const files = (more = {}) => new Map(Object.entries({ 'Feature.cs': feature, ...more }));

test('minimal module needs only its entry', () => deepStrictEqual(check(files()), []));
test('additional feature registration is rejected', () => {
  match(check(files({ 'Other.cs': feature })).join('\n'), /Other\.cs: only/);
  match(check(files({ 'Feature.cs': feature + ' [PatchFeature] class Another {}' })).join('\n'), /exactly one/);
});
test('hook has the namespace of the registered feature', () => {
  const hook = ' { [HarmonyPatch] class Hook {} }';
  deepStrictEqual(check(files({ 'Patch.Record.cs': 'namespace ' + ns + hook })), []);
  match(check(files({ 'Patch.Record.cs': 'namespace Other' + hook })).join('\n'), /Patch\.Record\.cs: hook namespace/);
});
test('another feature and WebConsole imports point to the offending file', () => {
  for (const directive of ['using DT_Tools.Features.Other;', 'global using WC = global::DT_Tools.WebConsole.Api;',
    'using static DT_Tools.Features.Other.Remote;']) {
    match(check(files({ 'HistoryStore.cs': directive })).join('\n'), /HistoryStore\.cs: disallowed using/);
  }
  deepStrictEqual(check(files({ 'HistoryStore.cs': 'using ' + ns + '.Types; // using DT_Tools.WebConsole;' })), []);
});
test('ambiguous filename and nested duplicate entry are rejected', () => {
  match(check(files({ 'Logic.cs': '' })).join('\n'), /Logic\.cs: name the concrete/);
  match(check(files({ 'Nested/Feature.cs': '' })).join('\n'), /Nested\/Feature.cs: only/);
});
