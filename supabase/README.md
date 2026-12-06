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

The Supabase migration ledger currently reports:

- `20261206155035_droidbox_cloud_foundation`
- `20261206155049_index_device_owner_reference`
- `20261206155101_restrict_cloud_tables_to_authenticated`

The TypeScript schema is generated from the deployed database in [types/database.types.ts](./types/database.types.ts). Before treating this backend as reproducible from a clean environment, pull/export the hosted migration SQL into the repository using the Supabase CLI and review it.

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
