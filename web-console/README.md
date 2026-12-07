# DroidBox Cloud Console

A lightweight, static web-console starter for the NKK DroidBox cloud foundation.

## Preview

1. Copy `config.example.js` to `config.js`.
2. Leave the placeholder values in place to see the design preview with sample data.
3. From this folder, run `py -m http.server 4173` on Windows.
4. Open `http://localhost:4173`.

The preview is labelled and uses sample-only devices/apps. It does not connect to a backend until valid project settings are added.

## Connect the development backend

In `config.js`, set:

- `supabaseUrl`: `https://tidusbmdistrensvszep.supabase.co`
- `publishableKey`: the project's `sb_publishable_...` key from Supabase Project Settings → API Keys.

Never use a Supabase secret or service-role key in this file.

Add your local URL (for example `http://localhost:4173`) to Supabase Auth's allowed redirect URLs. The console uses email OTP / magic-link sign-in with PKCE. Configure a trusted SMTP provider before inviting external users; the default project email service is for development/testing only.

## Included capabilities

- Email OTP sign-in through Supabase Auth.
- Read the signed-in user's registered Windows devices.
- Remove a device record from the user's account. This also deletes app-library metadata linked to that device through the database cascade; it does not uninstall apps or delete local files on the PC.
- Opt in to app-library metadata sync.
- Read app metadata only when sync is enabled.

All data operations use the signed-in user's session and are protected by database RLS. APK binaries, local file paths and Android app-private data are never uploaded by this console.

## Current limitations

- No subscription checkout, plan enforcement, signed entitlements, team workspaces or admin console.
- Device removal deletes the account's registration row and its linked cloud app-metadata rows. It does not uninstall local apps or remotely disable the PC; server-side licence revocation is not implemented yet.
- A live signed-in browser test is pending Auth redirect and SMTP configuration.
