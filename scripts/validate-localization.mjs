#!/usr/bin/env node
// Validates Cinema's localization catalogs and their usage in C# code.
// Usage: node scripts/validate-localization.mjs
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const cinemaDir = path.resolve(scriptDir, '..', 'cinema');
const localizationDir = path.join(cinemaDir, 'Localization');
const baseLocale = 'en';

function fail(message) {
  console.error('FAIL: ' + message);
  process.exitCode = 1;
}

function readJson(file) {
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8'));
  } catch (e) {
    fail(`Invalid JSON in ${file}: ${e.message}`);
    return null;
  }
}

function placeholders(value) {
  return [...new Set([...value.matchAll(/\{([A-Za-z0-9_]+)\}/g)].map(m => m[1]))].sort();
}

if (!fs.existsSync(localizationDir)) {
  fail(`Localization directory not found: ${localizationDir}`);
  process.exit(1);
}

const localeDirs = fs.readdirSync(localizationDir, { withFileTypes: true })
  .filter(d => d.isDirectory())
  .map(d => d.name)
  .sort();

const baseFile = path.join(localizationDir, baseLocale, 'cinema.json');
if (!fs.existsSync(baseFile)) {
  fail(`Base locale file missing: ${baseFile}`);
  process.exit(1);
}
const base = readJson(baseFile);
const baseKeys = Object.keys(base).sort();
console.log(`Base locale: ${baseLocale} (${baseKeys.length} keys)`);
console.log(`Locales: ${localeDirs.join(', ')}`);

// 1. Key parity, empty values and placeholder parity for every locale.
for (const locale of localeDirs) {
  const file = path.join(localizationDir, locale, 'cinema.json');
  if (!fs.existsSync(file)) {
    fail(`Locale '${locale}' has no cinema.json`);
    continue;
  }
  const catalog = readJson(file);
  if (!catalog) continue;
  const keys = Object.keys(catalog).sort();

  for (const key of baseKeys) {
    if (!(key in catalog)) {
      fail(`[${locale}] missing key: ${key}`);
      continue;
    }
    if (typeof catalog[key] !== 'string' || !catalog[key].trim()) {
      fail(`[${locale}] empty value: ${key}`);
      continue;
    }
    const expected = placeholders(base[key] ?? '');
    const actual = placeholders(catalog[key]);
    if (expected.join(',') !== actual.join(',')) {
      fail(`[${locale}] placeholder mismatch in ${key}: expected {${expected.join('} {')}} got {${actual.join('} {')}}`);
    }
  }

  for (const key of keys) {
    if (!(key in base)) fail(`[${locale}] extra key not present in ${baseLocale}: ${key}`);
  }
  console.log(`  ${locale}: ${keys.length} keys, placeholder parity checked`);
}

// 2. Collect cinema.* keys referenced by C# code (string literals) and check them against the base catalog.
function collectCsFiles(dir) {
  const out = [];
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      if (entry.name === 'obj' || entry.name === 'bin' || entry.name === '.vs') continue;
      out.push(...collectCsFiles(full));
    } else if (entry.isFile() && entry.name.endsWith('.cs')) {
      out.push(full);
    }
  }
  return out;
}

const usedKeys = new Set();
const literalPattern = /"(cinema\.[a-z0-9_.]+)"/g;
const csFiles = collectCsFiles(path.join(cinemaDir, 'Code'));
for (const file of csFiles) {
  const text = fs.readFileSync(file, 'utf8');
  for (const match of text.matchAll(literalPattern)) {
    usedKeys.add(match[1]);
  }
}

for (const key of [...usedKeys].sort()) {
  if (!(key in base)) fail(`Code references unknown localization key: ${key}`);
}

const unusedKeys = baseKeys.filter(key => !usedKeys.has(key));
if (unusedKeys.length > 0) {
  console.warn(`Warning: ${unusedKeys.length} key(s) in ${baseLocale} are not referenced by C# string literals (check dynamic usage):`);
  for (const key of unusedKeys) console.warn('  ' + key);
}

if (!process.exitCode) {
  console.log(`OK: ${localeDirs.length} locales, ${baseKeys.length} keys, ${usedKeys.size} referenced keys, no missing keys or placeholder mismatches.`);
}
