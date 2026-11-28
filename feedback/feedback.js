const form = document.getElementById('feedback');
const status = document.getElementById('form-status');

form.addEventListener('submit', (event) => {
  event.preventDefault();
  if (!form.reportValidity()) return;

  const value = (id) => document.getElementById(id).value.trim();
  const title = '[Feedback] ' + value('kind');
  const body = [
    '### Feedback type',
    value('kind'),
    '### DroidBox version',
    value('version') || 'Not specified',
    '### Windows version',
    value('windows') || 'Not specified',
    '### What happened?',
    value('details'),
    '### Steps to reproduce',
    value('reproduction') || 'Not provided',
    '---',
    'Submitted through the DroidBox feedback page. No diagnostic files or logs were attached.',
  ].join('\n\n');

  const url = new URL('https://github.com/nkrishnakarthik2007-hash/DroidBox/issues/new');
  url.searchParams.set('title', title);
  url.searchParams.set('body', body);
  window.location.assign(url.toString());
});
