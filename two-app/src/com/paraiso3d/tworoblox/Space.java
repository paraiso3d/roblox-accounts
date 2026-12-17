package com.paraiso3d.tworoblox;

import android.app.admin.DeviceAdminReceiver;
import android.app.admin.DevicePolicyManager;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;

/** The second space: an Android work profile that belongs to this app. */
public class Space extends DeviceAdminReceiver {
    static final String ROBLOX = "com.roblox.client", PLAY = "com.android.vending";

    static DevicePolicyManager dpm(Context c) { return (DevicePolicyManager) c.getSystemService(Context.DEVICE_POLICY_SERVICE); }
    static ComponentName admin(Context c) { return new ComponentName(c, Space.class); }
    /** True for the copy of this app that runs inside the second space. */
    static boolean inside(Context c) { return dpm(c).isProfileOwnerApp(c.getPackageName()); }

    /** Finishes a new space. Safe to run again. */
    static void prepare(Context c) {
        if (!inside(c)) return;
        DevicePolicyManager d = dpm(c); ComponentName a = admin(c);
        d.setProfileName(a, "Second Roblox");
        try { d.enableSystemApp(a, PLAY); } catch (RuntimeException e) { /* this phone has no Play Store to add; the screen says so */ }
        d.setProfileEnabled(a);
    }

    @Override public void onProfileProvisioningComplete(Context c, Intent i) { prepare(c); }
}
