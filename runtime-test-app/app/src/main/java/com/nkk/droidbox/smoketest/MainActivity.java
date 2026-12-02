package com.nkk.droidbox.smoketest;

import android.app.Activity;
import android.os.Bundle;
import android.view.Gravity;
import android.util.Log;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.nio.charset.StandardCharsets;

public final class MainActivity extends Activity {
    private static final String WEBVIEW_TITLE = "NKK_DROIDBOX_WEBVIEW_OK";
    private TextView status;
    private int clicks;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        clicks = getPreferences(MODE_PRIVATE).getInt("clicks", 0);
        // CI launches the same APK twice with the same data root. The first process
        // writes a durable marker and exits; the second process must read that marker.
        int previousProcessLaunches = getPreferences(MODE_PRIVATE).getInt("process_launches", 0);
        if (previousProcessLaunches == 0) {
            boolean markerSaved = getPreferences(MODE_PRIVATE).edit()
                    .putInt("process_launches", 1)
                    .putString("process_restart_marker", "NKK_DROIDBOX_RELAUNCH_OK")
                    .commit();
            Log.i("DroidBoxSmokeTest", "First process launch marker "
                    + (markerSaved ? "SAVED" : "FAIL"));
            if (!markerSaved) throw new IllegalStateException("Could not save process restart marker");
            getWindow().getDecorView().postDelayed(() -> {
                Log.i("DroidBoxSmokeTest", "Ending first process for relaunch persistence test");
                System.exit(0);
            }, 8000);
        } else {
            String marker = getPreferences(MODE_PRIVATE).getString("process_restart_marker", "");
            boolean persisted = previousProcessLaunches == 1
                    && "NKK_DROIDBOX_RELAUNCH_OK".equals(marker);
            Log.i("DroidBoxSmokeTest", "Two-process SharedPreferences persistence "
                    + (persisted ? "PASS" : "FAIL")
                    + " (launches=" + previousProcessLaunches + ", marker=" + marker + ")");
            if (!persisted) throw new IllegalStateException("Process restart persistence check failed");
            getWindow().getDecorView().postDelayed(() -> System.exit(0), 8000);
        }
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setGravity(Gravity.CENTER);
        root.setPadding(28, 28, 28, 28);
        TextView title = new TextView(this);
        title.setText("DroidBox Android Runtime Test");
        title.setTextSize(23);
        title.setGravity(Gravity.CENTER);
        status = new TextView(this);
        status.setTextSize(16);
        status.setGravity(Gravity.CENTER);
        status.setPadding(0, 24, 0, 24);
        Button counter = new Button(this);
        counter.setText("Tap to test input + storage");
        counter.setOnClickListener(v -> {
            clicks++;
            boolean saved = getPreferences(MODE_PRIVATE).edit().putInt("clicks", clicks).commit();
            status.setText("Button activations saved: " + clicks + "\nSharedPreferences: " + (saved ? "PASS" : "FAIL"));
        });
        Button file = new Button(this);
        file.setText("Test private file access");
        file.setOnClickListener(v -> testPrivateFile());
        Button webView = new Button(this);
        webView.setText("Retry Android WebView test");
        webView.setOnClickListener(v -> testWebView(root));
        root.addView(title);
        root.addView(status);
        root.addView(counter);
        root.addView(file);
        root.addView(webView);
        setContentView(root);
        // Exercise the actual button listener in CI without requiring synthetic screen input.
        // This validates the listener and preference write/read path, not physical touch input.
        int expectedClicks = clicks + 1;
        boolean clickDispatched = counter.performClick();
        int storedClicks = getPreferences(MODE_PRIVATE).getInt("clicks", -1);
        boolean buttonCallbackPassed = clickDispatched && clicks == expectedClicks && storedClicks == expectedClicks;
        Log.i("DroidBoxSmokeTest", "Button click listener + preference persistence "
                + (buttonCallbackPassed ? "PASS" : "FAIL")
                + " (clicks=" + clicks + ", stored=" + storedClicks + ")");
        Log.d("DroidBoxSmokeTest", "JNI varargs regression probe");
        boolean privateStoragePassed = verifyPrivateStorage();
        boolean preferencesPassed = verifyPreferences();
        Log.d("DroidBoxSmokeTest", "Private storage round-trip " + (privateStoragePassed ? "PASS" : "FAIL"));
        Log.d("DroidBoxSmokeTest", "SharedPreferences round-trip " + (preferencesPassed ? "PASS" : "FAIL"));
        status.setText("Ready. Previous taps: " + clicks
                + "\nLaunch + Activity lifecycle: PASS"
                + "\nPrivate storage: " + (privateStoragePassed ? "PASS" : "FAIL")
                + "\nPreferences: " + (preferencesPassed ? "PASS" : "FAIL"));
        // Run on startup so CI verifies WebView without synthesising a user tap.
        testWebView(root);
    }

    private boolean verifyPrivateStorage() {
        try {
            File filesDir = getFilesDir();
            File target = new File(filesDir, "droidbox-smoke-automatic.txt");
            Log.i("DroidBoxSmokeTest", "getFilesDir=" + filesDir.getAbsolutePath()
                    + ", exists=" + filesDir.exists() + ", isDirectory=" + filesDir.isDirectory());
            Log.i("DroidBoxSmokeTest", "dataDir=" + getApplicationInfo().dataDir
                    + ", packageCodePath=" + getPackageCodePath()
                    + ", privateFileTarget=" + target.getAbsolutePath());
            byte[] expected = "DroidBox private storage works".getBytes(StandardCharsets.UTF_8);
            try (FileOutputStream out = new FileOutputStream(target)) { out.write(expected); }
            byte[] actual = new byte[expected.length];
            try (FileInputStream in = new FileInputStream(target)) {
                int count = in.read(actual);
                return count == expected.length
                        && new String(actual, StandardCharsets.UTF_8).equals(new String(expected, StandardCharsets.UTF_8));
            }
        } catch (Exception e) {
            Log.e("DroidBoxSmokeTest", "Private storage round-trip failed", e);
            return false;
        }
    }

    private boolean verifyPreferences() {
        try {
            String key = "droidbox_smoke_preferences_probe";
            String expected = "preferences-round-trip-ok";
            boolean saved = getPreferences(MODE_PRIVATE).edit().putString(key, expected).commit();
            String actual = getPreferences(MODE_PRIVATE).getString(key, "");
            getPreferences(MODE_PRIVATE).edit().remove(key).commit();
            return saved && expected.equals(actual);
        } catch (Exception e) {
            Log.e("DroidBoxSmokeTest", "SharedPreferences round-trip failed", e);
            return false;
        }
    }

    private void testWebView(LinearLayout root) {
        try {
            status.setText("WebView: loading local HTML automatically...");
            WebView webView = new WebView(this);
            webView.setWebViewClient(new WebViewClient() {
                @Override public void onPageFinished(WebView view, String url) {
                    // Chromium first finishes its initial about:blank target. Ignore that
                    // event and inspect the actual document after the requested page loads.
                    if ("about:blank".equals(url)) {
                        Log.i("DroidBoxSmokeTest", "Ignoring initial WebView about:blank page");
                        return;
                    }
                    Log.i("DroidBoxSmokeTest", "WebView page finished: " + url
                            + ", reported URL=" + view.getUrl());
                    view.evaluateJavascript(
                            "(document.title || '') + '|' + (document.body ? document.body.innerText : '')",
                            value -> {
                                boolean loaded = value != null
                                        && value.contains(WEBVIEW_TITLE)
                                        && value.contains("NKK_DROIDBOX_WEBVIEW_BODY_OK");
                                if (loaded) {
                                    Log.i("DroidBoxSmokeTest", "WebView local HTML render PASS");
                                    status.setText("Android WebView local HTML: PASS");
                                } else {
                                    Log.e("DroidBoxSmokeTest", "WebView local HTML render FAIL: document content marker missing; JS result=" + value);
                                    status.setText("Android WebView local HTML: FAIL");
                                }
                            });
                }
            });
            root.addView(webView, new LinearLayout.LayoutParams(
                    LinearLayout.LayoutParams.MATCH_PARENT, 320));
            webView.loadData(
                    "<!doctype html><html><head><title>" + WEBVIEW_TITLE
                    + "</title><meta name='viewport' content='width=device-width,initial-scale=1'></head>"
                    + "<body style='font:18px sans-serif;padding:16px'><h2>DroidBox WebView Test</h2>"
                    + "<p id='result'>NKK_DROIDBOX_WEBVIEW_BODY_OK</p></body></html>",
                    "text/html", "UTF-8");
            Log.i("DroidBoxSmokeTest", "WebView instance created; local HTML submitted automatically");
        } catch (Throwable error) {
            Log.e("DroidBoxSmokeTest", "WebView local page test failed", error);
            status.setText("Android WebView: FAIL (" + error.getClass().getSimpleName() + ")");
        }
    }

    private void testPrivateFile() {
        try {
            File target = new File(getFilesDir(), "droidbox-smoke.txt");
            byte[] expected = "DroidBox private storage works".getBytes(StandardCharsets.UTF_8);
            try (FileOutputStream out = new FileOutputStream(target)) { out.write(expected); }
            byte[] actual = new byte[expected.length];
            try (FileInputStream in = new FileInputStream(target)) {
                int count = in.read(actual);
                if (count != expected.length) throw new IllegalStateException("Short file read");
            }
            status.setText(new String(actual, StandardCharsets.UTF_8).equals(new String(expected, StandardCharsets.UTF_8))
                    ? "Private app file read/write: PASS" : "Private app file read/write: FAIL");
        } catch (Exception e) {
            status.setText("Private file test failed: " + e.getClass().getSimpleName());
        }
    }
}
