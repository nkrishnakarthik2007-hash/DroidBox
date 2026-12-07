# NKK DroidBox — SaaS Product Blueprint

Status: early development foundation. Supabase database, authenticated device-registration API, static web-console prototype and optional Windows account/metadata-sync source are implemented; live sign-in acceptance, entitlements, billing and production deployment remain outstanding.
Created: 2026-12-06
Working branch: `feature/nkk-saas-product-foundation-clean` (PR #19; draft, not merged)

## 1. Product definition

NKK DroidBox is a **desktop-first Android-on-Windows product with a cloud account and subscription layer**.

The Windows desktop application remains responsible for installing, managing and running Android packages locally through the existing Lunaria-based runtime. NKK Cloud provides identity, entitlements, device management, account settings and optional synchronisation.

This is deliberately not a cloud Android emulator in the first release. Streaming Android desktops from servers would add GPU infrastructure, session isolation, bandwidth, latency and per-user compute costs before the core product has proven demand.

### Product components

| Component | Responsibility | Initial hosting |
|---|---|---|
| DroidBox Desktop | Windows launcher, local APK library, local runtime and updates | User's Windows PC |
| NKK Cloud API | Authentication handoff, device registration, licensing, entitlements and sync metadata | Managed cloud |
| DroidBox Web Console | Account, plan, devices, sessions, security and billing settings | Web |
| NKK Admin Console | Support tools, plan management, service health and abuse review | Restricted web |
| NKK Runtime | Android compatibility, graphics, input, storage and app lifecycle | Local Windows process |

## 2. Core product principles

1. **Local execution by default.** APKs, app-private data, runtime files and caches stay on the user's PC.
2. **Cloud is optional for running apps.** A temporary network outage must not immediately stop a legitimately activated desktop installation.
3. **No silent uploads.** Do not upload APKs, app data, logs, screenshots, file names or device contents. Diagnostics sharing must be an explicit user action.
4. **Least-privilege device registration.** Store only the minimum device metadata needed for account security and licence enforcement.
5. **Honest compatibility.** Cloud subscriptions must not imply that every Android app works, and DroidBox must not be marketed as a security sandbox.
6. **Preserve upstream obligations.** Keep Lunaria's MPL-2.0 licence, copyright and notices, and publish applicable modifications.
7. **Lightweight desktop.** Cloud account features must not add a heavyweight background service or continuously running sync process.

## 3. First SaaS release scope

### User-facing capabilities

- Create an NKK account and sign in securely.
- View the current plan and entitlement status.
- Register and name a limited number of Windows devices.
- View last-seen time and revoke a lost or retired device.
- Activate the desktop app and refresh its signed entitlement.
- Manage subscription and billing through a hosted billing portal.
- Optionally synchronise user preferences and non-sensitive library metadata.
- Continue launching already-installed local apps during a short, clearly documented offline grace period.

### Explicitly out of scope for v1

- Running Android apps on NKK cloud servers.
- Uploading or backing up APKs, app-private data or Android account credentials.
- Remote control of a user's Windows desktop.
- Bundling proprietary Google Play Services or Google Play Store packages.
- Claiming universal Android compatibility or sandbox-grade protection.
- Social feeds, public app sharing, an app marketplace operated by NKK, or remote game streaming.

## 4. Proposed service architecture

```text
DroidBox Desktop (Windows / WPF)
  |-- Local APK library and local NKK Runtime
  |-- Sign-in through system browser (OIDC)
  |-- Device registration and signed entitlement
  |-- Optional settings/library-metadata sync
  |
  v
NKK Cloud API
  |-- Identity integration
  |-- Workspace and device service
  |-- Entitlement/licence service
  |-- Subscription webhook handler
  |-- Sync metadata service
  |-- Audit and abuse controls
  |
  +--> PostgreSQL database
  +--> Billing provider
  +--> Email/notification provider

DroidBox Web Console
  |-- Account and plan
  |-- Registered devices
  |-- Billing portal
  |-- Privacy and sync controls

NKK Admin Console (restricted)
  |-- Support lookup (minimal metadata)
  |-- Plan and service health
  |-- Abuse/security audit
```

### Provider strategy

Keep identity, billing, email and hosting behind small interfaces. Select the production providers only after checking India availability, fees, tax/invoice support, data residency needs and account ownership.

A managed PostgreSQL service is appropriate for the first release. The API must enforce tenant/workspace ownership on every query; database row-level security should provide a second isolation layer where supported.

Do not put service-role keys, billing secrets, signing private keys or database credentials in the desktop application or public repository.

## 5. Initial data model

| Entity | Important fields | Notes |
|---|---|---|
| users | id, email, created_at | Identity provider remains source of authentication |
| workspaces | id, owner_user_id, name, created_at | Personal workspace first; team support later |
| memberships | workspace_id, user_id, role | Enables future team plans |
| plans | id, code, limits, features | Server-controlled entitlements |
| subscriptions | id, workspace_id, provider, provider_customer_id, status, period_end | Updated only from verified billing events |
| devices | id, workspace_id, device_public_key, display_name, platform, app_version, last_seen_at, revoked_at | Do not collect serial numbers or personal files |
| entitlements | id, workspace_id, plan_code, features, expires_at, token_version | Source for signed activation grants |
| sync_items | id, workspace_id, item_type, payload_version, updated_at | Allowlisted preferences/metadata only; never APK bytes or app data |
| audit_events | id, workspace_id, actor_id, event_type, created_at | Security-relevant events; minimise payload |

All tenant-owned records must carry a workspace identifier and be checked against the authenticated principal. Never trust a workspace ID supplied by the client without authorisation.

### First deployed database foundation (2026-12-06)

The first NKK-controlled Supabase development project is provisioned in Mumbai (ap-south-1):

- Project: `nkk-droidbox-cloud`
- Project reference: `tidusbmdistrensvszep`
- Initial tables: `profiles`, `devices`, `app_library`, `user_preferences`
- All four tables have Row Level Security enabled; anonymous table privileges are revoked and authenticated-role grants are explicit.
- Policies scope account rows to `auth.uid()`. App-library device references enforce matching device ownership through a composite foreign key.
- Profile creation and `updated_at` triggers are installed. The trigger functions are not directly executable by client roles.
- The authenticated `register-device` Edge Function is deployed with JWT verification enabled. It validates the caller's session and writes with the caller's JWT so RLS remains in force.
- The WPF desktop includes a PKCE magic-link account client and DPAPI-protected session storage. The local web-console prototype supports account sign-in, device listing/removal and sync preferences.
- App metadata sync is opt-in and manual. Only allowlisted package/display/version metadata is sent; APK binaries, local paths, icons and Android app-private data are excluded.
- Security Advisor returned no findings at the time of review. The foreign-key index is part of the initial schema; its usefulness should be reassessed after representative traffic exists.

This remains an account-scoped development foundation, not the full workspace/membership, subscription, entitlement or audit model described above. Supabase Auth redirect allow-list and trusted SMTP delivery still require configuration, and no real signed-in desktop/web acceptance run has been completed. No billing integration, signed entitlement issuance or device-key proof-of-possession is implemented. Keep this environment as the development backend; provision a separate production project before public launch.

## 6. Desktop activation and offline behaviour

1. The user chooses **Sign in** in DroidBox.
2. DroidBox opens the system browser for an OAuth/OIDC authorisation-code flow with PKCE.
3. The desktop receives a short-lived authorisation result through a loopback callback using PKCE.
4. Current prototype: the desktop stores a random per-installation registration identifier using Windows DPAPI. This is an identifier, not a cryptographic device key pair and not an entitlement-signing key. A future activation design must replace or extend it with a device key pair and proof-of-possession protocol before paid entitlements are issued.
5. The future API checks the account, plan, device limit and abuse controls. These checks are not yet implemented.
6. The API issues a short-lived, signed entitlement containing a workspace subject, device-key binding, feature set, issue time, expiry and token version.
7. DroidBox verifies the signature locally before enabling paid features.
8. The desktop refreshes the entitlement periodically. A proposed initial offline grace window is seven days, subject to product/legal review and abuse testing.
9. When a device is revoked, the API refuses future refreshes. The desktop applies the revocation on its next successful connection.

The signing private key must exist only in a protected server-side secret store. The desktop contains only the public verification key. Do not use a shared API secret embedded in the executable.

## 7. Security, privacy and reliability requirements

- HTTPS for every cloud connection.
- OIDC authorisation-code flow with PKCE; no password collection by the desktop app.
- Device-bound signed entitlements and key rotation support.
- Rate limits on sign-in, registration, activation and refresh endpoints.
- Verified billing webhooks with replay protection and idempotency.
- Tenant isolation in API code and database policies.
- Secrets stored in the hosting provider's secret manager.
- Minimal audit events; never log access tokens, refresh tokens or billing secrets.
- Explicit consent before optional sync or diagnostics upload.
- Export and account deletion workflow, subject to legally required billing records.
- Backups, restore tests, health checks and incident response before paid public launch.
- A clear status page and a support route that does not require uploading private APKs.

## 8. Plans and monetisation

Do not hard-code prices or limits in the Windows application. The server owns plan definitions and entitlements.

Initial plan concepts (not final pricing):

| Plan | Intended audience | Candidate limits |
|---|---|---|
| Free | Individual evaluation | Basic desktop features, one registered device, limited cloud settings sync |
| Plus | Individual daily use | More devices, cloud settings sync, priority compatibility reports |
| Pro | Developers and power users | Advanced diagnostics, multiple profiles and expanded device allowance |
| Team | Small teams | Shared workspace, seat management and centralised device administration |

Paid features must be valuable cloud/account features, not artificial restrictions on locally owned files or already-installed apps. Do not promise that a paid plan fixes Android compatibility issues.

## 9. Delivery roadmap and acceptance gates

### Phase 0 — Product foundation (documented)

- Record the product boundary and local-first SaaS architecture.
- Define security and privacy requirements.
- Keep existing runtime and stable release untouched.

**Status:** product boundary and initial architecture are documented.

### Phase 1 — Cloud foundation (in progress)

- Provision the development project and apply the account-scoped schema.
- Add automatic profile creation and timestamp triggers.
- Deploy authenticated device registration.
- Add the static web-console prototype and Windows account integration.
- Add optional, manual app-metadata sync with explicit consent.
- Configure the Auth redirect URL and trusted email delivery; run live sign-in/device/sync acceptance tests (not yet completed).
- Implement workspace, membership, plan, subscription and entitlement APIs in a separate reviewed step.
- Add automated tenant-isolation and authorisation tests for the future workspace and entitlement model.

**Gate:** no paid activation or public launch until API security tests, signed entitlement design and tenant-isolation tests pass.

### Phase 2 — Web Console (prototype started)

- Sign-in, account overview and registered device list.
- Device removal (deletes the registration row; it is not yet a licence revocation mechanism).
- Privacy and sync controls.
- Next: plan display, device rename/revoke semantics and hosted billing portal integration.

**Gate:** verify that one account cannot read or modify another account's records.

### Phase 3 — Desktop integration (account prototype started)

- Sign-in handoff, DPAPI-protected session storage and registration identifier are implemented in source.
- Next: device key generation/proof-of-possession, activation API and signed entitlement verification/refresh.
- Offline grace and clear expired/revoked states.
- Keep the runtime launch path working when the cloud is unavailable within the documented grace policy.

**Gate:** test fresh install, upgrade, offline start, expired plan, revoked device, clock tampering and token/key rotation.

### Phase 4 — Paid beta

- Billing checkout and verified webhooks.
- Support and refund process.
- Usage/health metrics with privacy controls.
- Terms, privacy notice, cancellation and deletion workflows.
- Security review and production monitoring.

**Gate:** no paid launch until billing reconciliation, backup restore, tenant isolation and incident response are tested.

### Phase 5 — Future options

Only consider remote Android execution, cloud backups or team app catalogues after user demand, licensing, security, infrastructure costs and unit economics are proven.

## 10. What must be measured

- Desktop idle and active RAM/CPU.
- Runtime startup time and app launch time.
- Cloud API availability and p95 latency.
- Activation/refresh success rate.
- Device revocation propagation.
- Subscription conversion, cancellation and support burden.
- Cost per active subscriber and gross margin.

The installer size is not the primary performance target. Measure memory and CPU on the user's actual Windows hardware before making lightweight claims.

## 11. Current implementation status

- Product architecture and local-first SaaS boundaries are documented.
- Initial NKK-controlled Supabase development project is provisioned; see the database foundation in section 5.
- Four account-scoped tables are deployed with RLS, authenticated-only grants and ownership policies.
- One authenticated device-registration Edge Function is deployed; device-count limits and signed entitlements are not yet enforced.
- Database verification confirmed RLS enabled on every table, authenticated read/write access, no anonymous SELECT access, and zero Security Advisor findings.
- The authenticated `register-device` Edge Function is deployed with JWT verification enabled and its source is tracked at `supabase/functions/register-device/index.ts`. It validates the caller's session and writes using the caller's JWT so database RLS remains in force. A signed-in end-to-end smoke test is still pending.
- A reproducible Windows x64 Lunaria source build passed on PR commit `85c8b91b754477b09a8b0a775b067232505d13e8`; the ZIP integrity check passed and the native Windows sample-app smoke test reached EGL initialisation, Android Activity `onResume()`, guest UI parsing and non-black frame capture. This verifies basic startup/rendering only, not broad app compatibility or input/storage behaviour. The optional `luna-browser` component is intentionally absent from Windows distributions because the pinned upstream Makefile states that it has no Windows port. WebView content therefore depends on an installed Chrome/Chromium browser.
- A responsive static web-console prototype is added under `web-console/`: email OTP/PKCE sign-in, device listing/removal, and explicit opt-in for app metadata sync. It is not deployed; local setup and Auth redirect/SMTP requirements are documented.
- The WPF desktop now has a Cloud Account window and a native PKCE email magic-link client. It stores session tokens and the random installation key using Windows DPAPI, then calls the authenticated device-registration endpoint. Users can explicitly enable/save a preference and manually sync inspected app metadata (package name, display name, version name and version code). APK binaries, file paths, icons and Android app-private data are excluded. Automatic background sync is not implemented. This is development-only pending a live signed-in test and Auth redirect/SMTP configuration.
- Existing WPF desktop and experimental local runtime remain the product foundation.
- The same PR commit passed the native Windows runtime smoke test and produced a Velopack installer preview (`NKK.DroidBox-win-Setup.exe`, version `0.1.337`) plus the Windows update feed. The installer artifact is a CI preview only; it was not published as a GitHub Release, and it has not been manually installed and exercised on a user's PC.
- The existing stable release and draft runtime PR are not merged or changed by this work.
- Before public launch, create a separate production project, configure Auth and secrets, add tenant-isolation tests, and complete backup/restore and billing/security reviews.
