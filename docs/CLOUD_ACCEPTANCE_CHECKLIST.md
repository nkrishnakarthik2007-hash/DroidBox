# DroidBox Cloud — Manual Acceptance Checklist

Status: prepared for development testing; **not yet executed with a real email account**.

This checklist covers the first cloud-connected desktop and web-console prototype. It is not a production security certification or a paid-release approval.

## 1. Configure the development Auth project

Supabase project: `nkk-droidbox-cloud` (`tidusbmdistrensvszep`, Mumbai).

In Supabase Dashboard → Authentication → URL Configuration:

- Add the Windows desktop callback exactly:
  `http://127.0.0.1:43761/auth/callback/`
- When testing the web console locally, also add:
  `http://localhost:4173`
- Keep the standard email confirmation template using `{{ .ConfirmationURL }}` for the current PKCE magic-link flow.
- Configure a trusted SMTP sender before sending test mail to external addresses. Do not put SMTP credentials in this repository.

For the local web console, follow [web-console/README.md](../web-console/README.md). Copy `config.example.js` to the ignored `config.js`; use the project's URL and publishable key only. Never use a secret/service-role key in the browser or desktop client.

## 2. Windows desktop sign-in

- [ ] Open the WPF app and select **Cloud account**.
- [ ] Enter an email address controlled by the tester and send a sign-in link.
- [ ] Open the link in a browser on the **same Windows PC** while the app is waiting.
- [ ] Confirm the browser returns to the loopback callback and displays the success page.
- [ ] Confirm the account email appears in the Cloud Account window.
- [ ] Confirm the current PC is registered once in the account's `devices` table.
- [ ] Close and reopen DroidBox; confirm the DPAPI-protected session is restored for the same Windows user.
- [ ] Sign out; confirm the account is disconnected but the local APK library, installed apps and runtime data remain available.
- [ ] Try a second sign-in after sign-out.

Expected behaviour: the cloud account is optional. Sign-in, SMTP or network failure must not block local APK inspection or launching.

## 3. Device registration

- [ ] Sign in on one Windows installation and register it.
- [ ] Use **Register this device** again; confirm the same installation updates its existing row rather than creating a duplicate.
- [ ] Change to a second account in a separate test environment; confirm it sees only its own devices.
- [ ] Remove a test device from the web console; confirm its registration row is removed.
- [ ] Confirm the web console does not claim that removing a row remotely uninstalls or disables the desktop software.

Important: current device removal is database-row deletion, not cryptographic revocation or signed-entitlement revocation. Do not treat it as a paid-license enforcement mechanism.

## 4. Explicit app-metadata sync

- [ ] Confirm the desktop preference is off for a new account.
- [ ] Inspect one or more local APKs and open **Cloud account**.
- [ ] Confirm the UI lists the inspected metadata that is ready to sync.
- [ ] Enable **Sync app library metadata** and save the preference.
- [ ] Confirm saving the preference alone does not upload anything.
- [ ] Press **Sync now** and confirm the expected number of metadata records appears in the account's app library.
- [ ] Verify the stored fields are limited to package name, display name, version name/code, source and account/device identifiers.
- [ ] Confirm APK binaries, original file paths, icons and Android app-private data are not uploaded.
- [ ] Turn sync off and save; confirm no further sync can be started until re-enabled.
- [ ] Confirm turning sync off does not silently delete already-synced rows.

## 5. Web-console account isolation

Use two separate test accounts, A and B.

- [ ] Sign in as A and confirm only A's devices/preferences/app metadata appear.
- [ ] Sign out and sign in as B; confirm A's rows are not visible.
- [ ] Enable sync as B; confirm this does not alter A's preference.
- [ ] Remove a device as B; confirm no device owned by A is affected.
- [ ] Sign out and confirm the dashboard returns to the sign-in screen.

The database-level rollback-safe test at [supabase/tests/cloud_rls_smoke_test.sql](../supabase/tests/cloud_rls_smoke_test.sql) already passed synthetic profile creation, owner access, cross-user device/app-library read isolation, metadata insertion and preference access. This manual test adds real Auth-session and browser/desktop coverage.

## 6. Local-first regression

- [ ] Start DroidBox while signed out and online.
- [ ] Start DroidBox while signed out and offline.
- [ ] Start DroidBox after a cloud request fails.
- [ ] Confirm local APK inspection and local runtime launch remain available in all three cases.
- [ ] Confirm no APK or Android app data is uploaded as a side effect of opening the Cloud Account window.

## 7. Evidence to record

For each test run, record:

- Test date and app commit/build version.
- Which steps passed or failed.
- Sanitised error text and relevant request status codes.
- Whether the test used account A or B (do not record email addresses).
- Whether any unexpected cloud row or upload appeared.

Never attach access tokens, refresh tokens, magic links, SMTP credentials, service-role keys, private signing keys, APK files or Android app-private data to test reports.

## 8. Release gate

Do not mark cloud integration production-ready until the checklist is executed successfully and separately reviewed. Paid subscriptions additionally require server-enforced plan limits, device-key proof-of-possession, signed entitlement issuance/verification, verified billing webhooks, rate limits, production secrets, backup/restore testing, account deletion/export flows and a security review.
