import { createClient } from "https://esm.sh/@supabase/supabase-js@2.95.0";

const $ = (id) => document.getElementById(id);
const config = window.DROIDBOX_CLOUD_CONFIG ?? {};
const configured =
  typeof config.supabaseUrl === "string" &&
  config.supabaseUrl.startsWith("https://") &&
  typeof config.publishableKey === "string" &&
  config.publishableKey.startsWith("sb_publishable_") &&
  !config.publishableKey.includes("REPLACE_ME");

const supabase = configured
  ? createClient(config.supabaseUrl, config.publishableKey, {
      auth: { flowType: "pkce", autoRefreshToken: true, persistSession: true, detectSessionInUrl: true },
    })
  : null;

const previewDevices = [
  { id: "preview-1", device_name: "DROIDBOX-DESKTOP", platform: "windows", app_version: "0.1.112", last_seen_at: "2026-12-06T12:20:00Z" },
  { id: "preview-2", device_name: "KARTHIK-LAPTOP", platform: "windows", app_version: "0.1.108", last_seen_at: "2026-12-05T18:45:00Z" },
];
const previewApps = [
  { id: "p1", display_name: "Example Notes", package_name: "com.example.notes", version_name: "2.4.1" },
  { id: "p2", display_name: "Music Player", package_name: "com.example.music", version_name: "1.8.0" },
  { id: "p3", display_name: "Photo Gallery", package_name: "com.example.gallery", version_name: "5.2.0" },
];

let session = null;
let preferences = { app_metadata_sync_enabled: false };
let devices = [];
let apps = [];

function setText(id, value) {
  $(id).textContent = value;
}

function formatTime(value) {
  if (!value) return "Not yet seen";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "Unknown";
  return new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" }).format(date);
}

function renderDevices() {
  const host = $("device-list");
  host.replaceChildren();
  if (!devices.length) {
    const empty = document.createElement("div");
    empty.className = "empty";
    const strong = document.createElement("strong");
    strong.textContent = "No devices registered yet";
    empty.append(strong, document.createTextNode("Sign in to your DroidBox desktop app to connect a Windows installation."));
    host.append(empty);
    return;
  }
  for (const device of devices) {
    const row = document.createElement("div");
    row.className = "device";
    const icon = document.createElement("div");
    icon.className = "device-icon";
    icon.textContent = "▣";
    const details = document.createElement("div");
    const name = document.createElement("div");
    name.className = "device-name";
    name.textContent = device.device_name || "Windows device";
    const meta = document.createElement("div");
    meta.className = "device-meta";
    meta.textContent = `${device.platform ?? "windows"} · ${device.app_version || "Version not reported"} · Last seen ${formatTime(device.last_seen_at)}`;
    details.append(name, meta);
    row.append(icon, details);
    if (session) {
      const remove = document.createElement("button");
      remove.className = "btn";
      remove.type = "button";
      remove.textContent = "Remove";
      remove.addEventListener("click", () => removeDevice(device));
      row.append(remove);
    } else {
      const badge = document.createElement("span");
      badge.className = "device-state";
      badge.textContent = "Preview";
      row.append(badge);
    }
    host.append(row);
  }
}

function renderApps() {
  const host = $("app-list");
  host.replaceChildren();
  if (!preferences.app_metadata_sync_enabled) {
    const empty = document.createElement("div");
    empty.className = "empty";
    const strong = document.createElement("strong");
    strong.textContent = "App metadata sync is off";
    empty.append(strong, document.createTextNode("Enable it in Privacy & sync to share package names and version details. APK files and Android app data stay local."));
    host.append(empty);
    return;
  }
  if (!apps.length) {
    const empty = document.createElement("div");
    empty.className = "empty";
    const strong = document.createElement("strong");
    strong.textContent = "No app metadata synced";
    empty.append(strong, document.createTextNode("Your desktop app can add metadata after you enable sync."));
    host.append(empty);
    return;
  }
  for (const app of apps) {
    const row = document.createElement("div");
    row.className = "app-row";
    const logo = document.createElement("div");
    logo.className = "app-logo";
    logo.textContent = (app.display_name || app.package_name || "A").slice(0, 1).toUpperCase();
    const details = document.createElement("div");
    const name = document.createElement("div");
    name.className = "app-name";
    name.textContent = app.display_name || app.package_name;
    const packageName = document.createElement("div");
    packageName.className = "app-id";
    packageName.textContent = app.package_name;
    details.append(name, packageName);
    const version = document.createElement("span");
    version.className = "app-version";
    version.textContent = app.version_name || "—";
    row.append(logo, details, version);
    host.append(row);
  }
}

function renderSync() {
  const enabled = preferences.app_metadata_sync_enabled === true;
  $("sync-toggle").setAttribute("aria-checked", String(enabled));
  setText("sync-state", enabled ? "On" : "Off");
  setText("app-count", enabled ? String(apps.length) : "—");
}

