import { deepStrictEqual, match } from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

const projectFile = 'DT_Tools.Foundation.csproj';
const foundation = fileURLToPath(new URL('../../../foundation/', import.meta.url));

// These checks enforce simple source/manifest conventions, not a C# or MSBuild
// dependency analysis. Aliases, implicit game types and reflection need review.
// Exact exceptions: the candidate consumes these pure production leaves, never a production project.
const sharedLeaves = new Map([
  ['Features/ChatHistory/HistoryBuffer.cs', ['Features/ChatHistory/HistoryStore.cs', 'HistoryBuffer']],
  ['Features/ChatHistory/HistoryCursor.cs', ['Features/ChatHistory/InputNavigation.cs', 'HistoryCursor']],
  ['Features/TabletQol/TabletSettingsDefaults.cs', ['Features/TabletQol/Binding.cs', 'Defaults']]
]);
function check(project, files, linked = new Map()) {
  const errors = [];
  const xml = project.replace(/<!--[\s\S]*?-->/g, '');
  const defaultCompile = [...xml.matchAll(/<EnableDefaultCompileItems>\s*([^<]+?)\s*<\/EnableDefaultCompileItems>/g)];
  if (defaultCompile.length !== 1 || defaultCompile[0][1] !== 'false' ||
      [...xml.matchAll(/<EnableDefaultCompileItems\b/g)].length !== 1)
    errors.push(projectFile + ': explicitly disable default compile items');
  if (/<(?:ProjectReference|Import)\b/.test(xml) || /<Reference\b[^>]*\bInclude\s*=\s*["']DT_Tools(?:["',])/.test(xml))
    errors.push(projectFile + ': foundation must build without imported projects');
  const compile = [...xml.matchAll(/<Compile\b([^>]+)>/g)].map(([, attrs]) => {
    const link = attrs.match(/^\s+Include\s*=\s*"\.\.\/src\/([^"]+)"\s+Link\s*=\s*"([^"]+)"\s*\/\s*$/);
    if (link && link[1] === link[2] && sharedLeaves.has(link[1]) && linked.has(link[1]) && !files.has(link[1])) return link[1];
    return attrs.match(/^\s+Include\s*=\s*"([^"]+)"\s*\/?\s*$/)?.[1];
  });
  if (compile.some(path => !path || !/^(?:\w+\/)*[\w.]+\.cs$/.test(path)) || new Set(compile).size !== compile.length)
    errors.push(projectFile + ': Compile Include paths must be unique, explicit, local or approved pure files');
  if ([...compile].sort().join('\n') !== [...files.keys(), ...linked.keys()].sort().join('\n'))
    errors.push(projectFile + ': Compile Include list must match source files');
  const composition = files.has('FeatureManifest.cs') ? 'FeatureManifest.cs' : 'Plugin.cs';
  for (const [path, source] of [...files, ...linked]) {
    let code = source.replace(/\/\/[^\n]*|\/\*[\s\S]*?\*\/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, ' ');
    const owner = path.match(/^Features\/(\w+)\//)?.[1];
    const fail = message => errors.push(path + ': ' + message);
    for (const [leaf, [consumer, alias]] of sharedLeaves) {
      const qualified = 'DT_Tools.' + leaf.slice(0, -3).replaceAll('/', '.');
      if (path === consumer && linked.has(leaf)) code = code.replace('using ' + alias + ' = ' + qualified + ';', '');
      if (path !== leaf || !linked.has(path)) continue;
      code = code.replace('namespace ' + qualified.slice(0, qualified.lastIndexOf('.')), '');
      if (/\busing\s+(?!System\.Collections\.Generic\s*;)|\b(?:HarmonyLib|HarmonyPatch|Steamworks|DT_Tools|BepInEx|UnityEngine|UnityEditor|System\.(?!Collections\.Generic))\b/.test(code))
        fail('shared leaf must not depend on a host, feature or native API');
      if (leaf.endsWith('/TabletSettingsDefaults.cs') &&
        code.replace(/internal\s+static\s+class\s+TabletSettingsDefaults\b|internal\s+const\s+(?:bool|string|int|float)\s+\w+\s*=\s*(?:true|false|-?\d+(?:\.\d+)?f?)?\s*;|[{}\s]/g, ''))
        fail('tablet defaults must contain only literal primitive constants');
    }
    if (/\bDT_Tools\.(?!Foundation\b)/.test(code) || /\busing\s+(?:\w+\s*=\s*)?(?:global::)?DT_Tools\s*;/.test(code))
      fail('dependency on old plugin');
    if (path !== composition) {
      for (const [, name] of code.matchAll(/\b(?:DT_Tools\.Foundation\.)?Features(?:\.(\w+))?/g)) {
        if (!owner || name !== owner) fail('dependency on another feature or feature namespace');
      }
    }
    const adapter = /^Features\/\w+\/(?:GameView|Patch)\.cs$/.test(path) ||
      /^Features\/TabletQol\/(?:ConfirmView|ScrollbarLease)\.cs$/.test(path);
    const config = path === 'Core/FeatureHost.cs' || path === 'FeatureManifest.cs' || /^Features\/\w+\/Binding\.cs$/.test(path);
    if (path !== 'Plugin.cs' && !adapter && /\b(?:UnityEngine|UnityEditor|Unity|TMPro|Steamworks|BaseUnityPlugin|MonoBehaviour|GameObject)\b/.test(code))
      fail('platform dependency outside Patch, GameView or plugin composition root');
    if (path !== 'Plugin.cs' && /\bBepInEx\b/.test(config ? code.replace(/\bBepInEx\.Configuration\b/g, '') : code))
      fail('BepInEx host dependency outside composition; only typed configuration is allowed in bindings');
    if (!/^Features\/\w+\/Patch\.cs$/.test(path) && /(?:^|[;{}\n])\s*(?:(?:private|public|internal|protected)\s+)?static\s+(?!readonly\b|class\b|partial\b)(?:[\w.<>?,\[\] ]+)\s+\w+\s*(?:;|=(?!=|>))/m.test(code))
      fail('mutable static field outside a module native hook');
    if ((path.startsWith('Core/') || path.endsWith('/PingDisplay.cs'))
        && /\b(?:HarmonyLib|HarmonyPatch|Harmony)\b/.test(code))
      fail('patch dependency in pure core/display');
  }
  return errors;
}

function readSources(dir, prefix = '', files = new Map()) {
  for (const entry of readdirSync(join(dir, prefix), { withFileTypes: true })) {
    const path = prefix + entry.name;
    if (entry.isDirectory() && !['bin', 'obj'].includes(entry.name)) readSources(dir, path + '/', files);
    else if (entry.isFile() && path.endsWith('.cs')) files.set(path, readFileSync(join(dir, path), 'utf8'));
  }
  return files;
}

test('foundation source respects independent compile and module boundaries', () => {
  const project = readFileSync(join(foundation, projectFile), 'utf8');
  const linked = new Map([...sharedLeaves.keys()].filter(path => project.includes('Include="../src/' + path + '"'))
    .map(path => [path, readFileSync(join(foundation, '../src', path), 'utf8')]));
  const errors = check(project, readSources(foundation), linked);
  deepStrictEqual(errors, [], errors.join('\n'));
});

const fixtures = new Map([
  ['Plugin.cs', 'using BepInEx; using DT_Tools.Foundation.Core;'],
  ['FeatureManifest.cs', 'using BepInEx.Configuration; using DT_Tools.Foundation.Features.Sample;'],
  ['Core/FeatureHost.cs', 'using BepInEx.Configuration; namespace DT_Tools.Foundation.Core {}'],
  ['Core/Registry.cs', 'using System; namespace DT_Tools.Foundation.Core {}'],
  ['Features/Sample/Feature.cs', 'namespace DT_Tools.Foundation.Features.Sample {}'],
  ['Features/Sample/GameView.cs', 'using UnityEngine; namespace DT_Tools.Foundation.Features.Sample {}'],
  ['Features/Sample/Patch.cs', 'using HarmonyLib; using UnityEngine; namespace DT_Tools.Foundation.Features.Sample {}'],
  ['Features/Sample/PingDisplay.cs', 'namespace DT_Tools.Foundation.Features.Sample {}'],
  ['Features/Sample/Binding.cs', 'using BepInEx.Configuration; namespace DT_Tools.Foundation.Features.Sample {}'],
  ['Features/TabletQol/ConfirmView.cs', 'using UnityEngine; namespace DT_Tools.Foundation.Features.TabletQol {}'],
  ['Features/TabletQol/ScrollbarLease.cs', 'using UnityEngine.UI; namespace DT_Tools.Foundation.Features.TabletQol {}']
]);
const manifest = '<Project><EnableDefaultCompileItems>false</EnableDefaultCompileItems>' +
  [...fixtures.keys()].map(path => '<Compile Include="' + path + '" />').join('') + '</Project>';

test('accept explicit local source includes and isolated feature', () => deepStrictEqual(check(manifest, fixtures), []));
test('reject wildcard, default compile, or linked legacy project', () => {
  for (const [xml, error] of [
    [manifest.replace('Core/Registry.cs', '**/*.cs'), /Compile Include paths/],
    [manifest.replace('>false<', '>true<'), /disable default compile/],
    [manifest.replace('</Project>', '<ProjectReference Include="../src/DT_Tools.csproj" /></Project>'), /imported projects/]
  ]) match(check(xml, fixtures).join('\n'), error);
});
test('reject cross-feature, old plugin, or platform dependencies outside adapter', () => {
  for (const [path, code, error] of [
    ['Features/Sample/Feature.cs', 'using Other = DT_Tools.Foundation.Features.Other;', /another feature/],
    ['Core/Registry.cs', 'DT_Tools.Foundation.Features.Sample.Feature f;', /another feature/],
    ['Core/Registry.cs', 'using BepInEx;', /host dependency/],
    ['Features/Sample/Binding.cs', 'using UnityEngine;', /platform dependency/],
    ['Features/TabletQol/ConfirmView.cs', 'using DT_Tools.Foundation.Features.Sample;', /another feature/],
    ['Features/Sample/Feature.cs', 'using UnityEngine;', /platform dependency/],
    ['Features/Sample/Binding.cs', 'using BepInEx.Logging;', /host dependency/],
    ['Core/FeatureHost.cs', 'using BepInEx;', /host dependency/],
    ['Plugin.cs', 'using DT_Tools.Foundation.Features.Sample;', /another feature/],
    ['Core/Registry.cs', 'class Registry { private static object Shared = new object(); }', /mutable static/],
    ['Features/Sample/Feature.cs', 'using UnityEngine;', /platform dependency/],
    ['Core/Registry.cs', 'using DT_Tools.Core;', /old plugin/],
    ['Features/Sample/PingDisplay.cs', 'using UnityEngine;', /platform dependency/]
  ]) match(check(manifest, new Map(fixtures).set(path, code)).join('\n'), error);
});

test('exact shared leaves reject project imports, unlisted links, and executable tablet defaults', () => {
  const path = 'Features/TabletQol/TabletSettingsDefaults.cs';
  const project = manifest.replace('</Project>', '<Compile Include="../src/' + path + '" Link="' + path + '" /></Project>');
  const code = 'namespace DT_Tools.Features.TabletQol { internal static class TabletSettingsDefaults { internal const bool Enabled = false; } }';
  const files = new Map([[path, code]]);
  deepStrictEqual(check(project, fixtures, files), []);
  match(check(project.replace('../src/', '../experiment/'), fixtures, files).join('\n'), /Compile Include/);
  match(check(project.replace('Link="Features/', 'Link="Other/'), fixtures, files).join('\n'), /Compile Include/);
  match(check(project, fixtures, new Map([[path, code.replace('const bool', 'readonly bool')]])).join('\n'), /literal primitive constants/);
});
