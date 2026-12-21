// The scripts that draw on the page — the cursor, the light, the clapperboard, the filming notice and the
// covers over redacted data — are the .NET SDK's own files (src/core/Cueline/Browser), copied in at build time
// rather than rewritten, so a film from TypeScript looks like one from .NET.
const fs = require('node:fs');
const path = require('node:path');

const from = path.join(__dirname, '..', '..', '..', 'src', 'core', 'Cueline', 'Browser');
const to = path.join(__dirname, '..', 'dist', 'browser');

fs.mkdirSync(to, { recursive: true });

for (const name of ['cursor.js', 'look.js', 'slate.js', 'filming.js', 'redact.js']) {
  fs.copyFileSync(path.join(from, name), path.join(to, name));
}
