# DroidBox Cloud Backend

This folder contains the first Supabase Edge Function and generated database types for the NKK DroidBox cloud foundation.

## Development project

- Project: `nkk-droidbox-cloud`
- Region: `ap-south-1` (Mumbai)
- Project reference: `tidusbmdistrensvszep`
- Project URL: `https://tidusbmdistrensvszep.supabase.co`

This is a development environment. Create a separate production project before public launch. Never commit secret keys, service-role keys, database passwords, signing private keys or user tokens.

## Current database

The deployed account-scoped schema contains:

- `profiles` — private profile fields.
- `devices` — registered Windows installations.
- `app_library` — app package metadata only; no APK files or Android app data.
- `user_preferences` — optional settings-sync payload.

Every table has RLS enabled. Policies scope rows to the authenticated user's `auth.uid()`. Anonymous table privileges are revoked; authenticated users have the table privileges needed for their own rows. Device references in `app_library` are constrained to a device owned by the same user.

The deployed Auth triggers automatically create a private profile row after signup and maintain `updated_at` on mutable metadata tables. The signup trigger uses a narrowly scoped `SECURITY DEFINER` function with an empty `search_path`; direct execution privileges are revoked from client roles.

A rollback-safe RLS smoke test is tracked at [tests/cloud_rls_smoke_test.sql](./tests/cloud_rls_smoke_test.sql). It was executed against the development project using synthetic Auth users and a transaction rollback. It passed profile auto-creation, owner device access, cross-user device and app-library isolation, app-metadata insertion and sync-preference access; all test rows were rolled back. Run it from the Supabase SQL Editor as the project owner when rechecking the schema.

The Supabase migration ledger currently reports:

- `20261206155035_droidbox_cloud_foundation`
- `20261206155049_index_device_owner_reference`
- `20261206155101_restrict_cloud_tables_to_authenticated`
- `20261206155512_auth_profile_and_updated_at_triggers`

The TypeScript schema is generated from the deployed database in [types/database.types.ts](./types/database.types.ts). The corresponding SQL migrations are tracked in [migrations/](./migrations/).

## Device registration endpoint

Deployed function: `register-device`

```http
POST /functions/v1/register-device
Authorization: Bearer <Supabase access token>
apikey: <Supabase publishable key>
Content-Type: application/json
```

Request body:

```json
{
  "device_key": "<stable random installation identifier>",
  "device_name": "MY-WINDOWS-PC",
  "app_version": "0.1.0"
}
```

- The gateway requires a valid JWT (`verify_jwt = true`).
- The function validates the session against Supabase Auth.
- The user ID is derived from the verified session, never from request input.
- Database writes use the caller's access token, so RLS remains enforced.
- Re-registering the same `device_key` updates the existing device record.
- The device key should be randomly generated per installation and protected locally (for example with Windows DPAPI). It is an installation identifier, not the future entitlement-signing key.

The function currently does not enforce plan-based device limits. That must be added with the server-controlled plan/entitlement model rather than hard-coding a limit in the desktop client.

## Verification status

- Database table listing confirms all four tables exist and RLS is enabled.
- SQL privilege checks confirm `anon` cannot SELECT and `authenticated` can read/write.
- Supabase Security Advisor currently reports no findings.
- Edge Function deployment status is `ACTIVE` with JWT verification enabled.
- A live signed-in function request has not yet been smoke-tested because no test account has been created.

## Manual acceptance testing

Follow [the cloud acceptance checklist](../docs/CLOUD_ACCEPTANCE_CHECKLIST.md) to configure the development Auth project and test desktop sign-in, device registration, explicit metadata sync, account isolation and local-first behaviour. These real-account/browser tests are still pending.

## Windows desktop account connection

The WPF application now includes a **Cloud account** window and a native Supabase Auth client.

Before testing sign-in, open Supabase Dashboard → Authentication → URL Configuration and add this exact redirect URL:

```
http://127.0.0.1:43761/auth/callback/
```

Keep the default Supabase magic-link confirmation URL template (the template using `{{ .ConfirmationURL }}`) so the browser returns to the configured callback with the PKCE authorization code. Configure a trusted SMTP provider before sending sign-in emails to real users; the default email sender is for development/testing.

Sign-in steps:

1. Open DroidBox → Cloud account.
2. Enter your email and choose **Send sign-in link**.
3. Open the email link in a browser on the same Windows PC.
4. The browser returns to the local DroidBox callback, and the app exchanges the one-time code using its in-memory PKCE verifier.
5. DroidBox registers this Windows installation using the authenticated `register-device` Edge Function.

The desktop client stores its refresh/access tokens and random installation key in a DPAPI-protected file under `%LOCALAPPDATA%\\DroidBox\\cloud-session.bin`, scoped to the current Windows user. Only the public publishable key is embedded in the application. The fixed callback listener binds to loopback only and runs for at most five minutes per sign-in attempt.

This first integration is development-only. The Windows account window supports explicit opt-in and manual sync of inspected app-library metadata (package name, display name, version name and version code). It never uploads APK binaries, local file paths, icons or Android app-private data. Automatic background sync on import, device-plan limits, signed entitlements and runtime gating are not implemented. Local Android app execution remains independent of sign-in and network availability.
