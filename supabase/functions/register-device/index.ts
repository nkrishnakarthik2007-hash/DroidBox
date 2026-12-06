const corsHeaders = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
  "Vary": "Origin",
};

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { ...corsHeaders, "Content-Type": "application/json; charset=utf-8" },
  });
}

Deno.serve(async (req: Request) => {
  if (req.method === "OPTIONS") return new Response("ok", { headers: corsHeaders });
  if (req.method !== "POST") return json({ error: "Method not allowed" }, 405);

  const authorization = req.headers.get("Authorization");
  if (!authorization?.startsWith("Bearer ") || authorization.length < 20) {
    return json({ error: "Authentication required" }, 401);
  }

  const supabaseUrl = Deno.env.get("SUPABASE_URL");
  const keyMapRaw = Deno.env.get("SUPABASE_PUBLISHABLE_KEYS");
  let publishableKey = "";
  try {
    const keyMap = JSON.parse(keyMapRaw ?? "{}");
    const defaultKeyEnvName = keyMap.default;
    if (typeof defaultKeyEnvName === "string") {
      publishableKey = Deno.env.get(defaultKeyEnvName) ?? "";
    }
  } catch {
    return json({ error: "Cloud configuration unavailable" }, 503);
  }
  if (!supabaseUrl || !publishableKey) {
    return json({ error: "Cloud configuration unavailable" }, 503);
  }

  let rawBody: string;
  try {
    rawBody = await req.text();
    if (rawBody.length > 8192) return json({ error: "Request too large" }, 413);
  } catch {
    return json({ error: "Invalid request body" }, 400);
  }

  let body: Record<string, unknown>;
  try {
    const parsed: unknown = JSON.parse(rawBody);
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
      return json({ error: "Expected a JSON object" }, 400);
    }
    body = parsed as Record<string, unknown>;
  } catch {
    return json({ error: "Invalid JSON" }, 400);
  }

  const deviceKey = typeof body.device_key === "string" ? body.device_key.trim() : "";
  const deviceName = typeof body.device_name === "string" ? body.device_name.trim() : "";
  const appVersion = typeof body.app_version === "string" ? body.app_version.trim() : null;

  if (deviceKey.length < 16 || deviceKey.length > 128) {
    return json({ error: "device_key must contain 16 to 128 characters" }, 400);
  }
  if (deviceName.length < 1 || deviceName.length > 100) {
    return json({ error: "device_name must contain 1 to 100 characters" }, 400);
  }
  if (appVersion !== null && appVersion.length > 64) {
    return json({ error: "app_version must be at most 64 characters" }, 400);
  }

  const userResponse = await fetch(`${supabaseUrl}/auth/v1/user`, {
    headers: { apikey: publishableKey, Authorization: authorization },
  });
  if (!userResponse.ok) return json({ error: "Invalid or expired session" }, 401);

  const user = await userResponse.json();
  if (!user || typeof user.id !== "string") {
    return json({ error: "Invalid or expired session" }, 401);
  }

  const saveResponse = await fetch(
    `${supabaseUrl}/rest/v1/devices?on_conflict=user_id%2Cdevice_key`,
    {
      method: "POST",
      headers: {
        apikey: publishableKey,
        Authorization: authorization,
        "Content-Type": "application/json",
        Prefer: "resolution=merge-duplicates,return=representation",
      },
      body: JSON.stringify({
        user_id: user.id,
        device_key: deviceKey,
        device_name: deviceName,
        platform: "windows",
        app_version: appVersion,
        last_seen_at: new Date().toISOString(),
      }),
    },
  );

  if (!saveResponse.ok) {
    const details = await saveResponse.text();
    console.error("Device registration failed", saveResponse.status, details.slice(0, 500));
    return json({ error: "Could not register device" }, saveResponse.status >= 500 ? 503 : 400);
  }

  const rows = await saveResponse.json();
  const device = Array.isArray(rows) ? rows[0] : null;
  if (!device) return json({ error: "Device registration returned no record" }, 502);

  return json({
    device: {
      id: device.id,
      device_name: device.device_name,
      platform: device.platform,
      app_version: device.app_version,
      last_seen_at: device.last_seen_at,
      created_at: device.created_at,
    },
  });
});
