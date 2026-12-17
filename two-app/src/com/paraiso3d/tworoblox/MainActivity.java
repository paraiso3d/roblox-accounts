package com.paraiso3d.tworoblox;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.admin.DevicePolicyManager;
import android.content.Context;
import android.content.Intent;
import android.content.pm.LauncherActivityInfo;
import android.content.pm.LauncherApps;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.Process;
import android.os.UserHandle;
import android.os.UserManager;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.util.List;

/** One screen that always shows the next step. The same app runs in both spaces and shows a different screen in each. */
public class MainActivity extends Activity {
    private static final int BACK = Color.rgb(14, 16, 21), CARD = Color.rgb(32, 35, 45), BLUE = Color.rgb(72, 118, 240), DIM = Color.rgb(154, 161, 178), AMBER = Color.rgb(240, 180, 80), TEXT = Color.rgb(220, 224, 232);
    private enum Step { NO_SPACE, PAUSED, NO_ROBLOX, READY, INSIDE_NO_ROBLOX, INSIDE_READY }
    private final Handler clock = new Handler(Looper.getMainLooper());
    private final Runnable tick = new Runnable() { @Override public void run() { refresh(); clock.postDelayed(this, 2000); } };     // Android finishes the space and installs in the background
    private FrameLayout root; private TextView status; private Step shown; private LauncherApps apps;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        apps = (LauncherApps) getSystemService(Context.LAUNCHER_APPS_SERVICE);
        root = new FrameLayout(this); root.setBackgroundColor(BACK); setContentView(root);
        root.setOnApplyWindowInsetsListener((v, in) -> {
            if (Build.VERSION.SDK_INT >= 30) { android.graphics.Insets i = in.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout()); v.setPadding(i.left, i.top, i.right, i.bottom); }
            else v.setPadding(in.getSystemWindowInsetLeft(), in.getSystemWindowInsetTop(), in.getSystemWindowInsetRight(), in.getSystemWindowInsetBottom());
            return in;
        });
    }
    @Override protected void onResume() { super.onResume(); clock.post(tick); }
    @Override protected void onPause() { super.onPause(); clock.removeCallbacks(tick); }

    // ---------- what is there ----------
    /** The second space, or null. Other profiles (Dual apps, a real work profile) don't have this app in them. */
    private UserHandle space() {
        for (UserHandle u : apps.getProfiles()) if (!u.equals(Process.myUserHandle()) && first(getPackageName(), u) != null) return u;
        return null;
    }
    private LauncherActivityInfo first(String app, UserHandle u) {
        try { List<LauncherActivityInfo> l = apps.getActivityList(app, u); return l.isEmpty() ? null : l.get(0); } catch (RuntimeException e) { return null; }
    }
    private boolean has(String app) { try { return getPackageManager().getApplicationInfo(app, 0).enabled; } catch (PackageManager.NameNotFoundException e) { return false; } }
    private Step now() {
        if (Space.inside(this)) return has(Space.ROBLOX) ? Step.INSIDE_READY : Step.INSIDE_NO_ROBLOX;
        UserHandle u = space(); if (u == null) return Step.NO_SPACE;
        if (((UserManager) getSystemService(USER_SERVICE)).isQuietModeEnabled(u)) return Step.PAUSED;
        return first(Space.ROBLOX, u) == null ? Step.NO_ROBLOX : Step.READY;
    }

    // ---------- screen ----------
    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }
    private TextView text(String t, int size, int color) { TextView v = new TextView(this); v.setText(t); v.setTextSize(size); v.setTextColor(color); return v; }
    private Button button(String t, int color, Runnable l) {
        GradientDrawable d = new GradientDrawable(); d.setColor(color); d.setCornerRadius(dp(12));
        Button b = new Button(this); b.setText(t); b.setAllCaps(false); b.setTextSize(17); b.setTextColor(Color.WHITE); b.setStateListAnimator(null); b.setMinHeight(dp(54)); b.setOnClickListener(v -> l.run());
        b.setBackground(new android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf(0x40FFFFFF), d, null)); return b;
    }
    private void add(LinearLayout to, View v, int top) { LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT); p.topMargin = dp(top); to.addView(v, p); }

    private void refresh() {
        Step s = now(); if (s == shown) return; shown = s;
        LinearLayout box = new LinearLayout(this); box.setOrientation(LinearLayout.VERTICAL); box.setPadding(dp(24), dp(36), dp(24), dp(24));
        TextView title = text("Two Roblox", 28, Color.WHITE); title.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL)); add(box, title, 0);
        add(box, text(Space.inside(this) ? "You are in the second space." : "Two accounts on this phone, at the same time.", 16, DIM), 4);
        switch (s) {
            case NO_SPACE:
                add(box, text("Step 1 of 2\n\nThis makes a second space on your phone with its own Roblox and its own login. Android calls it a work profile. Your own apps and logins stay as they are.", 16, TEXT), 28);
                add(box, button("Make the second space", BLUE, this::makeSpace), 24); break;
            case PAUSED:
                add(box, text("The second space is paused. Swipe down from the top of the phone and turn on Work apps, then come back here.", 16, TEXT), 28); break;
            case NO_ROBLOX:
                add(box, text("Step 2 of 2\n\nThe second space is ready. Now put Roblox in it.", 16, TEXT), 28);
                add(box, button("Continue in the second space", BLUE, () -> openInSpace(getPackageName())), 24); break;
            case READY:
                add(box, button("Open Roblox 1", BLUE, this::openHere), 28); add(box, button("Open Roblox 2", BLUE, () -> openInSpace(Space.ROBLOX)), 12);
                add(box, text("To keep both playing, put them in split screen or make one a floating window. Android may pause a game you can't see, and then it disconnects.", 15, DIM), 20);
                add(box, button("Settings of the second space", CARD, () -> openInSpace(getPackageName())), 28); break;
            case INSIDE_NO_ROBLOX:
                add(box, text("Tap the button and install Roblox. The Play Store in this space is separate, so it asks you to sign in with Google first.", 16, TEXT), 28);
                add(box, button("Get Roblox from the Play Store", BLUE, this::getRoblox), 24); break;
            case INSIDE_READY:
                add(box, text("Roblox is installed here. Sign in with your second account.", 16, TEXT), 28); add(box, button("Open Roblox 2", BLUE, this::openHere), 24); break;
        }
        status = text("", 15, AMBER); status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE); add(box, status, 18);
        if (Space.inside(this)) add(box, button("Remove the second space", CARD, this::remove), 40);
        LinearLayout middle = new LinearLayout(this); middle.setGravity(Gravity.CENTER_HORIZONTAL); middle.addView(box, new LinearLayout.LayoutParams(Math.min(getResources().getDisplayMetrics().widthPixels, dp(520)), ViewGroup.LayoutParams.WRAP_CONTENT));
        ScrollView scroll = new ScrollView(this); scroll.addView(middle); root.removeAllViews(); root.addView(scroll);
    }

    // ---------- buttons ----------
    private void makeSpace() {
        if (!Space.dpm(this).isProvisioningAllowed(DevicePolicyManager.ACTION_PROVISION_MANAGED_PROFILE)) { status.setText("This phone won't allow a second space right now. A phone can have only one work profile. If you use one already, or Second space in Xiaomi's settings, that can block it."); return; }
        try { startActivityForResult(new Intent(DevicePolicyManager.ACTION_PROVISION_MANAGED_PROFILE).putExtra(DevicePolicyManager.EXTRA_PROVISIONING_DEVICE_ADMIN_COMPONENT_NAME, Space.admin(this)), 1); }
        catch (RuntimeException e) { status.setText("This phone can't make a second space (" + e.getClass().getSimpleName() + ")."); }
    }
    @Override protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request == 1 && status != null) status.setText(result == RESULT_OK ? "Android is finishing the second space. This can take a minute." : "The second space wasn't made. If Android showed a message, take a screenshot of it.");
    }
    private void openHere() {
        Intent i = getPackageManager().getLaunchIntentForPackage(Space.ROBLOX);
        if (i == null) status.setText("Roblox isn't installed here. Get it from the Play Store first."); else startActivity(i);
    }
    private void openInSpace(String app) {
        UserHandle u = space(); LauncherActivityInfo a = u == null ? null : first(app, u);
        if (a == null) { status.setText("Not found in the second space. Wait a moment and try again."); return; }
        try { apps.startMainActivity(a.getComponentName(), u, null, null); } catch (RuntimeException e) { status.setText("The second space didn't open (" + e.getClass().getSimpleName() + ")."); }
    }
    private void getRoblox() {
        Space.prepare(this);
        if (!has(Space.PLAY)) { status.setText("This phone didn't put the Play Store in the second space."); return; }
        try { startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=" + Space.ROBLOX)).setPackage(Space.PLAY)); } catch (RuntimeException e) { status.setText("The Play Store didn't open (" + e.getClass().getSimpleName() + ")."); }
    }
    private void remove() {
        new AlertDialog.Builder(this).setTitle("Remove the second space?").setMessage("This deletes the second Roblox and everything else in this space from the phone. Your Roblox account itself isn't deleted, and your own apps stay. It can't be undone.")
            .setNegativeButton("Cancel", null).setPositiveButton("Remove", (d, w) -> { if (Space.inside(this)) Space.dpm(this).wipeData(0); }).show();     // inside a work profile, this deletes only that profile
    }
}