function showPreview() {
  $("preview-banner").classList.add("show");
  $("auth-action").textContent = "Configure account";
  $("auth-action").disabled = true;
  setText("connection-label", "Preview mode");
  setText("avatar", "D");
  devices = previewDevices;
  apps = previewApps;
  preferences = { app_metadata_sync_enabled: false };
  renderDevices();
  renderApps();
  renderSync();
  setText("device-count", String(devices.length));
}

function showSignedIn() {
  $("preview-banner").classList.remove("show");
  $("auth-action").textContent = "Sign out";
  $("auth-action").disabled = false;
  setText("connection-label", "Connected");
  setText("avatar", (session.user.email || "D").slice(0, 1).toUpperCase());
  $("auth-screen").classList.remove("show");
  $("dashboard").style.display = "block";
}

async function loadDashboard() {
  if (!supabase || !session) return;
  const [deviceResult, prefResult] = await Promise.all([
    supabase.from("devices").select("id,device_name,platform,app_version,last_seen_at,created_at").order("last_seen_at", { ascending: false }),
    supabase.from("user_preferences").select("preferences").eq("user_id", session.user.id).maybeSingle(),
  ]);
  if (deviceResult.error) throw deviceResult.error;
  if (prefResult.error) throw prefResult.error;
  devices = deviceResult.data ?? [];
  preferences = prefResult.data?.preferences ?? { app_metadata_sync_enabled: false };
  apps = [];
  if (preferences.app_metadata_sync_enabled === true) {
    const appResult = await supabase.from("app_library").select("id,display_name,package_name,version_name,source,updated_at").order("updated_at", { ascending: false });
    if (appResult.error) throw appResult.error;
    apps = appResult.data ?? [];
  }
  setText("device-count", String(devices.length));
  renderDevices();
  renderApps();
  renderSync();
}

async function removeDevice(device) {
  if (!supabase || !session || !window.confirm(`Remove ${device.device_name || "this device"} from your account? This also deletes the app metadata synced from this device. It does not uninstall apps or delete local files on the PC.`)) return;
  const { error } = await supabase.from("devices").delete().eq("id", device.id);
  if (error) {
    window.alert("Could not remove this device. Please try again.");
    return;
  }
  await loadDashboard();
}

async function toggleSync() {
  if (!supabase || !session) {
    window.alert("Connect a DroidBox account to change cloud sync settings.");
    return;
  }
  const next = preferences.app_metadata_sync_enabled !== true;
  const nextPreferences = { ...preferences, app_metadata_sync_enabled: next };
  const { error } = await supabase.from("user_preferences").upsert({
    user_id: session.user.id,
    preferences: nextPreferences,
    updated_at: new Date().toISOString(),
  });
  if (error) {
    window.alert("Your sync setting could not be saved.");
    return;
  }
  preferences = nextPreferences;
  await loadDashboard();
}

function showAuth() {
  if (!supabase) return;
  $("dashboard").style.display = "none";
  $("auth-screen").classList.add("show");
  $("auth-action").textContent = "Sign in";
  $("auth-action").disabled = false;
  $("back-dashboard").style.display = configured ? "none" : "inline-block";
}

async function boot() {
  if (!supabase) {
    showPreview();
    return;
  }
  $("preview-banner").classList.remove("show");
  $("auth-action").disabled = false;
  $("auth-action").textContent = "Sign in";
  setText("connection-label", "Not signed in");
  const { data, error } = await supabase.auth.getSession();
  if (error) {
    setText("auth-message", "Could not restore your session. Please sign in again.");
  }
  session = data?.session ?? null;
  if (session) {
    showSignedIn();
    try { await loadDashboard(); } catch { window.alert("Could not load your cloud data."); }
  } else {
    showAuth();
  }
  supabase.auth.onAuthStateChange((_event, nextSession) => {
    session = nextSession;
    if (session) {
      showSignedIn();
      // Defer data requests until after the Auth state-change callback has returned.
      window.setTimeout(() => {
        if (session) loadDashboard().catch(() => window.alert("Could not load your cloud data."));
      }, 0);
    } else {
      $("auth-screen").classList.add("show");
      $("dashboard").style.display = "none";
      $("auth-action").textContent = "Sign in";
      $("auth-action").disabled = false;
      setText("connection-label", "Not signed in");
    }
  });
}

$("auth-action").addEventListener("click", async () => {
  if (!supabase) return;
  if (session) {
    await supabase.auth.signOut();
    return;
  }
  showAuth();
});
$("back-dashboard").addEventListener("click", () => {
  $("auth-screen").classList.remove("show");
  $("dashboard").style.display = "block";
});
$("auth-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!supabase) return;
  const email = $("email").value.trim();
  setText("auth-message", "Sending your secure sign-in link…");
  const { error } = await supabase.auth.signInWithOtp({
    email,
    options: { emailRedirectTo: window.location.href.split("#")[0] },
  });
  setText("auth-message", error ? "Could not send the link. Check your email settings and try again." : "Check your inbox for your secure sign-in link.");
});
$("sync-toggle").addEventListener("click", toggleSync);
document.querySelectorAll("[data-scroll]").forEach((button) => {
  button.addEventListener("click", () => document.getElementById(button.dataset.scroll)?.scrollIntoView({ behavior: "smooth" }));
});

boot();
