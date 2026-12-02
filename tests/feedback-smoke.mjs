import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';

const html = fs.readFileSync(new URL('../feedback/index.html', import.meta.url), 'utf8');
assert.match(html, /for="reproduction"/);
assert.match(html, /for="public-consent"/);
assert.match(html, /type="checkbox" required/);
assert.match(html, /aria-live="polite"/);
assert.match(html, /does not read or upload logs, APKs, files, prompts or device details/);
assert.match(html, /public GitHub issue draft/);

const source = fs.readFileSync(new URL('../feedback/feedback.js', import.meta.url), 'utf8');
const elements = new Map([
  ['feedback', { addEventListener: (_name, callback) => { submit = callback; }, reportValidity: () => true }],
  ['form-status', { textContent: '' }],
  ['kind', { value: 'Bug report' }],
  ['version', { value: '0.1.112' }],
  ['windows', { value: 'Windows 11' }],
  ['details', { value: 'The app closes on launch.' }],
  ['reproduction', { value: '1. Open app\n2. Launch APK' }],
]);
let submit;
let navigated = '';
vm.runInNewContext(source, {
  document: { getElementById: (id) => elements.get(id) },
  URL,
  window: { location: { assign: (url) => { navigated = url; } } },
});

submit({ preventDefault() {} });
const parsed = new URL(navigated);
assert.equal(parsed.origin, 'https://github.com');
assert.equal(parsed.pathname, '/nkrishnakarthik2007-hash/DroidBox/issues/new');
assert.equal(parsed.searchParams.get('title'), '[Feedback] Bug report');
assert.match(parsed.searchParams.get('body'), /Steps to reproduce/);
assert.match(parsed.searchParams.get('body'), /No diagnostic files or logs were attached/);

console.log('DroidBox feedback form smoke tests passed.');
