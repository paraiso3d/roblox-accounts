package com.paraiso3d.phoneview;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.SharedPreferences;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Build;
import android.os.Bundle;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.util.List;

/** Shows the PC's phone view. Watch only: everything on screen comes from the PC's own page, which has no controls. */
public class MainActivity extends Activity {
    private static final int BACK = Color.rgb(14, 16, 21), CARD = Color.rgb(32, 35, 45), BLUE = Color.rgb(72, 118, 240), DIM = Color.rgb(154, 161, 178), AMBER = Color.rgb(240, 180, 80);
    private FrameLayout root; private ScrollView start; private WebView web; private EditText address; private TextView status; private Button watch, find;
    private SharedPreferences saved; private String site; private boolean failed;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        saved = getSharedPreferences("app", MODE_PRIVATE);
        root = new FrameLayout(this); root.setBackgroundColor(BACK); setContentView(root);
        root.setOnApplyWindowInsetsListener((v, in) -> {           // keep clear of the camera hole, status bar and keyboard
            if (Build.VERSION.SDK_INT >= 30) { android.graphics.Insets i = in.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout() | WindowInsets.Type.ime()); v.setPadding(i.left, i.top, i.right, i.bottom); }
            else v.setPadding(in.getSystemWindowInsetLeft(), in.getSystemWindowInsetTop(), in.getSystemWindowInsetRight(), in.getSystemWindowInsetBottom());
            return in;
        });
        buildStart();
    }

    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }
    private GradientDrawable round(int color) { GradientDrawable d = new GradientDrawable(); d.setColor(color); d.setCornerRadius(dp(12)); return d; }
    private TextView text(String t, int size, int color) { TextView v = new TextView(this); v.setText(t); v.setTextSize(size); v.setTextColor(color); return v; }
    private Button button(String t, int color, View.OnClickListener l) {
        Button b = new Button(this); b.setText(t); b.setAllCaps(false); b.setTextSize(17); b.setTextColor(Color.WHITE); b.setStateListAnimator(null); b.setMinHeight(dp(54)); b.setOnClickListener(l);
        b.setBackground(new android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf(0x40FFFFFF), round(color), null)); return b;
    }
    private void add(LinearLayout to, View v, int top) { LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT); p.topMargin = dp(top); to.addView(v, p); }

    // ---------- first screen ----------
    private void buildStart() {
        LinearLayout box = new LinearLayout(this); box.setOrientation(LinearLayout.VERTICAL); box.setPadding(dp(24), dp(36), dp(24), dp(24));
        TextView title = text("Roblox Accounts", 28, Color.WHITE); title.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL)); add(box, title, 0);
        add(box, text("Watch the games running on your PC.", 16, DIM), 4);
        add(box, text("1.  On the PC, open Roblox Accounts and turn on Phone view.\n2.  Connect this phone to the same Wi-Fi.\n3.  Tap Find my PC, then type the 6-digit code from the PC.", 16, Color.rgb(220, 224, 232)), 28);
        find = button("Find my PC", BLUE, v -> findPc()); add(box, find, 24);
        add(box, text("Or type the address the PC shows", 14, DIM), 28);
        address = new EditText(this); address.setHint("192.168.1.5:8765"); address.setHintTextColor(Color.rgb(98, 104, 120)); address.setTextColor(Color.WHITE); address.setTextSize(18); address.setSingleLine(); address.setBackground(round(CARD)); address.setPadding(dp(16), dp(14), dp(16), dp(14));
        address.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI); address.setImeOptions(EditorInfo.IME_ACTION_GO); address.setText(saved.getString("address", "")); address.setContentDescription("Address of the PC");
        address.setOnEditorActionListener((v, a, e) -> { open(address.getText().toString()); return true; }); add(box, address, 8);
        watch = button("Watch", CARD, v -> open(address.getText().toString())); add(box, watch, 10);
        status = text("", 15, AMBER); status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE); add(box, status, 18);
        LinearLayout middle = new LinearLayout(this); middle.setGravity(Gravity.CENTER_HORIZONTAL); middle.addView(box, new LinearLayout.LayoutParams(Math.min(getResources().getDisplayMetrics().widthPixels, dp(520)), ViewGroup.LayoutParams.WRAP_CONTENT));
        start = new ScrollView(this); start.addView(middle); root.addView(start);
    }

    private void showStart(String message) {
        if (web != null) { root.removeView(web); web.stopLoading(); web.destroy(); web = null; }
        site = null; start.setVisibility(View.VISIBLE); status.setText(message); getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON); bars();
    }

    private void findPc() {
        final byte[] me = Finder.wifi();
        if (me == null) { status.setText("This phone isn't on Wi-Fi. Connect it to the same Wi-Fi as the PC."); return; }
        find.setEnabled(false); find.setText("Looking..."); status.setText("");
        new Thread(() -> {
            final List<String> pcs = Finder.find(me, Address.PORT);
            runOnUiThread(() -> {
                if (isFinishing() || isDestroyed()) return;
                find.setEnabled(true); find.setText("Find my PC"); if (site != null) return;
                if (pcs.size() == 1) open(pcs.get(0));
                else if (pcs.isEmpty()) status.setText("No PC found. Check that Phone view is on, that both use the same Wi-Fi, and that Windows was allowed network access. You can also type the address.");
                else { final String[] all = pcs.toArray(new String[0]); new AlertDialog.Builder(this).setTitle("Which PC?").setItems(all, (d, i) -> open(all[i])).show(); }
            });
        }).start();
    }

    // ---------- watching ----------
    private void open(String typed) {
        final String to = Address.clean(typed);
        if (to == null) { status.setText("Type the address exactly as the PC shows it, like 192.168.1.5:8765"); return; }
        ((InputMethodManager) getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(address.getWindowToken(), 0);
        address.setText(to.substring(7)); status.setText("Connecting..."); site = to; failed = false;
        if (web != null) { root.removeView(web); web.destroy(); }
        web = new WebView(this); web.setBackgroundColor(BACK); web.setVisibility(View.INVISIBLE);
        WebSettings s = web.getSettings(); s.setJavaScriptEnabled(true); s.setAllowFileAccess(false); s.setAllowContentAccess(false); s.setGeolocationEnabled(false); s.setCacheMode(WebSettings.LOAD_NO_CACHE);
        web.setWebViewClient(new WebViewClient() {
            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) { return !Address.sameSite(site, r.getUrl().toString()); }     // never leaves the PC's page
            @Override public void onReceivedError(WebView v, WebResourceRequest r, WebResourceError e) { if (r.isForMainFrame()) { failed = true; v.post(() -> { if (v == web) showStart("The PC doesn't answer at that address. Check that Phone view is on and both use the same Wi-Fi."); }); } }
            @Override public void onPageFinished(WebView v, String url) {
                if (v != web || failed || web.getVisibility() == View.VISIBLE) return;
                if (!"Roblox Accounts".equals(v.getTitle())) { v.post(() -> { if (v == web) showStart("That address isn't Roblox Accounts. Check the numbers."); }); return; }
                saved.edit().putString("address", site.substring(7)).apply();
                start.setVisibility(View.GONE); web.setVisibility(View.VISIBLE); web.requestFocus(); getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON); bars();
            }
        });
        root.addView(web, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
        web.loadUrl(to + "/");
    }

    /** Sideways while watching: use the whole screen. */
    private void bars() {
        boolean full = web != null && web.getVisibility() == View.VISIBLE && getResources().getConfiguration().orientation == Configuration.ORIENTATION_LANDSCAPE;
        if (Build.VERSION.SDK_INT < 30) { root.setSystemUiVisibility(full ? View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY : 0); return; }
        WindowInsetsController c = root.getWindowInsetsController(); if (c == null) return;
        c.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
        if (full) c.hide(WindowInsets.Type.systemBars()); else c.show(WindowInsets.Type.systemBars());
    }
    @Override public void onConfigurationChanged(Configuration c) { super.onConfigurationChanged(c); bars(); }
    @Override protected void onPause() { super.onPause(); if (web != null) web.onPause(); }          // no pictures while the app isn't open
    @Override protected void onResume() { super.onResume(); if (web != null) web.onResume(); }
    @Override protected void onDestroy() { if (web != null) { web.destroy(); web = null; } super.onDestroy(); }
    @SuppressWarnings("deprecation") @Override public void onBackPressed() {
        if (web == null) { super.onBackPressed(); return; }
        if (web.getVisibility() == View.VISIBLE && web.canGoBack()) web.goBack(); else showStart("");
    }
}
